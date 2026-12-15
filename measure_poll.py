"""Zintix Controller Pollrate: misst die USB-Abfragerate (Hz) von Sony-Controllern (DS4/DualSense)
und hilft bei 1000 Hz.

Windows:  pip install hidapi   dann:  python measure_poll.py
Selbsttest ohne Controller:  python measure_poll.py --selftest
"""
import sys
import threading
import time

SONY = 0x054C  # shortcut: nur Sony-Pads, andere Hersteller per VID erweitern
ZIP_URL = "https://github.com/LordOfMice/hidusbf/raw/master/hidusbf.zip"  # Alternative: hidusbfn.zip


def rate(stamps):
    """Hz und max. Lücke in ms aus Zeitstempeln (Sekunden)."""
    if len(stamps) < 2:
        return 0.0, 0.0
    gaps = [b - a for a, b in zip(stamps, stamps[1:])]
    return (len(stamps) - 1) / (stamps[-1] - stamps[0]), max(gaps) * 1000


def find_pad():
    """Erster Sony-Controller oder None. Wirft ImportError ohne hidapi."""
    import hid  # pip install hidapi

    devs = [d for d in hid.enumerate(SONY, 0) if d["usage_page"] == 1 and d["usage"] in (4, 5)]
    return devs[0] if devs else None


def measure(seconds):
    """(Hz, größte Lücke ms). RuntimeError mit lesbarem Text, wenn nichts zu messen ist."""
    import hid

    pad = find_pad()
    if not pad:
        raise RuntimeError("Kein Controller gefunden. Per USB-Kabel verbinden, Steam/DS4Windows beenden, dann neu suchen.")
    dev, stamps = hid.device(), []
    try:
        dev.open_path(pad["path"])
        end = time.perf_counter() + seconds
        while time.perf_counter() < end:
            if dev.read(64, 100):
                stamps.append(time.perf_counter())
    except OSError as e:
        raise RuntimeError(f"Verbindung zum Controller verloren: {e}")
    finally:
        dev.close()
    if len(stamps) < 2:
        raise RuntimeError("Keine Daten vom Controller empfangen. Anderes Programm blockiert ihn?")
    return rate(stamps)


def install_driver():
    """Lädt HidUsbF, entpackt es, startet SETUP.EXE als Admin (nur Windows). Gibt den SHA256 zurück."""
    import ctypes, hashlib, io, os, tempfile, urllib.request, zipfile

    data = urllib.request.urlopen(ZIP_URL, timeout=60).read()
    target = os.path.join(tempfile.gettempdir(), "hidusbf")
    zipfile.ZipFile(io.BytesIO(data)).extractall(target)
    setup = next((os.path.join(r, f) for r, _, fs in os.walk(target) for f in fs if f.lower() == "setup.exe"), None)
    if not setup:
        raise RuntimeError(f"SETUP.EXE nicht im Download gefunden: {target}")
    ctypes.windll.shell32.ShellExecuteW(None, "runas", setup, None, os.path.dirname(setup), 1)
    return hashlib.sha256(data).hexdigest()


