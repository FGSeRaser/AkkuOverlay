![Akku-Overlay](docs/banner-de.png)

<p align="center">
  <a href="README.md">English</a> · <b>Deutsch</b>
</p>
<p align="center">
  <a href="https://github.com/FGSeRaser/AkkuOverlay/releases/latest"><img src="https://img.shields.io/github/v/release/FGSeRaser/AkkuOverlay?style=for-the-badge&color=4AD68A&label=Download" alt="Neuestes Release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-5CB2FF?style=for-the-badge" alt="Windows 10 und 11">
  <a href="https://github.com/FGSeRaser/AkkuOverlay/actions"><img src="https://img.shields.io/github/actions/workflow/status/FGSeRaser/AkkuOverlay/release.yml?style=for-the-badge&label=Build" alt="Build-Status"></a>
</p>

Mitten in der Runde geht das Headset aus, weil dir keiner gesagt hat, dass es bei 3 % war. **Akku-Overlay** zeigt den Akku von Headset, Maus, Tastatur und Controller auf dem Bildschirm und warnt dich rechtzeitig.

## Die Island

![Island-Animation](docs/island.gif)

Eine kleine Pille, die aufspringt, wenn etwas passiert: alle 10 %, beim Einstecken, wenn der Akku voll ist oder bald leer. Du willst einen freien Bildschirm? Blende die Pille aus, dann siehst du nur noch die Animation.

## Sechs Anzeigen

| Modus | So sieht er aus |
|---|---|
| **Karte** | Name, Prozent, Balken und geschätzte Restzeit |
| **Mini** | Eine schmale Pille, nebeneinander oder untereinander |
| **Ringe** | Ein Akkuring für jedes Gerät |
| **Statusbar** | Dünne Leiste über die ganze Breite, oben oder unten |
| **Island** | Bleibt klein oder unsichtbar, klappt mit Animation auf |
| **Linie** | Ein paar Pixel Farbe am Bildschirmrand |

Nimm eine für den Desktop und eine andere fürs Zocken. Es schaltet von selbst um, Klicks gehen durch, und das Spiel behält den Fokus.

## Bau es dir um

![Sechs Designs](docs/themes.png)
![Eigene Bilder](docs/custom.png)

- **Zieh es hin, wo du willst, und an der Ecke größer.** Jeder Modus merkt sich Platz und Größe.
- **Eigenes Hintergrundbild** mit Zoom, Ausschnitt und Abdunkeln
- **Eigenes Bild pro Gerät**, eigener Name, eigene Warngrenze
- **Sechs Designs** oder deine eigenen Farben, dazu Schrift, Ecken, Rahmen und Balken
- **Eigener Warnton**
- **Deutsch und Englisch**

## Unterstützte Geräte

| Art | Unterstützt | Weg |
|---|---|---|
| Headsets | Viele Modelle von Logitech, Corsair, SteelSeries, HyperX, Audeze, Sony INZONE, EPOS/Sennheiser, ROCCAT, Jabra und Poly ([Liste](https://github.com/Sapd/HeadsetControl)) | HeadsetControl, liegt bei |
| Logitech-Mäuse und -Tastaturen | Modelle, die ihren Akku melden | G HUB oder direkt ohne |
| Razer-Mäuse und -Tastaturen | Viele Funk-Modelle | Direkt |
| ASUS-Mäuse | ROG Chakram, Gladius, Harpe, Keris, Spatha X, Strix, TUF M4, ProArt | Direkt |
| SteelSeries-Mäuse | Aerox 3/5/9, Prime, Rival 3, Rival 650 | Direkt |
| Corsair-Mäuse und -Tastaturen | Alles, wofür iCUE einen Akku meldet | iCUE, siehe unten |
| Controller | Xbox (grobe Stufen), DualSense, DualShock 4 | Direkt |
| Bluetooth | Alles, wofür Windows einen Akkustand kennt | Windows |

**Noch nicht dabei:** ASUS-Headsets über ihren Funk-Stick, die meisten Razer-Headsets und kleinere Mausmarken wie Glorious oder Pulsar.

> [!NOTE]
> Die Unterstützung beruht auf öffentlich dokumentierten Protokollen, und ich kann nicht jedes Gerät besitzen. Fehlt deins oder stimmt der Wert nicht, klick auf **Einstellungen > Geräte > Diagnose kopieren** und füg den Text in ein [Issue](https://github.com/FGSeRaser/AkkuOverlay/issues) ein.

## Installieren

1. `Akku-Overlay.zip` vom [neuesten Release](https://github.com/FGSeRaser/AkkuOverlay/releases/latest) laden und in einen festen Ordner entpacken.
2. `AkkuOverlay.exe` starten. Der Ordner `tools` muss daneben bleiben, Headsets brauchen ihn.
3. Spiele auf **randloses Fenster** stellen. Bei echtem Vollbild hörst du meist nur den Warnton.

Windows warnt eventuell vor einem unbekannten Herausgeber, weil das Programm nicht signiert ist. Wenn du ihm vertraust: **Weitere Informationen > Trotzdem ausführen**. Oder bau es selbst.

**Updates** kommen von dieser Seite und installieren sich selbst, aber nie während eines Spiels. Jeder Download wird mit seiner SHA-256-Prüfsumme verglichen. Abschalten geht unter **Einstellungen > System**.

<details>
<summary><b>Corsair-Mäuse und -Tastaturen</b></summary>

Corsairs Lizenz erlaubt die Weitergabe der Bibliothek nicht eindeutig, deshalb legst du sie selbst dazu:

1. [iCUE SDK](https://github.com/CorsairOfficial/cue-sdk/releases) herunterladen.
2. `redist\x64\iCUESDK.x64_2019.dll` in den Ordner `tools` kopieren.
3. In iCUE die Steuerung durch andere Programme erlauben und Akku-Overlay neu starten.

Die Headsets Virtuoso SE/XT und Void brauchen das nicht.
</details>

<details>
<summary><b>Gut zu wissen</b></summary>

- Es ist ein normales Fenster und greift nicht ins Spiel ein.
- Ins Internet geht es nur für die Update-Suche auf GitHub. Kein Konto, kein Tracking.
- Manche Geräte melden nur eine Spannung, dann sind die Prozente geschätzt.
- `Strg + Alt + A` blendet das Overlay ein und aus.
- `AkkuOverlay.exe --demo` startet mit Beispielgeräten.
</details>

## Selbst bauen

`AkkuOverlay.vbproj` in Visual Studio öffnen (.NET Framework 4.8) oder `dotnet build -c Release`. GitHub baut die EXE bei jedem Push. Für ein neues Release die Version in `src/AssemblyInfo.vb` erhöhen.

## Danke

[HeadsetControl](https://github.com/Sapd/HeadsetControl) läuft als eigenes Programm und kümmert sich um die Headsets. Protokollwissen stammt außerdem aus [LGSTrayBattery](https://github.com/andyvorld/LGSTrayBattery), [OpenRazer](https://github.com/openrazer/openrazer), [G-Helper](https://github.com/seerge/g-helper), [rivalcfg](https://github.com/flozz/rivalcfg) und [SDL](https://github.com/libsdl-org/SDL).

Von [FGSeRaser](https://github.com/FGSeRaser) · [GPL-3.0](LICENSE)
