using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using SyntaxPad.Core;

namespace SyntaxPad;

public partial class MainWindow : Window
{
    static readonly string[] Pages = { "PageStart", "PageSticks", "PagePoll", "PageSystem" };
    static readonly int[] HzChoices = { 250, 500, 1000, 2000, 4000, 8000 };
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    readonly Engine engine = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    Profile profile = new();
    List<PadSource> sources = new();
    Ellipse rawL, outL, rawR, outR;
    int tick;

    public MainWindow()
    {
        InitializeComponent();
        engine.Profile = profile;
        engine.Stopped += msg => Dispatcher.BeginInvoke(new Action(() => OnStopped(msg)));
        (rawL, outL) = MakeDots(DotsL);
        (rawR, outR) = MakeDots(DotsR);
        BuildSticks();
        BuildHz();
        ShowPage("PageStart");
        Loaded += (_, _) => { UpdateViGEm(); Scan(); };
        timer.Tick += OnTick;
        timer.Start();
        Closed += (_, _) => engine.Dispose();
    }

    Brush Res(string key) => (Brush)FindResource(key);

    void SetStatus(string text, bool bad = false)
    {
        StatusText.Text = text;
        StatusText.Foreground = Res(bad ? "Bad" : "Dim");
    }

    // ---------- Navigation ----------

    void ShowPage(string name)
    {
        foreach (var p in Pages)
        {
            ((UIElement)FindName(p)).Visibility = p == name ? Visibility.Visible : Visibility.Collapsed;
            ((ToggleButton)FindName("Nav" + p)).IsChecked = p == name;
        }
    }

    void Nav_Click(object sender, RoutedEventArgs e) => ShowPage((string)((ToggleButton)sender).Tag);

    // ---------- Controller suchen / starten ----------

    void Scan()
    {
        if (engine.Running) { SetStatus("Erst stoppen, dann neu suchen.", true); return; }
        try { sources = Pads.Find(); }
        catch (Exception e) { sources = new(); SetStatus("Suche fehlgeschlagen: " + e.Message, true); return; }
        SourceList.ItemsSource = sources.Select(s => s.Name).ToList();
        if (sources.Count > 0)
        {
            SourceList.SelectedIndex = 0;
            SetStatus($"{sources.Count} Controller gefunden.");
        }
        else
        {
            SetStatus("Kein Controller gefunden. USB-Kabel prüfen und „Controller neu suchen“ klicken.", true);
        }
    }

    void Scan_Click(object sender, RoutedEventArgs e) => Scan();

