Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Media
Imports System.Text
Imports System.Threading
Imports System.Windows.Forms

Friend Module Programm
    Friend Const PROFIL As String = "https://github.com/FGSeRaser"

    <STAThread>
    Friend Sub Main(args As String())
        Abfrage.Demo = args.Contains("--demo")
        Dim nachUpdate = args.Contains("--nach-update")
        Sprache.Setzen(Einstellungen.Laden().Sprachwahl)
        Using sperre As New Mutex(False, "FGSeRaser.AkkuOverlay")
            Dim frei As Boolean
            Try
                frei = sperre.WaitOne(If(nachUpdate, 15000, 0))
            Catch ex As AbandonedMutexException
                frei = True   ' die alte Version wurde hart beendet
            End Try
            If Not frei Then
                MessageBox.Show(T("Akku-Overlay läuft schon. Du findest es unten rechts neben der Uhr."), "Akku-Overlay")
                Return
            End If
            Aktualisierung.Aufraeumen()
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)
            Application.Run(New Steuerung(nachUpdate))
            sperre.ReleaseMutex()
        End Using
    End Sub
End Module

''' <summary>Hält alles zusammen: Abfrage, Overlay, Meldungen und Symbol neben der Uhr.</summary>
Friend Class Steuerung
    Inherits ApplicationContext

    Private ein As Einstellungen
    Private ReadOnly anzeige As New OverlayFenster()
    Private ReadOnly insel As New InselSteuerung()
    Private ReadOnly tray As New NotifyIcon()
    Private ReadOnly takt As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Private ReadOnly wecker As New AutoResetEvent(False)
    Private ReadOnly warner As New Warner(), restzeit As New RestzeitSchaetzer(), beobachter As New Beobachter()
    Private menuSichtbar, menuEinrichten As ToolStripMenuItem
    Private ReadOnly trayGriffe As New Queue(Of IntPtr)
    Private staende As New List(Of AkkuStand)
    Private diagnose As String = "Noch keine Abfrage."
    Private fenster As EinstellungsFenster
    Private letztesBild As String = ""
    Private ReadOnly dpi As Single
    Private beendet As Boolean
    ' Einrichten mit der Maus
    Private einrichten As Boolean, einModus As Modus, startGroesse As Integer
    ' Updates
    Private naechsteSuche As Date = Date.Now.AddSeconds(20)
    Private suchtUpdate As Boolean, updateFund As Aktualisierung.Fund

    Friend Sub New(nachUpdate As Boolean)
        Dim neu = Einstellungen.Neu() AndAlso Not Abfrage.Demo
        ein = Einstellungen.Laden()
        Using g = Graphics.FromHwnd(IntPtr.Zero)
            dpi = g.DpiX / 96.0F
        End Using
        Dim h1 = anzeige.Handle, h2 = insel.Fenster.Handle   ' Fenster anlegen, damit die Abfrage sich melden kann
        insel.Ort = Function(g) InselOrt(g)
        For Each w In {anzeige, insel.Fenster}
            Dim dieses = w
            AddHandler w.Gezogen, Sub(lage) Gezogen(dieses, lage)
            AddHandler w.Skaliert, Sub(f, fertig) Skaliert(f, fertig)
        Next
        MenuBauen()
        AddHandler tray.DoubleClick, Sub() EinstellungenOeffnen()
        TraySetzen()
        tray.Visible = True
        AddHandler anzeige.Tastenkuerzel, Sub() SichtbarUmschalten()
        KuerzelSetzen()
        InselStil()

        AddHandler takt.Tick, Sub() Tick()
        takt.Start()
        Dim faden As New Thread(AddressOf AbfrageSchleife) With {.IsBackground = True, .Name = "Akku-Abfrage"}
        faden.Start()
        If neu OrElse Abfrage.Demo Then EinstellungenOeffnen()
        If nachUpdate Then tray.ShowBalloonTip(5000, "Akku-Overlay", T("Aktualisiert auf Version") & " " & Application.ProductVersion, ToolTipIcon.Info)
    End Sub

    Private Sub MenuBauen()
        Dim menu As New ContextMenuStrip()
        menuSichtbar = New ToolStripMenuItem(T("Overlay anzeigen")) With {.Checked = ein.Sichtbar}
        AddHandler menuSichtbar.Click, Sub() SichtbarUmschalten()
        menuEinrichten = New ToolStripMenuItem(T(If(einrichten, "Einrichten beenden", "Overlay einrichten")))
        AddHandler menuEinrichten.Click, Sub() EinrichtenUmschalten(CType(ein.ModusDesktop, Modus))
        menu.Items.Add(T("Einstellungen"), Nothing, Sub() EinstellungenOeffnen())
        menu.Items.Add(T("Jetzt aktualisieren"), Nothing, Sub() wecker.Set())
        menu.Items.Add(New ToolStripSeparator())
        menu.Items.Add(menuSichtbar)
        menu.Items.Add(menuEinrichten)
        menu.Items.Add(New ToolStripSeparator())
        menu.Items.Add(T("Nach Updates suchen"), Nothing, Sub() UpdateSuchen(vonHand:=True))
        menu.Items.Add(T("FGSeRaser auf GitHub"), Nothing, Sub() Process.Start(PROFIL))
        menu.Items.Add(T("Beenden"), Nothing, Sub() Schluss())
        Dim alt = tray.ContextMenuStrip
        tray.ContextMenuStrip = menu
        If alt IsNot Nothing Then alt.Dispose()
    End Sub

    ' ---------- Abfrage ----------
    Private Sub AbfrageSchleife()
        While Not beendet
            Dim protokoll As New StringBuilder()
            Abfrage.CorsairSekunden = ein.CorsairMinuten * 60
            Abfrage.NormalSekunden = ein.Abstand
            Dim neu = Abfrage.Alle(protokoll)
            Try
                anzeige.BeginInvoke(New Action(Sub() Uebernehmen(neu, protokoll.ToString())))
            Catch ex As InvalidOperationException
                Return   ' Programm wird gerade beendet
            End Try
            ' Kein Gerät gefunden: öfter nachsehen, damit es nach dem Einschalten schnell auftaucht
            wecker.WaitOne(If(neu.Count = 0, Math.Min(15, ein.Abstand), ein.Abstand) * 1000)
        End While
    End Sub

    Private Sub Uebernehmen(neu As List(Of AkkuStand), protokoll As String)
        Dim vorher = ein.Geraete.Count
        diagnose = protokoll
        restzeit.Vergessen(neu.Select(Function(x) x.Id).ToList())
        For Each s In neu
            restzeit.Eintragen(s, Date.Now)
        Next
        staende = neu
        Dim alle = Liste(auchVersteckte:=True), leise = ein.ImSpielNurWarnen AndAlso SpielBildschirm() IsNot Nothing
        Dim gemeldet As New HashSet(Of String)
        InselStil()
        For Each s In alle
            If warner.Pruefen(s, s.Grenze, ein.NochmalWarnen) Then
                gemeldet.Add(s.Id)
                Melden(s, MeldungsArt.Schwach)
            End If
            If warner.GeradeVoll(s) AndAlso ein.VollMelden AndAlso Not leise Then
                gemeldet.Add(s.Id)
                Melden(s, MeldungsArt.Voll)
            End If
        Next
        For Each m In beobachter.Neues(alle, ein.StufenMelden)
            Dim an = If(m.Value = MeldungsArt.Laden, ein.LadenMelden, If(m.Value = MeldungsArt.Verbunden, ein.VerbundenMelden, True))
            If an AndAlso Not leise AndAlso Not gemeldet.Contains(m.Key.Id) AndAlso ein.Sichtbar Then Melden(m.Key, m.Value)
        Next
        If ein.Geraete.Count <> vorher Then ein.Speichern()
        TraySetzen()
        Zeichnen()
        If fenster IsNot Nothing Then fenster.StandZeigen(staende)
    End Sub

    Private Function Liste(Optional auchVersteckte As Boolean = False) As List(Of AkkuStand)
        Return staende.Where(Function(s) auchVersteckte OrElse (ein.Wahl(s).Zeigen AndAlso (ein.NurUnter >= 100 OrElse s.Prozent <= ein.NurUnter))).Select(Function(s) ein.Angepasst(s)).ToList()
    End Function

    Private Sub Melden(s As AkkuStand, art As MeldungsArt)
        insel.Melden(s, art)
        If ein.Ton AndAlso art = MeldungsArt.Schwach Then Klang.Warnton(ein.Lautstaerke, ein.TonDatei)
    End Sub

    ' ---------- Zeichnen ----------
    Private Sub Tick()
        Zeichnen()
        If anzeige.Visible Then anzeige.NachVorn()
        If insel.Fenster.Visible Then insel.Fenster.NachVorn()
        If Date.Now >= naechsteSuche Then
            naechsteSuche = Date.Now.AddHours(12)
            If ein.AutoUpdate AndAlso Not Abfrage.Demo Then UpdateSuchen(vonHand:=False)
        End If
        If updateFund IsNot Nothing AndAlso Not suchtUpdate AndAlso SpielBildschirm() Is Nothing AndAlso fenster Is Nothing AndAlso Not einrichten Then UpdateInstallieren()
    End Sub

    Private Function Overlayschirm() As Screen
        Dim schirme = Screen.AllScreens
        Return If(ein.Bildschirm > 0 AndAlso ein.Bildschirm < schirme.Length, schirme.OrderByDescending(Function(x) x.Primary).ElementAt(ein.Bildschirm), Screen.PrimaryScreen)
    End Function

    Private Sub InselStil()
        insel.Stil = Stil.Aus(ein)
        insel.Faktor = dpi * ein.Plaetze(Modus.Insel).Groesse / 100.0F
        insel.Animiert = ein.Animationen
        insel.Sekunden = ein.HinweisSekunden
    End Sub

    Private Function InselOrt(g As Size) As Point
        Dim s = If(einrichten, Overlayschirm(), If(SpielBildschirm(), Overlayschirm()))
        Return ein.Plaetze(Modus.Insel).Punkt(s.Bounds, g, 0)
    End Function

    Private Sub Zeichnen()
        If einrichten Then Return
        Dim schirm = Overlayschirm(), spielSchirm = SpielBildschirm()
        Dim spiel = spielSchirm IsNot Nothing AndAlso spielSchirm.DeviceName = schirm.DeviceName
        Dim m = CType(If(spiel, ein.ModusSpiel, ein.ModusDesktop), Modus), geraete = Liste()
        InselStil()
        insel.Deckkraft = If(spiel, Math.Max(60, ein.DeckkraftSpiel), ein.Deckkraft)
        insel.Ruhe = If(ein.Sichtbar AndAlso m = Modus.Insel AndAlso ein.InselRuhe = 0, geraete, Nothing)
        insel.RuheZeigen()

        If Not ein.Sichtbar OrElse m = Modus.Aus OrElse m = Modus.Insel OrElse (geraete.Count = 0 AndAlso (m <> Modus.Karte OrElse spiel OrElse staende.Count > 0)) Then
            If anzeige.Visible Then anzeige.Hide()
            letztesBild = ""
            Return
        End If
        Dim st = Stil.Aus(ein), platz = ein.Plaetze(m), r = If(spiel OrElse m = Modus.Leiste OrElse m = Modus.Linie, schirm.Bounds, schirm.WorkingArea)
        ' Nur neu malen, wenn sich wirklich etwas geändert hat
        Dim stempel = String.Join("|", geraete.Select(Function(s) s.Id & s.Name & s.Prozent & s.Laedt & s.Grenze & s.Rest & s.Bild)) & "#" &
            String.Join(",", m, spiel, r, platz.Ort, platz.Groesse, platz.KanteX, platz.KanteY, platz.AbstandX, platz.AbstandY, ein.Deckkraft, ein.DeckkraftSpiel, Sprache.Englisch, st.Stempel())
        If stempel = letztesBild Then Return
        letztesBild = stempel
        Dim bild = Zeichner.Malen(m, geraete, st, dpi * platz.Groesse / 100.0F, r.Width)
        anzeige.Zeigen(bild, platz.Punkt(r, bild.Size, If(m = Modus.Leiste OrElse m = Modus.Linie, 0, CInt(12 * dpi))), If(spiel, ein.DeckkraftSpiel, ein.Deckkraft))
    End Sub

    ''' <summary>Bildschirm, auf dem ein Vollbild-Fenster im Vordergrund ist (auch randloses Fenster), sonst Nothing.</summary>
    Private Shared Function SpielBildschirm() As Screen
        Dim h = GetForegroundWindow()
        If h = IntPtr.Zero Then Return Nothing
        Dim klasse As New StringBuilder(128)
        GetClassName(h, klasse, 128)
        Select Case klasse.ToString()
            Case "Progman", "WorkerW", "Shell_TrayWnd", "XamlExplorerHostIslandWindow", "#32769" : Return Nothing
        End Select
        Dim r As RECHTECK
        If Not GetWindowRect(h, r) Then Return Nothing
        Dim s = Screen.FromHandle(h), b = s.Bounds
        Return If(r.Left <= b.Left AndAlso r.Top <= b.Top AndAlso r.Right >= b.Right AndAlso r.Bottom >= b.Bottom, s, Nothing)
    End Function

    ' ---------- Einrichten mit der Maus ----------
    Private Function Beispiele() As List(Of AkkuStand)
        Dim l = Liste()
        If l.Count = 0 Then l.Add(New AkkuStand With {.Name = T("Beispiel"), .Prozent = 64})
        Return l
    End Function

    Private Function EinrichtenFenster() As OverlayFenster
        Return If(einModus = Modus.Insel, insel.Fenster, anzeige)
    End Function

    Private Sub EinrichtenMalen(Optional lage As Rectangle? = Nothing)
        Dim platz = ein.Plaetze(einModus), r = Overlayschirm().Bounds, f = dpi * platz.Groesse / 100.0F
        Dim bild = If(einModus = Modus.Insel, Zeichner.Insel(Beispiele(), Beispiele()(0), MeldungsArt.Stufe, 1, Stil.Aus(ein), f), Zeichner.Malen(einModus, Beispiele(), Stil.Aus(ein), f, r.Width))
        Dim ort = If(lage.HasValue, lage.Value.Location, platz.Punkt(r, bild.Size, If(einModus >= Modus.Leiste, 0, CInt(12 * dpi))))
        EinrichtenFenster().Zeigen(Zeichner.MitGriffen(bild), ort, 100)
    End Sub

    Friend Function EinrichtenUmschalten(m As Modus) As Boolean
        If Not einrichten Then
            einModus = If(m = Modus.Aus, Modus.Insel, m)
            einrichten = True
            ein.Sichtbar = True
            anzeige.Hide()
            insel.Fenster.Hide()
            startGroesse = 0
            EinrichtenFenster().Einrichten = True
            EinrichtenMalen()
            EinrichtenFenster().NachVorn()
            tray.ShowBalloonTip(5000, T("Overlay einrichten"), T("Ziehen verschiebt, eine Ecke oder das Mausrad ändert die Größe."), ToolTipIcon.Info)
        Else
            EinrichtenFenster().Einrichten = False
            EinrichtenFenster().Hide()
            einrichten = False
            letztesBild = ""
            Geaendert()
        End If
        menuEinrichten.Text = T(If(einrichten, "Einrichten beenden", "Overlay einrichten"))
        If fenster IsNot Nothing Then fenster.Uebernehmen()
        Return einrichten
    End Function

    Private Sub Gezogen(w As OverlayFenster, lage As Rectangle)
        If Not einrichten OrElse w IsNot EinrichtenFenster() Then Return
        ' Auf den Bildschirm wechseln, auf dem die Mitte des Overlays liegt
        Dim s = Screen.FromPoint(New Point(lage.X + lage.Width \ 2, lage.Y + lage.Height \ 2)), platz = ein.Plaetze(einModus)
        ein.Bildschirm = Math.Max(0, Screen.AllScreens.OrderByDescending(Function(x) x.Primary).Select(Function(x) x.DeviceName).ToList().IndexOf(s.DeviceName))
        If einModus = Modus.Leiste OrElse einModus = Modus.Linie Then
            platz.Ort = If(Cursor.Position.Y < s.Bounds.Top + s.Bounds.Height \ 2, 4, 5)   ' nur oben oder unten
        Else
            Dim war = platz.Ort
            platz.Merken(s.Bounds, lage)
            If war <> platz.Ort AndAlso fenster IsNot Nothing Then fenster.Uebernehmen()
        End If
        EinrichtenMalen()
    End Sub

    Private Sub Skaliert(faktor As Double, fertig As Boolean)
        If Not einrichten Then Return
        Dim platz = ein.Plaetze(einModus)
        If startGroesse = 0 Then startGroesse = platz.Groesse
        platz.Groesse = Math.Max(50, Math.Min(300, CInt(startGroesse * faktor)))
        If fertig Then startGroesse = 0
        EinrichtenMalen()
        If fenster IsNot Nothing AndAlso fertig Then fenster.Uebernehmen()
    End Sub

    ' ---------- Bedienung ----------
    Private Sub TraySetzen()
        Dim l = Liste(auchVersteckte:=True)
        Using bild = Zeichner.TrayBild(l.OrderBy(Function(x) x.Prozent).FirstOrDefault())
            Dim h = bild.GetHicon()
            Using roh = Icon.FromHandle(h)
                Dim alt = tray.Icon
                tray.Icon = CType(roh.Clone(), Icon)
                If alt IsNot Nothing Then alt.Dispose()
            End Using
            trayGriffe.Enqueue(h)
            If trayGriffe.Count > 2 Then DestroyIcon(trayGriffe.Dequeue())
        End Using
        Dim s = If(l.Count = 0, "Akku-Overlay: " & T("kein Gerät an"), String.Join(vbLf, l.Select(Function(x) x.Name & ": " & x.Anzeige & If(x.Laedt, " (" & T("lädt") & ")", ""))))
        tray.Text = If(s.Length > 63, s.Substring(0, 62) & "…", s)
    End Sub

    Private Sub SichtbarUmschalten()
        ein.Sichtbar = Not ein.Sichtbar
        Geaendert()
        If fenster IsNot Nothing Then fenster.Uebernehmen()
    End Sub

    Private Sub KuerzelSetzen()
        UnregisterHotKey(anzeige.Handle, 1)
        If ein.Kuerzel Then RegisterHotKey(anzeige.Handle, 1, 1 Or 2, CInt(Keys.A))   ' Strg + Alt + A
    End Sub

    Private Sub Geaendert()
        ein.Speichern()
        KuerzelSetzen()
        menuSichtbar.Checked = ein.Sichtbar
        TraySetzen()
        If einrichten Then EinrichtenMalen() Else Zeichnen()
    End Sub

    Private Sub EinstellungenOeffnen(Optional seite As Integer = 0)
        If fenster Is Nothing Then
            Dim f As New EinstellungsFenster(ein, seite) With {
                .Geaendert = AddressOf Geaendert,
                .Aktualisieren = Sub() wecker.Set(),
                .Diagnose = Function() diagnose,
                .Einrichten = Function(m) EinrichtenUmschalten(m),
                .WirdEingerichtet = Function() einrichten,
                .UpdateSuchen = Sub() UpdateSuchen(vonHand:=True),
                .NeuAufbauen = Sub(nr)
                                   Sprache.Setzen(ein.Sprachwahl)
                                   MenuBauen()
                                   letztesBild = ""
                                   Dim alt = fenster
                                   fenster = Nothing
                                   EinstellungenOeffnen(nr)
                                   fenster.Location = alt.Location
                                   alt.Dispose()
                                   Geaendert()
                               End Sub,
                .Zuruecksetzen = Sub()
                                     If einrichten Then EinrichtenUmschalten(einModus)
                                     Dim neu As New Einstellungen()
                                     neu.Pruefen()
                                     ein = neu
                                     fenster.NeuAufbauen(4)
                                 End Sub,
                .Testen = Sub()
                              Dim s = Beispiele()(0)
                              s.Prozent = s.Grenze : s.Stufe = "" : s.Laedt = False
                              InselStil()
                              Melden(s, MeldungsArt.Schwach)
                              insel.Melden(Beispiele().Last(), MeldungsArt.Stufe)
                          End Sub}
            fenster = f
            AddHandler f.FormClosed, Sub()
                                         If fenster Is f Then fenster = Nothing
                                         If einrichten Then EinrichtenUmschalten(einModus)
                                     End Sub
            f.StandZeigen(staende)
        End If
        fenster.Show()
        fenster.Activate()
    End Sub

    ' ---------- Updates ----------
    Private Sub UpdateSuchen(vonHand As Boolean)
        If suchtUpdate Then Return
        suchtUpdate = True
        ThreadPool.QueueUserWorkItem(Sub()
                                         Dim fund As Aktualisierung.Fund = Nothing, fehler = ""
                                         Try
                                             fund = Aktualisierung.Suchen()
                                         Catch ex As Exception
                                             fehler = Abfrage.Wurzel(ex)
                                         End Try
                                         AufOberflaeche(Sub()
                                                            suchtUpdate = False
                                                            updateFund = fund
                                                            If Not vonHand Then Return
                                                            If fehler <> "" Then
                                                                MessageBox.Show(T("Die Update-Suche hat nicht geklappt: ") & fehler, "Akku-Overlay")
                                                            ElseIf fund Is Nothing Then
                                                                MessageBox.Show(T("Du hast die neueste Version.") & " (" & Application.ProductVersion & ")", "Akku-Overlay")
                                                            Else
                                                                UpdateInstallieren()
                                                            End If
                                                        End Sub)
                                     End Sub)
    End Sub

    Private Sub UpdateInstallieren()
        Dim f = updateFund
        updateFund = Nothing
        suchtUpdate = True
        ThreadPool.QueueUserWorkItem(Sub()
                                         Dim fehler = ""
                                         Try
                                             Aktualisierung.Installieren(f)
                                         Catch ex As Exception
                                             fehler = Abfrage.Wurzel(ex)
                                         End Try
                                         AufOberflaeche(Sub()
                                                            suchtUpdate = False
                                                            If fehler <> "" Then
                                                                tray.ShowBalloonTip(8000, "Akku-Overlay", T("Das Update ließ sich nicht installieren: ") & fehler, ToolTipIcon.Warning)
                                                                Return
                                                            End If
                                                            Process.Start(Application.ExecutablePath, "--nach-update")
                                                            Schluss()
                                                        End Sub)
                                     End Sub)
    End Sub

    Private Sub AufOberflaeche(a As Action)
        Try
            anzeige.BeginInvoke(a)
        Catch ex As InvalidOperationException
            ' Programm wird gerade beendet
        End Try
    End Sub

    Private Sub Schluss()
        beendet = True
        takt.Stop()
        UnregisterHotKey(anzeige.Handle, 1)
        wecker.Set()
        tray.Visible = False
        ExitThread()
    End Sub
