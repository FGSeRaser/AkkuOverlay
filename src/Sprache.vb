Imports System.Collections.Generic
Imports System.Globalization

''' <summary>Deutsch ist im Code, Englisch kommt aus der Tabelle.</summary>
Friend Module Sprache
    Friend Englisch As Boolean

    ''' <summary>0 = wie Windows, 1 = Deutsch, 2 = Englisch</summary>
    Friend Sub Setzen(wahl As Integer)
        Englisch = wahl = 2 OrElse (wahl = 0 AndAlso CultureInfo.InstalledUICulture.TwoLetterISOLanguageName <> "de")
    End Sub

    Friend Function T(deutsch As String) As String
        Dim e As String = Nothing
        Return If(Englisch AndAlso Tabelle.TryGetValue(deutsch, e), e, deutsch)
    End Function

    Friend ReadOnly Tabelle As New Dictionary(Of String, String) From {
        {"Akku-Overlay läuft schon. Du findest es unten rechts neben der Uhr.", "Akku-Overlay is already running. Look for it next to the clock."},
        {"Einstellungen", "Settings"}, {"Jetzt aktualisieren", "Refresh now"}, {"Overlay anzeigen", "Show overlay"}, {"Beenden", "Exit"},
        {"FGSeRaser auf GitHub", "FGSeRaser on GitHub"}, {"Kein Gerät an", "No device on"}, {"kein Gerät an", "no device on"}, {"lädt", "charging"},
        {"Overlay einrichten", "Arrange overlay"}, {"Einrichten beenden", "Finish arranging"},
        {"Ziehen verschiebt, eine Ecke oder das Mausrad ändert die Größe.", "Drag to move. Use a corner or the mouse wheel to resize."},
        {"Geräte", "Devices"}, {"Anzeige", "Display"}, {"Aussehen", "Look"}, {"Meldungen", "Alerts"}, {"System", "System"},
        {"Anzeigen", "Show"}, {"Name im Overlay", "Name in overlay"}, {"Akku", "Battery"}, {"Warnen bei", "Warn at"}, {"Bild", "Icon"}, {"Bild wählen", "Choose picture"}, {"Standard", "Default"},
        {"Noch kein Gerät mit Akku gefunden." & vbLf & "Schalte dein Headset oder deine Maus ein und klick auf Neu suchen.", "No device with a battery found yet." & vbLf & "Turn on your headset or mouse and click Search again."},
        {"Neu suchen", "Search again"}, {"Diagnose kopieren", "Copy diagnostics"},
        {"Am Desktop", "On the desktop"}, {"Beim Zocken", "While gaming"}, {"Karte", "Card"}, {"Mini", "Mini"}, {"Ringe", "Rings"}, {"Statusbar", "Status bar"}, {"Island", "Island"}, {"Linie", "Edge line"}, {"Nur Meldungen", "Alerts only"},
        {"Modus einrichten", "Mode to arrange"}, {"Position", "Position"}, {"Größe", "Size"},
        {"Oben rechts", "Top right"}, {"Oben links", "Top left"}, {"Unten rechts", "Bottom right"}, {"Unten links", "Bottom left"}, {"Oben Mitte", "Top center"}, {"Unten Mitte", "Bottom center"}, {"Selbst gezogen", "Placed by hand"},
        {"Deckkraft am Desktop", "Opacity on the desktop"}, {"Deckkraft beim Zocken", "Opacity while gaming"},
        {"Island zwischen Meldungen", "Island between alerts"}, {"Klein sichtbar", "Stays small"}, {"Ausgeblendet", "Hidden"},
        {"Mini-Anzeige untereinander", "Stack mini display vertically"}, {"Overlay auf", "Overlay on"}, {"Hauptbildschirm", "Main screen"}, {"Bildschirm", "Screen"},
        {"Design", "Theme"}, {"Dunkel", "Dark"}, {"Hell", "Light"}, {"Schwarz (OLED)", "Black (OLED)"}, {"Synthwave", "Synthwave"}, {"Frost", "Frost"}, {"Blutmond", "Blood moon"}, {"Eigenes", "Custom"},
        {"Farben", "Colors"}, {"Hintergrund", "Background"}, {"Rahmen", "Border"}, {"Text", "Text"}, {"Gut", "Good"}, {"Mittel", "Medium"}, {"Schwach", "Low"}, {"Laden", "Charging"},
        {"Hintergrundbild", "Background picture"}, {"Bild entfernen", "Remove picture"}, {"Bild zoomen", "Picture zoom"}, {"Bild abdunkeln", "Dim picture"},
        {"Im Vorschaufeld ziehen verschiebt das Bild.", "Drag inside the preview to move the picture."},
        {"Ecken", "Corners"}, {"Schrift", "Font"}, {"Balken", "Bar style"}, {"Glatt", "Smooth"}, {"Segmente", "Segments"}, {"Rahmen zeigen", "Show border"}, {"Namen zeigen", "Show names"},
        {"Noch mal warnen bei 10 % und 5 %", "Warn again at 10% and 5%"}, {"Zwischenstand melden", "Progress alerts"}, {"Aus", "Off"}, {"alle", "every"},
        {"Melden, wenn ein Akku voll ist", "Alert when a battery is full"}, {"Melden, wenn das Laden beginnt", "Alert when charging starts"}, {"Melden, wenn ein Gerät angeht", "Alert when a device turns on"},
        {"Beim Zocken nur vor leerem Akku warnen", "While gaming, only warn about low battery"}, {"Anzeigedauer", "Duration"}, {"Animationen", "Animations"},
        {"Warnton abspielen", "Play warning sound"}, {"Lautstärke des Warntons", "Warning volume"}, {"Meldung testen", "Test alert"}, {"Eigenen Ton wählen (WAV)", "Choose own sound (WAV)"}, {"Ton zurücksetzen", "Reset sound"},
        {"Sprache", "Language"}, {"Wie Windows", "Same as Windows"}, {"Mit Windows starten", "Start with Windows"}, {"Strg + Alt + A blendet das Overlay ein und aus", "Ctrl + Alt + A shows and hides the overlay"},
        {"Geschätzte Restzeit anzeigen", "Show estimated time left"}, {"Geräte nur zeigen unter", "Only show devices below"}, {"immer", "always"}, {"Akku abfragen alle", "Check battery every"}, {" Sek.", " sec"}, {"Corsair-Headset nur alle", "Corsair headset only every"}, {" Min.", " min"},
        {"Alles zurücksetzen", "Reset everything"}, {"Alle Einstellungen, Namen und Bilder zurücksetzen?", "Reset all settings, names and pictures?"}, {"Version", "Version"},
        {"Die Diagnose ist kopiert. Du kannst sie jetzt mit Strg + V einfügen.", "Diagnostics copied. Paste them with Ctrl + V."}, {"Kopieren ging nicht: ", "Copying failed: "},
        {"Autostart ließ sich nicht ändern: ", "Could not change autostart: "}, {"Einstellungen konnten nicht gespeichert werden: ", "Could not save settings: "}, {"Das Bild lässt sich nicht öffnen: ", "Could not open the picture: "}, {"Bilder", "Pictures"}, {"WAV-Dateien", "WAV files"},
        {"Akku fast leer", "Battery low"}, {"ans Kabel", "needs charging"}, {"Akku voll", "Fully charged"}, {"kann vom Kabel", "can be unplugged"}, {"Wird geladen", "Charging"}, {"Verbunden", "Connected"}, {"Zwischenstand", "Battery update"},
        {"noch ca.", "about"}, {"Min.", "min left"}, {"Std.", "hrs left"}, {"leer", "empty"}, {"schwach", "low"}, {"mittel", "medium"}, {"voll", "full"}, {"Beispiel", "Example"},
        {"Nach Updates suchen", "Check for updates"}, {"Updates automatisch installieren", "Install updates automatically"}, {"Aktualisiert auf Version", "Updated to version"}, {"Du hast die neueste Version.", "You have the latest version."},
        {"Die Update-Suche hat nicht geklappt: ", "Could not check for updates: "}, {"Das Update ließ sich nicht installieren: ", "Could not install the update: "}, {"anzeigen", "show"}}
End Module