    void Start_Click(object sender, RoutedEventArgs e)
    {
        if (engine.Running) { engine.Stop(); return; }
        int i = SourceList.SelectedIndex;
        if (i < 0) { SetStatus("Kein Controller ausgewählt. Erst „Controller neu suchen“ klicken.", true); return; }
        try
        {
            engine.PollHz = profile.PollHz;
            engine.Start(sources[i]);
            StartBtn.Content = "Stopp";
            ScanBtn.IsEnabled = false;
            SetStatus($"Läuft: {sources[i].Name} → virtueller Xbox-360-Controller");
        }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    void OnStopped(string? msg)
    {
        StartBtn.Content = "Start";
        ScanBtn.IsEnabled = true;
        if (msg == null) SetStatus("Gestoppt."); else SetStatus(msg, true);
    }

    // ---------- Live-Anzeige ----------

    (Ellipse Raw, Ellipse Out) MakeDots(Canvas c)
    {
        c.Children.Add(new Ellipse { Width = 120, Height = 120, Stroke = Res("Dim"), StrokeThickness = 1 });
        var r = new Ellipse { Width = 10, Height = 10, Fill = Res("Dim") };
        var o = new Ellipse { Width = 10, Height = 10, Fill = Res("Accent") };
        c.Children.Add(r); c.Children.Add(o);
        Place(r, 0, 0); Place(o, 0, 0);
        return (r, o);
    }

    static void Place(Ellipse e, float x, float y)
    {
        Canvas.SetLeft(e, 60 + x * 55 - 5);
        Canvas.SetTop(e, 60 - y * 55 - 5);
    }

    void OnTick(object? sender, EventArgs e)
    {
        Place(rawL, engine.RawLx, engine.RawLy); Place(outL, engine.OutLx, engine.OutLy);
        Place(rawR, engine.RawRx, engine.RawRy); Place(outR, engine.OutRx, engine.OutRy);
        if (++tick % 8 != 0) return;

        var s = engine.GetSnapshot();
        bool run = engine.Running;
        InHzText.Text = run ? $"{s.InHz:F0}" : "–";
        OutHzText.Text = run ? $"{s.OutHz:F0}" : "–";
        GapText.Text = run ? $"{s.MaxGapMs:F1}" : "–";
        PollBig.Text = run ? $"{s.InHz:F0} Hz" : "–";
        PollHint.Text = !run ? "Starte die Steuerung, um die Rate zu sehen."
            : engine.Source!.Kind == Kind.Xbox ? $"Xbox: Syntax fragt mit {profile.PollHz} Hz ab."
            : s.InHz >= 950 ? "Ziel erreicht: ca. 1000 Hz."
            : "Unter 1000 Hz. PlayStation-Controller liefern per USB meist ca. 250 Hz. Der Treiber unten kann das anheben, wenn die Firmware es zulässt.";
    }

    // ---------- Sticks ----------

    void BuildSticks()
    {
        SticksHost.Children.Clear();
        AddStick("Linker Stick", profile.Left);
        AddStick("Rechter Stick", profile.Right);

        var card = NewCard();
        var sp = (StackPanel)card.Child;
        var circ = new CheckBox { Content = "Ausgabe kreisförmig begrenzen (Force circular)", IsChecked = profile.ForceCircular, Foreground = Res("Fg"), Margin = new Thickness(0, 0, 0, 8) };
        circ.Click += (_, _) => profile.ForceCircular = circ.IsChecked == true;
        sp.Children.Add(circ);
        AddSlider(sp, "ADS ab L2", 0.05, 1, profile.AdsThreshold, v => profile.AdsThreshold = (float)v);
        SticksHost.Children.Add(card);
    }

    Border NewCard() => new()
    {
        Background = Res("Card"), CornerRadius = new CornerRadius(12), Padding = new Thickness(16),
        Margin = new Thickness(0, 0, 0, 14), Child = new StackPanel(),
    };

    void AddStick(string title, StickSettings s)
    {
        var card = NewCard();
        var host = (StackPanel)card.Child;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel();
        grid.Children.Add(left);

        var canvas = new Canvas { Width = 140, Height = 140, Background = Res("Panel"), Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        Grid.SetColumn(canvas, 1);
        var line = new Polyline { Stroke = Res("Accent"), StrokeThickness = 2 };
        canvas.Children.Add(line);
        grid.Children.Add(canvas);

        void Redraw()
        {
            var pc = new PointCollection();
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f;
                pc.Add(new Point(t * 140, 140 - StickMath.Response(s, t, false) * 140));
            }
            line.Points = pc;
        }

        host.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        host.Children.Add(grid);

        AddSlider(left, "Deadzone", 0, 0.5, s.Deadzone, v => { s.Deadzone = (float)v; Redraw(); });
        AddSlider(left, "Maxzone", 0.5, 1, s.MaxZone, v => { s.MaxZone = (float)v; Redraw(); });
        AddSlider(left, "Anti-Deadzone", 0, 0.5, s.AntiDeadzone, v => { s.AntiDeadzone = (float)v; Redraw(); });
        AddSlider(left, "Empfindlichkeit", 0.5, 1.5, s.Sensitivity, v => { s.Sensitivity = (float)v; Redraw(); });

        var curveBox = AddCurveBox(left, "Kurve", s.Curve, pts => s.Curve = pts, Redraw);
        var presets = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 6) };
        foreach (var (name, text) in new[] { ("Linear", ""), ("Sanft", "0.5:0.3"), ("Aggressiv", "0.3:0.5") })
        {
            var b = new Button { Content = name, Style = (Style)FindResource("Ghost"), Padding = new Thickness(10, 5, 10, 5) };
            b.Click += (_, _) => { s.Curve = StickMath.ParsePoints(text)!; curveBox.Text = text; Redraw(); };
            presets.Children.Add(b);
        }
        left.Children.Add(presets);

        var ads = new CheckBox { Content = "Eigene Kurve beim Zielen (ADS)", IsChecked = s.UseAds, Foreground = Res("Fg"), Margin = new Thickness(0, 4, 0, 4) };
        ads.Click += (_, _) => s.UseAds = ads.IsChecked == true;
        left.Children.Add(ads);
        AddCurveBox(left, "ADS-Kurve", s.AdsCurve, pts => s.AdsCurve = pts, Redraw);

