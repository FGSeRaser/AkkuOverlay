Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Windows.Forms

''' <summary>Einstellungen auf fünf Seiten. Jede Änderung gilt sofort.</summary>
Friend Class EinstellungsFenster
    Inherits Form

    Friend Geaendert As Action = Sub() Return
    Friend Aktualisieren As Action = Sub() Return
    Friend Testen As Action = Sub() Return
    Friend UpdateSuchen As Action = Sub() Return
    Friend Zuruecksetzen As Action = Sub() Return
    Friend NeuAufbauen As Action(Of Integer) = Sub(nr) Return
    Friend Diagnose As Func(Of String) = Function() ""
    Friend Einrichten As Func(Of Modus, Boolean) = Function(m) False
    Friend WirdEingerichtet As Func(Of Boolean) = Function() False

    Private Const BREITE As Integer = 760, HOEHE As Integer = 640, NAV As Integer = 170
    Private Shared einrichtModus As Integer = 0
    Private ReadOnly ein As Einstellungen
    Private ReadOnly f As Single
    Private ReadOnly seiten As New List(Of Panel), knoepfe As New List(Of Button)
    Private ReadOnly laden As New List(Of Action)
    Private ReadOnly vorschauen As New List(Of PictureBox)
    Private staende As New List(Of AkkuStand)
    Private geraeteListe As Panel, leer As Label
    Private laedt As Boolean = True
    Private y As Integer
    Private bildStart As Point, bildX, bildY As Integer

    Friend Sub New(e As Einstellungen, startSeite As Integer)
        ein = e
        Using g = CreateGraphics()
            f = g.DpiX / 96.0F
        End Using
        Text = "Akku-Overlay"
        BackColor = Zeichner.Hintergrund
        ForeColor = Zeichner.Hell
        Font = New Font("Segoe UI", 9.75F)
        FormBorderStyle = FormBorderStyle.FixedSingle
        MaximizeBox = False
        StartPosition = If(startSeite = 0, FormStartPosition.CenterScreen, FormStartPosition.Manual)
        ClientSize = New Size(P(BREITE), P(HOEHE))
        Try
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is IOException
        End Try

        Dim leiste As New Panel() With {.BackColor = Zeichner.Flaeche, .Bounds = New Rectangle(0, 0, P(NAV), P(HOEHE))}
        Controls.Add(leiste)
        leiste.Controls.Add(New Label() With {.Text = "Akku-Overlay", .Font = New Font("Segoe UI", 13, FontStyle.Bold), .Bounds = New Rectangle(P(16), P(18), P(150), P(30))})
        Dim namen = {"Geräte", "Anzeige", "Aussehen", "Meldungen", "System"}
        For i = 0 To 4
            Dim nr = i
            Dim b As New Button() With {.Text = T(namen(i)), .Bounds = New Rectangle(P(8), P(64 + i * 42), P(154), P(38)), .FlatStyle = FlatStyle.Flat, .TextAlign = ContentAlignment.MiddleLeft, .Padding = New Padding(P(6), 0, 0, 0)}
            b.FlatAppearance.BorderSize = 0
            AddHandler b.Click, Sub() SeiteZeigen(nr)
            leiste.Controls.Add(b)
            knoepfe.Add(b)
            Dim s As New Panel() With {.Bounds = New Rectangle(P(NAV), 0, P(BREITE - NAV), P(HOEHE)), .Visible = False}
            Controls.Add(s)
            seiten.Add(s)
        Next
        Dim link As New Label() With {.Text = If(Sprache.Englisch, "by", "von") & " FGSeRaser" & vbLf & "github.com/FGSeRaser", .ForeColor = Zeichner.Blau, .Cursor = Cursors.Hand, .Bounds = New Rectangle(P(16), P(588), P(150), P(42))}
        AddHandler link.Click, Sub() Process.Start(PROFIL)
        leiste.Controls.Add(link)

        GeraeteSeite(seiten(0))
        AnzeigeSeite(seiten(1))
        AussehenSeite(seiten(2))
        MeldungSeite(seiten(3))
        SystemSeite(seiten(4))
        SeiteZeigen(startSeite)
        Uebernehmen()
    End Sub

    Private Function P(px As Integer) As Integer
        Return CInt(px * f)
    End Function

    Private Sub SeiteZeigen(nr As Integer)
        For i = 0 To 4
            seiten(i).Visible = i = nr
            knoepfe(i).BackColor = If(i = nr, Zeichner.Linie, Zeichner.Flaeche)
            knoepfe(i).ForeColor = If(i = nr, Zeichner.Hell, Zeichner.Grau)
        Next
    End Sub

    ' ---------- Bausteine ----------
    Private Sub Kopf(s As Panel, titel As String)
        s.Controls.Add(New Label() With {.Text = T(titel), .Font = New Font("Segoe UI", 13, FontStyle.Bold), .Bounds = New Rectangle(P(24), P(18), P(500), P(30))})
        y = 60
    End Sub

    Private Sub Zeile(s As Panel, titel As String, c As Control, breit As Integer)
        s.Controls.Add(New Label() With {.Text = T(titel), .Bounds = New Rectangle(P(24), P(y), P(534 - breit), P(28)), .TextAlign = ContentAlignment.MiddleLeft})
        c.Bounds = New Rectangle(P(566 - breit), P(y), P(breit), P(28))
        c.AccessibleName = T(titel)
        If TypeOf c Is Schalter OrElse TypeOf c Is Regler Then c.BackColor = Zeichner.Hintergrund
        s.Controls.Add(c)
        y += 36
    End Sub

    Private Sub AnAus(s As Panel, titel As String, lesen As Func(Of Boolean), schreiben As Action(Of Boolean))
        Dim c As New Schalter()
        laden.Add(Sub() c.Checked = lesen())
        AddHandler c.CheckedChanged, Sub() Merken(Sub() schreiben(c.Checked))
        Zeile(s, titel, c, 60)
    End Sub

    Private Sub Schieben(s As Panel, titel As String, min As Integer, max As Integer, schritt As Integer, einheit As String, lesen As Func(Of Integer), schreiben As Action(Of Integer), Optional textMax As String = "")
        Dim c As New Regler() With {.Minimum = min, .Maximum = max, .Schritt = schritt, .Einheit = einheit, .TextMax = textMax}
        laden.Add(Sub() c.Value = lesen())
        AddHandler c.Geaendert, Sub() Merken(Sub() schreiben(c.Value))
        Zeile(s, titel, c, 280)
    End Sub

    Private Function Waehlen(s As Panel, titel As String, werte As String(), lesen As Func(Of Integer), schreiben As Action(Of Integer)) As Auswahl
        Dim c As New Auswahl()
        c.Items.AddRange(werte)
        laden.Add(Sub() c.SelectedIndex = Math.Max(0, Math.Min(lesen(), c.Items.Count - 1)))
        AddHandler c.SelectedIndexChanged, Sub() Merken(Sub() schreiben(c.SelectedIndex))
        Zeile(s, titel, c, 220)
        Return c
    End Function

    Private Function Knopf(s As Panel, beschriftung As String, x As Integer, oben As Integer, breit As Integer, klick As Action) As Button
        Dim b As New Button() With {.Text = T(beschriftung), .Bounds = New Rectangle(P(x), P(oben), P(breit), P(34)), .FlatStyle = FlatStyle.Flat, .BackColor = Zeichner.Flaeche}
        b.FlatAppearance.BorderColor = Zeichner.Linie
        AddHandler b.Click, Sub() klick()
        s.Controls.Add(b)
        Return b
    End Function

    Private Function Vorschaufeld(s As Panel, h As Integer) As PictureBox
        Dim v As New PictureBox() With {.SizeMode = PictureBoxSizeMode.CenterImage, .BackColor = Zeichner.Flaeche, .Bounds = New Rectangle(P(24), P(y), P(542), P(h))}
        s.Controls.Add(v)
        vorschauen.Add(v)
        y += h + 10
        Return v
    End Function

    Private Sub Merken(setzen As Action)
        If laedt Then Return
        setzen()
        Geaendert()
        VorschauMalen()
    End Sub

    Private Shared Function ModusNamen(mitAus As Boolean) As String()
        Dim n = {"Karte", "Mini", "Ringe", "Statusbar", "Island", "Linie"}.Select(Function(x) T(x)).ToList()
        If mitAus Then n.Add(T("Nur Meldungen"))
        Return n.ToArray()
    End Function

    Private Function BildWaehlen() As String
        Using d As New OpenFileDialog() With {.Filter = T("Bilder") & "|*.png;*.jpg;*.jpeg;*.bmp;*.gif", .Title = T("Bild wählen")}
            If d.ShowDialog(Me) <> DialogResult.OK Then Return ""
            Try
                Return Einstellungen.BildUebernehmen(d.FileName)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is OutOfMemoryException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is UnauthorizedAccessException
                MessageBox.Show(Me, T("Das Bild lässt sich nicht öffnen: ") & ex.Message, "Akku-Overlay")   ' OutOfMemory = kein Bildformat
                Return ""
            End Try
        End Using
    End Function

    ' ---------- Geräte ----------
    Private Sub GeraeteSeite(s As Panel)
        Kopf(s, "Geräte")
        For Each k In {Tuple.Create("Anzeigen", 24, 70), Tuple.Create("Bild", 100, 50), Tuple.Create("Name im Overlay", 154, 180), Tuple.Create("Akku", 346, 70), Tuple.Create("Warnen bei", 420, 150)}
            s.Controls.Add(New Label() With {.Text = T(k.Item1), .ForeColor = Zeichner.Grau, .Bounds = New Rectangle(P(k.Item2), P(56), P(k.Item3), P(22))})
        Next
        geraeteListe = New Panel() With {.Bounds = New Rectangle(0, P(82), P(588), P(480)), .AutoScroll = True}
        s.Controls.Add(geraeteListe)
        leer = New Label() With {.Text = T("Noch kein Gerät mit Akku gefunden." & vbLf & "Schalte dein Headset oder deine Maus ein und klick auf Neu suchen."), .ForeColor = Zeichner.Grau, .Bounds = New Rectangle(P(24), P(14), P(520), P(60))}
        geraeteListe.Controls.Add(leer)
        Knopf(s, "Neu suchen", 24, 584, 180, Sub() Aktualisieren())
        Knopf(s, "Diagnose kopieren", 216, 584, 190, Sub() DiagnoseZeigen())
    End Sub

    Private Sub SymbolSetzen(b As Button, w As GeraeteWahl, art As GeraeteArt)
        Dim klein As New Bitmap(P(24), P(24)), eigenes = Bilder.Holen(w.Bild)
        Using g = Graphics.FromImage(klein)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            If eigenes Is Nothing Then
                Zeichner.Symbol(g, art, 0, 0, klein.Width, Zeichner.Hell)
            Else
                Dim k = Math.Min(klein.Width / eigenes.Width, klein.Height / eigenes.Height)
                g.DrawImage(eigenes, CSng((klein.Width - eigenes.Width * k) / 2), CSng((klein.Height - eigenes.Height * k) / 2), CSng(eigenes.Width * k), CSng(eigenes.Height * k))
            End If
        End Using
        Dim alt = b.Image
        b.Image = klein
        If alt IsNot Nothing Then alt.Dispose()
    End Sub

    Private Sub GeraeteAuffrischen()
        ' Zeilen nur neu bauen, wenn Geräte dazukommen oder verschwinden. Sonst verliert man beim Tippen den Cursor.
        Dim kennung = String.Join("|", staende.Select(Function(x) x.Id & x.Name))
        If CStr(geraeteListe.Tag) <> kennung Then
            geraeteListe.Tag = kennung
            geraeteListe.SuspendLayout()
            For Each c In geraeteListe.Controls.Cast(Of Control)().Where(Function(x) x IsNot leer).ToList()
                geraeteListe.Controls.Remove(c)
                c.Dispose()
            Next
            For i = 0 To staende.Count - 1
                Dim s = staende(i), w = ein.Wahl(s), oben = 6 + i * 44
                Dim an As New Schalter() With {.Bounds = New Rectangle(P(20), P(oben), P(56), P(30)), .BackColor = Zeichner.Hintergrund, .Checked = w.Zeigen, .AccessibleName = s.Name & " " & T("anzeigen")}
                AddHandler an.CheckedChanged, Sub() Merken(Sub() w.Zeigen = an.Checked)
                Dim bild As New Button() With {.Bounds = New Rectangle(P(98), P(oben - 2), P(38), P(34)), .FlatStyle = FlatStyle.Flat, .BackColor = Zeichner.Flaeche, .AccessibleName = T("Bild wählen")}
                bild.FlatAppearance.BorderColor = Zeichner.Linie
                SymbolSetzen(bild, w, s.Art)
                AddHandler bild.Click, Sub()
                                           Dim neu = If(w.Bild <> "", "", BildWaehlen())   ' zweiter Klick nimmt das Bild wieder weg
                                           Merken(Sub() w.Bild = neu)
                                           SymbolSetzen(bild, w, s.Art)
                                       End Sub
                Dim name As New TextBox() With {.Bounds = New Rectangle(P(154), P(oben + 2), P(178), P(26)), .BackColor = Zeichner.Flaeche, .ForeColor = Zeichner.Hell, .BorderStyle = BorderStyle.FixedSingle, .MaxLength = 30,
                    .Text = If(w.EigenerName <> "", w.EigenerName, s.Name), .AccessibleName = T("Name im Overlay")}
                AddHandler name.TextChanged, Sub() Merken(Sub() w.EigenerName = If(name.Text.Trim() = s.Name, "", name.Text.Trim()))
                Dim stand As New Label() With {.Name = "stand" & i, .Bounds = New Rectangle(P(346), P(oben), P(68), P(30)), .TextAlign = ContentAlignment.MiddleLeft, .Font = New Font(Font, FontStyle.Bold)}
                Dim grenze As New Regler() With {.Minimum = 0, .Maximum = 50, .Schritt = 5, .TextMin = T("Standard"), .Bounds = New Rectangle(P(414), P(oben), P(152), P(30)), .BackColor = Zeichner.Hintergrund, .AccessibleName = T("Warnen bei")}
                grenze.Value = w.Grenze
                AddHandler grenze.Geaendert, Sub() Merken(Sub() w.Grenze = grenze.Value)
                geraeteListe.Controls.AddRange({an, bild, name, stand, grenze})
            Next
            geraeteListe.ResumeLayout()
        End If
        leer.Visible = staende.Count = 0
        For i = 0 To staende.Count - 1
            Dim l = geraeteListe.Controls.Find("stand" & i, False).First(), s = ein.Angepasst(staende(i))
            l.Text = s.Anzeige
            l.ForeColor = Zeichner.Farbe(s, Farbwelt.Alle(0))
        Next
    End Sub

    ' ---------- Anzeige ----------
    Private Sub AnzeigeSeite(s As Panel)
        Kopf(s, "Anzeige")
        AnAus(s, "Overlay anzeigen", Function() ein.Sichtbar, Sub(v) ein.Sichtbar = v)
        Waehlen(s, "Am Desktop", ModusNamen(True), Function() ein.ModusDesktop, Sub(v)
                                                                                    ein.ModusDesktop = v
                                                                                    ModusWechseln(v)
                                                                                End Sub)
        Waehlen(s, "Beim Zocken", ModusNamen(True), Function() ein.ModusSpiel, Sub(v)
                                                                                   ein.ModusSpiel = v
                                                                                   ModusWechseln(v)
                                                                               End Sub)
        y += 6
        Vorschaufeld(s, 136)
        Waehlen(s, "Modus einrichten", ModusNamen(False), Function() einrichtModus, Sub(v) ModusWechseln(v))
        Waehlen(s, "Position", {"Oben rechts", "Oben links", "Unten rechts", "Unten links", "Oben Mitte", "Unten Mitte", "Selbst gezogen"}.Select(Function(x) T(x)).ToArray(), Function() ein.Plaetze(einrichtModus).Ort, Sub(v) ein.Plaetze(einrichtModus).Ort = v)
        Schieben(s, "Größe", 50, 300, 5, " %", Function() ein.Plaetze(einrichtModus).Groesse, Sub(v) ein.Plaetze(einrichtModus).Groesse = v)
        Schieben(s, "Deckkraft am Desktop", 20, 100, 5, " %", Function() ein.Deckkraft, Sub(v) ein.Deckkraft = v)
        Schieben(s, "Deckkraft beim Zocken", 20, 100, 5, " %", Function() ein.DeckkraftSpiel, Sub(v) ein.DeckkraftSpiel = v)
        Waehlen(s, "Island zwischen Meldungen", {T("Klein sichtbar"), T("Ausgeblendet")}, Function() ein.InselRuhe, Sub(v) ein.InselRuhe = v)
        AnAus(s, "Mini-Anzeige untereinander", Function() ein.MiniSenkrecht, Sub(v) ein.MiniSenkrecht = v)
        Dim b = Knopf(s, "Overlay einrichten", 24, 592, 210, Sub() Einrichten(CType(einrichtModus, Modus)))
        laden.Add(Sub() b.Text = T(If(WirdEingerichtet(), "Einrichten beenden", "Overlay einrichten")))
        s.Controls.Add(New Label() With {.Text = T("Ziehen verschiebt, eine Ecke oder das Mausrad ändert die Größe."), .ForeColor = Zeichner.Grau, .Font = New Font("Segoe UI", 8.5F), .Bounds = New Rectangle(P(246), P(592), P(324), P(36)), .TextAlign = ContentAlignment.MiddleLeft})
    End Sub

    Private Sub ModusWechseln(v As Integer)
        Dim laeuft = WirdEingerichtet()
        If laeuft Then Einrichten(CType(einrichtModus, Modus))
        If v < Modus.Aus Then einrichtModus = v
        If laeuft Then Einrichten(CType(einrichtModus, Modus))
        Uebernehmen()
    End Sub

    ' ---------- Aussehen ----------
    Private Sub AussehenSeite(s As Panel)
        Kopf(s, "Aussehen")
        Dim v = Vorschaufeld(s, 136)
        AddHandler v.MouseDown, Sub(o, e)
                                    bildStart = e.Location
                                    bildX = ein.BildX : bildY = ein.BildY
                                End Sub
        AddHandler v.MouseMove, Sub(o, e)
                                    v.Cursor = If(ein.HintergrundBild = "", Cursors.Default, Cursors.SizeAll)
                                    If e.Button <> MouseButtons.Left OrElse ein.HintergrundBild = "" Then Return
                                    Dim nx = Math.Max(0, Math.Min(100, bildX - (e.X - bildStart.X) * 60 \ P(100))), ny = Math.Max(0, Math.Min(100, bildY - (e.Y - bildStart.Y) * 60 \ P(100)))
                                    Merken(Sub()
                                               ein.BildX = nx : ein.BildY = ny
                                           End Sub)
                                End Sub
        Waehlen(s, "Design", Farbwelt.Alle.Select(Function(x) T(x.Name)).Concat({T("Eigenes")}).ToArray(), Function() ein.Design, Sub(n)
                                                                                                                                     If n = Farbwelt.Alle.Length AndAlso ein.EigeneFarben.Length <> 9 Then ein.EigeneFarben = ein.Welt().Werte()
                                                                                                                                     ein.Design = n
                                                                                                                                     Uebernehmen()
                                                                                                                                 End Sub)
        Farbreihe(s)
        Dim wahl = Knopf(s, "Bild wählen", 286, y, 136, Sub()
                                                            Dim neu = BildWaehlen()
                                                            If neu <> "" Then Merken(Sub() ein.HintergrundBild = neu)
                                                        End Sub)
        Dim weg = Knopf(s, "Bild entfernen", 430, y, 136, Sub() Merken(Sub() ein.HintergrundBild = ""))
        wahl.Height = P(28) : weg.Height = P(28)
        s.Controls.Add(New Label() With {.Text = T("Hintergrundbild"), .Bounds = New Rectangle(P(24), P(y), P(300), P(28)), .TextAlign = ContentAlignment.MiddleLeft})
        y += 36
        Schieben(s, "Bild zoomen", 100, 400, 5, " %", Function() ein.BildZoom, Sub(n) ein.BildZoom = n)
        Schieben(s, "Bild abdunkeln", 0, 90, 5, " %", Function() ein.BildDunkel, Sub(n) ein.BildDunkel = n)
        Schieben(s, "Ecken", 0, 24, 1, " px", Function() ein.Ecken, Sub(n) ein.Ecken = n)
        Dim schriften = FontFamily.Families.Where(Function(x) x.IsStyleAvailable(FontStyle.Regular)).Select(Function(x) x.Name).ToList()
        Waehlen(s, "Schrift", schriften.ToArray(), Function() Math.Max(0, schriften.IndexOf(ein.Schrift)), Sub(n) ein.Schrift = schriften(n))
        Waehlen(s, "Balken", {T("Glatt"), T("Segmente")}, Function() ein.BalkenStil, Sub(n) ein.BalkenStil = n)
        AnAus(s, "Rahmen zeigen", Function() ein.Rahmen, Sub(n) ein.Rahmen = n)
        AnAus(s, "Namen zeigen", Function() ein.NamenZeigen, Sub(n) ein.NamenZeigen = n)
        s.Controls.Add(New Label() With {.Text = T("Im Vorschaufeld ziehen verschiebt das Bild."), .ForeColor = Zeichner.Grau, .Font = New Font("Segoe UI", 8.5F), .Bounds = New Rectangle(P(24), P(y + 2), P(500), P(22))})
    End Sub

    Private Sub Farbreihe(s As Panel)
        s.Controls.Add(New Label() With {.Text = T("Farben"), .Bounds = New Rectangle(P(24), P(y), P(200), P(28)), .TextAlign = ContentAlignment.MiddleLeft})
        Dim tipp As New ToolTip()
        Dim felder = {Tuple.Create("Hintergrund", 0), Tuple.Create("Rahmen", 1), Tuple.Create("Text", 3), Tuple.Create("Gut", 5), Tuple.Create("Mittel", 6), Tuple.Create("Schwach", 7), Tuple.Create("Laden", 8)}
        For i = 0 To felder.Length - 1
            Dim nr = felder(i).Item2
            Dim b As New Button() With {.Bounds = New Rectangle(P(566 - (felder.Length - i) * 40 + 8), P(y), P(32), P(28)), .FlatStyle = FlatStyle.Flat, .AccessibleName = T(felder(i).Item1)}
            b.FlatAppearance.BorderColor = Zeichner.Grau
            tipp.SetToolTip(b, T(felder(i).Item1))
            laden.Add(Sub() b.BackColor = Color.FromArgb(255, Color.FromArgb(ein.Welt().Werte()(nr))))
            AddHandler b.Click, Sub()
                                    Using d As New ColorDialog() With {.Color = b.BackColor, .FullOpen = True}
                                        If d.ShowDialog(Me) <> DialogResult.OK Then Return
                                        Dim w = ein.Welt().Werte()
                                        w(nr) = d.Color.ToArgb() And &HFFFFFF
                                        ' Nebenfarben passend mitziehen
                                        If nr = 0 Then w(2) = Mischen(w(0), w(3), 0.18)
                                        If nr = 0 OrElse nr = 3 Then w(4) = Mischen(w(0), w(3), 0.68)
                                        Merken(Sub()
                                                   ein.EigeneFarben = w
                                                   ein.Design = Farbwelt.Alle.Length
                                               End Sub)
                                        Uebernehmen()
                                    End Using
                                End Sub
            s.Controls.Add(b)
        Next
        y += 36
    End Sub

    Private Shared Function Mischen(a As Integer, b As Integer, t As Double) As Integer
        Dim raus = 0
        For Each v In {16, 8, 0}
            raus = raus Or CInt(((a >> v) And 255) * (1 - t) + ((b >> v) And 255) * t) << v
        Next
        Return raus
    End Function

    ' ---------- Meldungen ----------
    Private Sub MeldungSeite(s As Panel)
        Kopf(s, "Meldungen")
        Schieben(s, "Warnen bei", 5, 50, 1, " %", Function() ein.WarnGrenze, Sub(v) ein.WarnGrenze = v)
        AnAus(s, "Noch mal warnen bei 10 % und 5 %", Function() ein.NochmalWarnen, Sub(v) ein.NochmalWarnen = v)
        Dim stufen = {0, 5, 10, 20, 25}
        Waehlen(s, "Zwischenstand melden", stufen.Select(Function(x) If(x = 0, T("Aus"), T("alle") & " " & x & " %")).ToArray(), Function() Array.IndexOf(stufen, ein.StufenMelden), Sub(v) ein.StufenMelden = stufen(v))
        AnAus(s, "Melden, wenn ein Akku voll ist", Function() ein.VollMelden, Sub(v) ein.VollMelden = v)
        AnAus(s, "Melden, wenn das Laden beginnt", Function() ein.LadenMelden, Sub(v) ein.LadenMelden = v)
        AnAus(s, "Melden, wenn ein Gerät angeht", Function() ein.VerbundenMelden, Sub(v) ein.VerbundenMelden = v)
        AnAus(s, "Beim Zocken nur vor leerem Akku warnen", Function() ein.ImSpielNurWarnen, Sub(v) ein.ImSpielNurWarnen = v)
        Schieben(s, "Anzeigedauer", 3, 30, 1, T(" Sek."), Function() ein.HinweisSekunden, Sub(v) ein.HinweisSekunden = v)
        AnAus(s, "Animationen", Function() ein.Animationen, Sub(v) ein.Animationen = v)
        AnAus(s, "Warnton abspielen", Function() ein.Ton, Sub(v) ein.Ton = v)
        Schieben(s, "Lautstärke des Warntons", 5, 100, 5, " %", Function() ein.Lautstaerke, Sub(v) ein.Lautstaerke = v)
        y += 10
        Knopf(s, "Meldung testen", 24, y, 200, Sub() Testen())
        Dim t2 = Knopf(s, "Eigenen Ton wählen (WAV)", 236, y, 250, Sub() TonWaehlen())
        laden.Add(Sub() t2.Text = T(If(ein.TonDatei = "", "Eigenen Ton wählen (WAV)", "Ton zurücksetzen")))
    End Sub

    Private Sub TonWaehlen()
        If ein.TonDatei <> "" Then
            ein.TonDatei = ""
        Else
            Using d As New OpenFileDialog() With {.Filter = T("WAV-Dateien") & "|*.wav"}
                If d.ShowDialog(Me) <> DialogResult.OK Then Return
                ein.TonDatei = d.FileName
            End Using
        End If
        Geaendert()
        Uebernehmen()
    End Sub

    ' ---------- System ----------
    Private Sub SystemSeite(s As Panel)
        Kopf(s, "System")
        Waehlen(s, "Sprache", {T("Wie Windows"), "Deutsch", "English"}, Function() ein.Sprachwahl, Sub(v)
                                                                                                      ein.Sprachwahl = v
                                                                                                      BeginInvoke(New Action(Sub() NeuAufbauen(4)))
                                                                                                  End Sub)
        AnAus(s, "Mit Windows starten", Function() Einstellungen.Autostart, Sub(v)
                                                                              Try
                                                                                  Einstellungen.Autostart = v
                                                                              Catch ex As Exception
                                                                                  MessageBox.Show(Me, T("Autostart ließ sich nicht ändern: ") & ex.Message, "Akku-Overlay")
                                                                              End Try
                                                                          End Sub)
        AnAus(s, "Updates automatisch installieren", Function() ein.AutoUpdate, Sub(v) ein.AutoUpdate = v)
        AnAus(s, "Strg + Alt + A blendet das Overlay ein und aus", Function() ein.Kuerzel, Sub(v) ein.Kuerzel = v)
        AnAus(s, "Geschätzte Restzeit anzeigen", Function() ein.RestzeitZeigen, Sub(v) ein.RestzeitZeigen = v)
        Schieben(s, "Geräte nur zeigen unter", 10, 100, 5, " %", Function() ein.NurUnter, Sub(v) ein.NurUnter = v, T("immer"))
        Schieben(s, "Akku abfragen alle", 15, 300, 15, T(" Sek."), Function() ein.Abstand, Sub(v) ein.Abstand = v)
        Schieben(s, "Corsair-Headset nur alle", 1, 30, 1, T(" Min."), Function() ein.CorsairMinuten, Sub(v) ein.CorsairMinuten = v)
        Dim schirme = Enumerable.Range(1, Math.Max(1, Screen.AllScreens.Length)).Select(Function(i) If(i = 1, T("Hauptbildschirm"), T("Bildschirm") & " " & i)).ToArray()
        Waehlen(s, "Overlay auf", schirme, Function() ein.Bildschirm, Sub(v) ein.Bildschirm = v)
        y += 10
        Knopf(s, "Nach Updates suchen", 24, y, 200, Sub() UpdateSuchen())
        Knopf(s, "Alles zurücksetzen", 236, y, 200, Sub()
                                                       If MessageBox.Show(Me, T("Alle Einstellungen, Namen und Bilder zurücksetzen?"), "Akku-Overlay", MessageBoxButtons.YesNo) = DialogResult.Yes Then Zuruecksetzen()
                                                   End Sub)
        s.Controls.Add(New Label() With {.Text = T("Version") & " " & Application.ProductVersion, .ForeColor = Zeichner.Grau, .Bounds = New Rectangle(P(24), P(600), P(300), P(24))})
    End Sub

    Private Sub DiagnoseZeigen()
        Try
            Clipboard.SetText("Akku-Overlay " & Application.ProductVersion & vbCrLf & Environment.OSVersion.ToString() & vbCrLf & Diagnose())
            MessageBox.Show(Me, T("Die Diagnose ist kopiert. Du kannst sie jetzt mit Strg + V einfügen."), "Akku-Overlay")
        Catch ex As System.Runtime.InteropServices.ExternalException
            MessageBox.Show(Me, T("Kopieren ging nicht: ") & ex.Message, "Akku-Overlay")
        End Try
    End Sub

    ' ---------- Abläufe ----------
    Friend Sub Uebernehmen()
        laedt = True
        For Each a In laden
            a()
        Next
        laedt = False
        VorschauMalen()
    End Sub

    Friend Sub StandZeigen(neu As List(Of AkkuStand))
        staende = neu
        laedt = True
        GeraeteAuffrischen()
        laedt = False
        VorschauMalen()
    End Sub

    Private Sub VorschauMalen()
        Dim st = Stil.Aus(ein), l = staende.Where(Function(s) ein.Wahl(s).Zeigen).Select(Function(s) ein.Angepasst(s)).ToList()
        If l.Count = 0 Then l.Add(New AkkuStand With {.Name = T("Beispiel"), .Prozent = 64})
        For Each v In vorschauen
            Dim m = CType(einrichtModus, Modus), k As Bitmap
            If m = Modus.Insel Then
                k = Zeichner.Insel(Nothing, l(0), MeldungsArt.Stufe, 1, st, f)
            Else
                k = Zeichner.Malen(m, l.Take(If(m = Modus.Karte, 2, 5)).ToList(), st, f, v.Width)
            End If
            Dim alt = v.Image
            v.Image = k
            If alt IsNot Nothing Then alt.Dispose()
        Next
        If geraeteListe IsNot Nothing AndAlso CStr(geraeteListe.Tag) <> "" Then GeraeteAuffrischen()
    End Sub
End Class
