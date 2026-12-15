"""Misst die echte USB-Abfragerate (Hz) eines Sony-Controllers (DS4/DualSense).

Windows:  pip install hidapi   dann:  python measure_poll.py [Sekunden]
Selbsttest ohne Controller:  python measure_poll.py --selftest
"""
import sys
import time

SONY = 0x054C  # shortcut: nur Sony-Pads, andere Hersteller per VID erweitern


def rate(stamps):
    """Hz und max. Lücke in ms aus Zeitstempeln (Sekunden)."""
    if len(stamps) < 2:
        return 0.0, 0.0
    gaps = [b - a for a, b in zip(stamps, stamps[1:])]
    return (len(stamps) - 1) / (stamps[-1] - stamps[0]), max(gaps) * 1000


def measure(seconds):
    import hid  # pip install hidapi

    devs = [d for d in hid.enumerate(SONY, 0) if d["usage_page"] == 1 and d["usage"] in (4, 5)]
    if not devs:
        sys.exit("Kein Sony-Controller gefunden (per USB-Kabel verbunden? Steam/DS4Windows beenden).")
    dev = hid.device()
    dev.open_path(devs[0]["path"])
    stamps, end = [], time.perf_counter() + seconds
    while time.perf_counter() < end:
        if dev.read(64, 100):
            stamps.append(time.perf_counter())
    return rate(stamps)


ZIP_URL = "https://github.com/LordOfMice/hidusbf/raw/master/hidusbf.zip"  # Alternative: hidusbfn.zip


def install_driver():
    """Lädt HidUsbF, entpackt es und startet SETUP.EXE als Admin (nur Windows)."""
    import ctypes, hashlib, io, os, tempfile, urllib.request, zipfile

    data = urllib.request.urlopen(ZIP_URL, timeout=60).read()
    print("SHA256 des Downloads:", hashlib.sha256(data).hexdigest())
    target = os.path.join(tempfile.gettempdir(), "hidusbf")
    zipfile.ZipFile(io.BytesIO(data)).extractall(target)
    setup = next((os.path.join(r, f) for r, _, fs in os.walk(target) for f in fs if f.lower() == "setup.exe"), None)
    if not setup:
        sys.exit(f"SETUP.EXE nicht im Download gefunden: {target}")
    ctypes.windll.shell32.ShellExecuteW(None, "runas", setup, None, os.path.dirname(setup), 1)
    print("""
SETUP.EXE ist offen. Jetzt von Hand (HidUsbF hat keinen Silent-Modus):
  1. [Install Service] klicken
  2. Beim Controller 'Filter On Device' anhaken
  3. Rate 1000 Hz wählen, [Restart] klicken
Dann das Kabel kurz abziehen und wieder anstecken.""")
    input("Danach Enter drücken zum Nachmessen... ")


if __name__ == "__main__":
    if sys.argv[1:] == ["--selftest"]:
        hz, gap = rate([i / 1000 for i in range(1001)])
        assert round(hz) == 1000 and round(gap) == 1, (hz, gap)
        print("Selbsttest ok")
        sys.exit()
    secs = float(sys.argv[1]) if len(sys.argv) > 1 else 5
    hz, gap = measure(secs)
    print(f"{hz:.0f} Hz (größte Lücke {gap:.1f} ms)")
    if hz >= 950:
        sys.exit("Schon bei ~1000 Hz, nichts zu tun.")
    if input("Unter 1000 Hz. HidUsbF-Treiber (Kernel-Filtertreiber) laden und installieren? [j/N] ").lower() != "j":
        sys.exit()
    install_driver()
    hz, gap = measure(secs)
    print(f"Danach: {hz:.0f} Hz (größte Lücke {gap:.1f} ms)")
    if hz < 950:
        print("Immer noch unter 1000 Hz: Die Firmware des Controllers begrenzt ihn wahrscheinlich.")