        Redraw();
        SticksHost.Children.Add(card);
    }

    void AddSlider(Panel p, string label, double min, double max, double val, Action<double> set)
    {
        var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        var sl = new Slider { Minimum = min, Maximum = max, Value = val, VerticalAlignment = VerticalAlignment.Center };
        var num = new TextBlock { Text = val.ToString("F2"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Foreground = Res("Dim") };
        Grid.SetColumn(sl, 1); Grid.SetColumn(num, 2);
        sl.ValueChanged += (_, e) => { num.Text = e.NewValue.ToString("F2"); set(e.NewValue); };
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(sl); row.Children.Add(num);
        p.Children.Add(row);
    }

    TextBox AddCurveBox(Panel p, string label, List<Pt> initial, Action<List<Pt>> set, Action redraw)
    {
        var row = new Grid { Margin = new Thickness(0, 4, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        var tb = new TextBox
        {
            Text = StickMath.FormatPoints(initial), Background = Res("Panel"), Foreground = Res("Fg"), CaretBrush = Res("Fg"),
            BorderBrush = Res("Dim"), Padding = new Thickness(6, 4, 6, 4),
            ToolTip = "Punkte als x:y, durch Leerzeichen getrennt, Werte 0 bis 1, max. 10. Beispiel: 0.3:0.1 0.7:0.5",
        };
        Grid.SetColumn(tb, 1);
        tb.LostFocus += (_, _) =>
        {
            var pts = StickMath.ParsePoints(tb.Text);
            if (pts == null) { tb.BorderBrush = Res("Bad"); return; }
            tb.BorderBrush = Res("Dim");
            set(pts);
            redraw();
        };
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(tb);
        p.Children.Add(row);
        return tb;
    }

    // ---------- Profile ----------

    void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        var d = new SaveFileDialog { Filter = "Syntax-Profil (*.json)|*.json", FileName = profile.Name + ".json" };
        if (d.ShowDialog() != true) return;
        try
        {
            profile.Name = System.IO.Path.GetFileNameWithoutExtension(d.FileName);
            File.WriteAllText(d.FileName, JsonSerializer.Serialize(profile, Json));
            SetStatus("Profil gespeichert: " + d.FileName);
        }
        catch (Exception ex) { SetStatus("Speichern fehlgeschlagen: " + ex.Message, true); }
    }

    void LoadProfile_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Syntax-Profil (*.json)|*.json" };
        if (d.ShowDialog() != true) return;
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(d.FileName)) ?? throw new InvalidDataException("Leere Datei");
            profile = p; engine.Profile = p; engine.PollHz = p.PollHz;
            BuildSticks(); BuildHz();
            SetStatus("Profil geladen: " + p.Name);
        }
        catch (Exception ex) { SetStatus("Profil konnte nicht geladen werden: " + ex.Message, true); }
    }

    // ---------- Abfragerate ----------

    void BuildHz()
    {
        HzHost.Children.Clear();
        foreach (int hz in HzChoices)
        {
            var b = new ToggleButton { Content = hz + " Hz", Style = (Style)FindResource("Chip"), IsChecked = hz == profile.PollHz };
            b.Click += (_, _) =>
            {
                profile.PollHz = hz; engine.PollHz = hz;
                foreach (ToggleButton o in HzHost.Children) o.IsChecked = o == b;
            };
            HzHost.Children.Add(b);
        }
    }

    async void Driver_Click(object sender, RoutedEventArgs e)
    {
        var ask = MessageBox.Show(this, "HidUsbF ist ein Kernel-Filtertreiber eines Drittanbieters und wird von GitHub geladen. Fortfahren?",
            "Treiber einrichten", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ask != MessageBoxResult.Yes) return;
        try
        {
            SetStatus("Lade HidUsbF …");
            var sha = await Drivers.InstallHidUsbF();
            MessageBox.Show(this,
                "SETUP.EXE ist offen. Jetzt:\n\n1. [Install Service] klicken\n2. Beim Controller „Filter On Device“ anhaken\n3. 1000 Hz wählen, [Restart] klicken\n4. USB-Kabel ab- und wieder anstecken, dann hier „Controller neu suchen“ und Start.\n\nSHA256 des Downloads:\n" + sha,
                "HidUsbF", MessageBoxButton.OK, MessageBoxImage.Information);
            SetStatus("Nach den Schritten: Controller neu suchen und starten.");
        }
        catch (Exception ex) { SetStatus("Treiber-Setup fehlgeschlagen: " + ex.Message, true); }
    }

    // ---------- System ----------

    void UpdateViGEm()
    {
        bool ok = Drivers.ViGEmAvailable();
        ViGEmText.Text = ok ? "Installiert und bereit." : "Nicht gefunden. Installieren, dann die App neu starten.";
        ViGEmText.Foreground = Res(ok ? "Good" : "Bad");
    }

    void OpenViGEm_Click(object sender, RoutedEventArgs e) => Drivers.Open(Drivers.ViGEmUrl);
    void OpenHidHide_Click(object sender, RoutedEventArgs e) => Drivers.Open(Drivers.HidHideUrl);
}