def gui():
    import tkinter as tk
    from tkinter import messagebox

    BG, CARD, FG, DIM, ACC, BAD, GOOD = "#0d0d14", "#171724", "#e8e8f0", "#8a8aa0", "#7c5cff", "#ff5c7c", "#4ade80"
    root = tk.Tk()
    root.title("Zintix Controller Pollrate")
    root.configure(bg=BG)
    root.geometry("440x430")
    root.resizable(False, False)

    tk.Label(root, text="ZINTIX", bg=BG, fg=ACC, font=("Segoe UI", 20, "bold")).pack(pady=(18, 0))
    tk.Label(root, text="Controller Pollrate", bg=BG, fg=DIM, font=("Segoe UI", 10)).pack()

    card = tk.Frame(root, bg=CARD)
    card.pack(fill="x", padx=24, pady=16)
    status = tk.Label(card, text="", bg=CARD, fg=FG, font=("Segoe UI", 11), wraplength=370, justify="center")
    status.pack(pady=(14, 4))
    hz = tk.Label(card, text="– Hz", bg=CARD, fg=FG, font=("Segoe UI", 34, "bold"))
    hz.pack()
    detail = tk.Label(card, text="", bg=CARD, fg=DIM, font=("Segoe UI", 9))
    detail.pack(pady=(0, 14))

    def button(text, cmd, primary=False):
        b = tk.Button(root, text=text, command=cmd, bg=ACC if primary else CARD, fg=FG, activebackground=ACC,
                      activeforeground=FG, relief="flat", font=("Segoe UI", 10, "bold"), pady=8, cursor="hand2",
                      disabledforeground=DIM)
        b.pack(fill="x", padx=24, pady=4)
        return b

    def set_status(text, color=FG):
        status.config(text=text, fg=color)

    def busy(on):
        for b in (b_scan, b_measure):
            b.config(state="disabled" if on else "normal")
        if on:
            b_install.config(state="disabled")

    def work(fn, ok, msg):
        """Läuft im Thread, damit das Fenster nicht hängt; Fehler landen im Status, das Fenster bleibt offen."""
        busy(True)
        set_status(msg, DIM)

        def run():
            try:
                res = fn()
            except Exception as e:  # shortcut: jede Ausnahme als Text anzeigen statt zu beenden
                text = f"Fehler: {e}" if not isinstance(e, ImportError) else "hidapi fehlt: pip install hidapi"
                root.after(0, lambda: (busy(False), set_status(text, BAD)))
            else:
                root.after(0, lambda: (busy(False), ok(res)))

        threading.Thread(target=run, daemon=True).start()

    def scanned(pad):
        if pad:
            set_status(f"Controller gefunden: {pad.get('product_string') or 'Sony Controller'}", GOOD)
        else:
            set_status("Kein Controller gefunden. USB-Kabel prüfen, dann „Neu suchen“.", BAD)

    def measured(res):
        h, gap = res
        hz.config(text=f"{h:.0f} Hz", fg=GOOD if h >= 950 else FG)
        detail.config(text=f"größte Lücke {gap:.1f} ms")
        if h >= 950:
            set_status("Schon bei ca. 1000 Hz.", GOOD)
        else:
            set_status("Unter 1000 Hz. Treiber kann helfen, falls die Firmware es zulässt.", FG)
            b_install.config(state="normal")

    def installed(sha):
        messagebox.showinfo("HidUsbF", "SETUP.EXE ist offen. Jetzt:\n\n1. [Install Service] klicken\n"
                            "2. Beim Controller 'Filter On Device' anhaken\n3. 1000 Hz wählen, [Restart] klicken\n"
                            "4. USB-Kabel ab- und wieder anstecken, dann hier neu messen.\n\nSHA256 des Downloads:\n" + sha)
        set_status("Nach den Schritten: Neu suchen, dann Messen.", FG)

    def ask_install():
        if messagebox.askyesno("Treiber installieren", "HidUsbF ist ein Kernel-Filtertreiber eines Drittanbieters "
                               "und wird von GitHub geladen. Fortfahren?"):
            work(install_driver, installed, "Lade HidUsbF ...")

    b_scan = button("Controller neu suchen", lambda: work(find_pad, scanned, "Suche ..."), primary=True)
    b_measure = button("Abfragerate messen (5 s)", lambda: work(lambda: measure(5), measured, "Messe ..."))
    b_install = button("Treiber für 1000 Hz installieren", ask_install)
    b_install.config(state="disabled")

    root.after(200, lambda: work(find_pad, scanned, "Suche ..."))
    if "--smoke" in sys.argv:  # CI: Fenster bauen, kurz laufen lassen, schließen
        root.after(1500, root.destroy)
    root.mainloop()


if __name__ == "__main__":
    if sys.argv[1:] == ["--selftest"]:
        h, gap = rate([i / 1000 for i in range(1001)])
        assert round(h) == 1000 and round(gap) == 1, (h, gap)
        print("Selbsttest ok")
    else:
        gui()
