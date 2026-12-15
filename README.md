# Syntax

Windows-Controller-Tool: liest einen PS4/PS5- oder Xbox-Controller, formt die Sticks (Deadzone, Anti-Deadzone,
Maxzone, Kurven, ADS-Kurve, Force circular) und gibt einen virtuellen Xbox-360-Controller aus.
Mit Live-Anzeige der Abfragerate, wählbarer Xbox-Abfragerate (250 bis 8000 Hz) und Treiber-Hilfe für 1000 Hz bei PlayStation-Controllern.

## Voraussetzungen
- Windows 10/11 64-bit
- ViGEmBus (Reiter „System“ > Download)
- Optional HidHide, damit Spiele nur den virtuellen Controller sehen
- PlayStation-Controller per USB-Kabel (Bluetooth wird nicht unterstützt)

## Bauen
GitHub Actions baut `SyntaxPad.exe` bei jedem Push auf `main` (Artifacts) und bei Tags `v*` als Release.
Secret `DISCORD_WEBHOOK_URL` setzen, dann wird die EXE (oder bei Überlänge der Link) in Discord gepostet.