End Class

''' <summary>Kurzer Zweiklang oder eigene WAV-Datei über das Standard-Ausgabegerät.</summary>
Friend Module Klang
    Private spieler As SoundPlayer

    Friend Sub Warnton(lautstaerke As Integer, datei As String)
        Try
            If spieler IsNot Nothing Then spieler.Dispose()
            spieler = If(datei <> "" AndAlso File.Exists(datei), New SoundPlayer(datei), New SoundPlayer(Erzeugen(lautstaerke)))
            spieler.Play()
        Catch ex As Exception
            SystemSounds.Exclamation.Play()   ' z. B. kaputte WAV-Datei
        End Try
    End Sub

    Private Function Erzeugen(lautstaerke As Integer) As MemoryStream
        Const RATE As Integer = 44100
        Dim n = CInt(RATE * 0.75), ms As New MemoryStream(), w As New BinaryWriter(ms)
        w.Write(Encoding.ASCII.GetBytes("RIFF")) : w.Write(36 + n * 2) : w.Write(Encoding.ASCII.GetBytes("WAVEfmt "))
        w.Write(16) : w.Write(1S) : w.Write(1S) : w.Write(RATE) : w.Write(RATE * 2) : w.Write(2S) : w.Write(16S)
        w.Write(Encoding.ASCII.GetBytes("data")) : w.Write(n * 2)
        For i = 0 To n - 1
            Dim t = i / RATE, wert = 0.0
            For Each ton In {New Double() {0, 740}, New Double() {0.22, 554}}
                Dim u = t - ton(0)
                If u >= 0 Then wert += Math.Sin(2 * Math.PI * ton(1) * u) * Math.Exp(-u * 8) * Math.Min(1, u * 200)
            Next
            w.Write(CShort(wert * 180 * lautstaerke))
        Next
        w.Flush()
        ms.Position = 0
        Return ms
    End Function
End Module
