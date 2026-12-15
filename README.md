# Controller auf 1000 Hz (PS4/PS5 per USB, Windows)

Ein Programm allein kann die Rate nicht ändern: Sie wird vom USB-Treiber vorgegeben.
Der Umweg ist der Filtertreiber **HidUsbF** (https://github.com/LordOfMice/hidusbf).

## Automatisch (Fenster mit „Controller neu suchen“, „Messen“ und „Treiber installieren“)
`python measure_poll.py` misst und bietet bei unter 1000 Hz an, HidUsbF zu laden und SETUP.EXE zu starten.
Die letzten Klicks (Install Service, Filter On Device, 1000 Hz, Restart) bleiben von Hand, danach misst das Skript erneut.

## Schritte von Hand
1. Controller per Kabel anschließen. Steam, DS4Windows und andere Controller-Tools beenden.
2. `pip install hidapi`, dann `python measure_poll.py` ausführen und den Ausgangswert notieren.
   (DS4 und DualSense liefern per USB normalerweise etwa 250 Hz.)
3. HidUsbF von GitHub laden, entpacken, `SETUP.EXE` als Administrator starten.
4. **Install Service** klicken, beim Controller-Eintrag **Filter On Device** anhaken,
   Rate **1000 Hz** wählen, **Restart** klicken.
5. Kabel kurz ab- und wieder anstecken, dann `python measure_poll.py` erneut ausführen.

## Hinweise
- Unter Windows 10/11 muss für die gepatchten Treiber evtl. *Speicher-Integrität* abgeschaltet werden
  (Windows-Sicherheit > Gerätesicherheit > Kernisolierung). Das senkt die Sicherheit; danach wieder
  einschalten, falls du die Option nicht brauchst.
- Hängt der Controller weiter bei 250 Hz, begrenzt ihn die Firmware. Dann hilft nichts.
- Rückgängig: in SETUP.EXE **Filter On Device** abwählen und **Restart** klicken.
- Per Bluetooth funktioniert das nicht.
