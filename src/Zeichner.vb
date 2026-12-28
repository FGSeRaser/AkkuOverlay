Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Drawing.Text
Imports System.IO
Imports System.Linq

''' <summary>Farben eines Designs. Das Einstellungsfenster bleibt immer dunkel.</summary>
Friend Class Farbwelt
    Public Name As String
    Public Hintergrund, Rand, Spur, Hell, Grau, Gut, Mittel, Schwach, Laden As Color

    Friend Shared ReadOnly Alle As Farbwelt() = {
        New Farbwelt("Dunkel", &H12151C, &H3A4354, &H343C4C, &HF0F3F8, &HA0AABA, &H4AD68A, &HFABE46, &HFF625C, &H5CB2FF),
        New Farbwelt("Hell", &HF7F8FA, &HC9CFD9, &HDDE2E9, &H161A22, &H586273, &H12804A, &HA35E00, &HC62828, &H1565C0),
        New Farbwelt("Schwarz (OLED)", &H0, &H2A2A2A, &H2C2C2C, &HFFFFFF, &HA8A8A8, &H3DDC84, &HFFC247, &HFF5A52, &H64B5FF),
        New Farbwelt("Synthwave", &H1B1033, &HE64FC4, &H3B2763, &HFDEBFF, &HB9A3E0, &H35E8D8, &HFFC857, &HFF5C8D, &H7FA8FF),
        New Farbwelt("Frost", &H0E2233, &H3E7596, &H27465C, &HEAF8FF, &H9CC1D4, &H62E2C6, &HFFD37A, &HFF7A7A, &H8AD4FF),
        New Farbwelt("Blutmond", &H1A0A0C, &H7A1F28, &H45191E, &HFFEDEA, &HCB9D9A, &HE9C46A, &HFF9248, &HFF4F4F, &H7DB7FF)}

    Friend Sub New(n As String, ParamArray f As Integer())
        Name = n
        Hintergrund = C(f(0)) : Rand = C(f(1)) : Spur = C(f(2)) : Hell = C(f(3)) : Grau = C(f(4)) : Gut = C(f(5)) : Mittel = C(f(6)) : Schwach = C(f(7)) : Laden = C(f(8))
    End Sub

    Friend Function Werte() As Integer()
        Return {Hintergrund, Rand, Spur, Hell, Grau, Gut, Mittel, Schwach, Laden}.Select(Function(x) x.ToArgb() And &HFFFFFF).ToArray()
    End Function

    Private Shared Function C(rgb As Integer) As Color
        Return Color.FromArgb(255, Color.FromArgb(rgb))
    End Function
End Class

''' <summary>Alles, was das Aussehen bestimmt, in einem Paket.</summary>
Friend Class Stil
    Public Welt As Farbwelt = Farbwelt.Alle(0)
    Public Schrift As String = "Segoe UI"
    Public Ecken As Single = 13
    Public Rahmen, Namen, Restzeit As Boolean
    Public Segmente, Senkrecht As Boolean
    Public Bild As String = ""
    Public BildX As Single = 0.5F, BildY As Single = 0.5F, Zoom As Single = 1, Dunkel As Single

    Friend Shared Function Aus(e As Einstellungen) As Stil
        Return New Stil With {.Welt = e.Welt(), .Schrift = e.Schrift, .Ecken = e.Ecken, .Rahmen = e.Rahmen, .Namen = e.NamenZeigen, .Restzeit = e.RestzeitZeigen, .Segmente = e.BalkenStil = 1,
            .Senkrecht = e.MiniSenkrecht, .Bild = e.HintergrundBild, .BildX = e.BildX / 100.0F, .BildY = e.BildY / 100.0F, .Zoom = e.BildZoom / 100.0F, .Dunkel = e.BildDunkel / 100.0F}
    End Function

    Friend Function Stempel() As String
        Return String.Join(",", String.Join(",", Welt.Werte()), Schrift, Ecken, Rahmen, Namen, Restzeit, Segmente, Senkrecht, Bild, BildX, BildY, Zoom, Dunkel)
    End Function
End Class

''' <summary>Lädt Bilder einmal und hält sie bereit, ohne die Datei zu sperren.</summary>
Friend Module Bilder
    Private ReadOnly speicher As New Dictionary(Of String, Bitmap)

    Friend Function Holen(pfad As String) As Bitmap
        If String.IsNullOrEmpty(pfad) Then Return Nothing
        Dim b As Bitmap = Nothing
        If speicher.TryGetValue(pfad, b) Then Return b
        Try
            Using ms As New MemoryStream(File.ReadAllBytes(pfad)), roh = Image.FromStream(ms)
                ' Große Fotos verkleinern, sonst ruckelt die Animation
                Dim f = Math.Min(1.0, 1600.0 / Math.Max(roh.Width, roh.Height))
                b = New Bitmap(Math.Max(1, CInt(roh.Width * f)), Math.Max(1, CInt(roh.Height * f)), PixelFormat.Format32bppPArgb)
                Using g = Graphics.FromImage(b)
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic
                    g.DrawImage(roh, New Rectangle(0, 0, b.Width, b.Height))
                End Using
            End Using
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is UnauthorizedAccessException
            b = Nothing   ' Bild fehlt oder ist kaputt: ohne Bild weiterzeichnen
        End Try
        speicher(pfad) = b
        Return b
    End Function
End Module

''' <summary>Malt alle Anzeigen und Symbole.</summary>
Friend Module Zeichner
    ' Farben der Bedienfenster
    Friend ReadOnly Hintergrund As Color = Color.FromArgb(18, 21, 28)
    Friend ReadOnly Flaeche As Color = Color.FromArgb(29, 34, 44)
    Friend ReadOnly Linie As Color = Color.FromArgb(58, 67, 84)
    Friend ReadOnly Hell As Color = Color.FromArgb(240, 243, 248)
    Friend ReadOnly Grau As Color = Color.FromArgb(160, 170, 186)
    Friend ReadOnly Blau As Color = Color.FromArgb(92, 178, 255)

    Friend Function Farbe(s As AkkuStand, w As Farbwelt) As Color
        If s.Laedt Then Return w.Laden
        If s.Prozent <= s.Grenze Then Return w.Schwach
        If s.Prozent <= s.Grenze + 15 Then Return w.Mittel
        Return w.Gut
    End Function

    ' ---------- Grundlagen ----------
    Private Function Leinwand(b As Single, h As Single, f As Single, ByRef g As Graphics) As Bitmap
        Dim bild As New Bitmap(Math.Max(1, CInt(Math.Ceiling(b * f))), Math.Max(1, CInt(Math.Ceiling(h * f))), PixelFormat.Format32bppArgb)
        g = Graphics.FromImage(bild)
        g.SmoothingMode = SmoothingMode.AntiAlias
        g.PixelOffsetMode = PixelOffsetMode.HighQuality
        g.InterpolationMode = InterpolationMode.HighQualityBilinear
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit
        g.ScaleTransform(f, f)
        Return bild
    End Function

    Private Function Schrift(st As Stil, px As Single, Optional fett As Boolean = False) As Font
        Try
            Return New Font(st.Schrift, px, If(fett, FontStyle.Bold, FontStyle.Regular), GraphicsUnit.Pixel)
        Catch ex As ArgumentException   ' manche Schriften kennen keine normale oder fette Form
            Return New Font("Segoe UI", px, If(fett, FontStyle.Bold, FontStyle.Regular), GraphicsUnit.Pixel)
        End Try
    End Function

    Friend Function Rund(r As RectangleF, radius As Single) As GraphicsPath
        Dim p As New GraphicsPath(), d = Math.Min(radius * 2, Math.Min(r.Width, r.Height))
        If d < 1 Then
            p.AddRectangle(r)
            Return p
        End If
        p.AddArc(r.X, r.Y, d, d, 180, 90)
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90)
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90)
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90)
        p.CloseFigure()
        Return p
    End Function

    ''' <summary>Hintergrundform mit Farbe, eigenem Bild und Rahmen.</summary>
    Private Sub Kasten(g As Graphics, r As RectangleF, radius As Single, st As Stil, Optional rand As Color = Nothing)
        r.Inflate(-0.75F, -0.75F)
        Using p = Rund(r, radius), grund As New SolidBrush(st.Welt.Hintergrund)
            g.FillPath(grund, p)
            Dim bild = Bilder.Holen(st.Bild)
            If bild IsNot Nothing Then
                Dim s = Math.Max(r.Width / bild.Width, r.Height / bild.Height) * st.Zoom
                Using pinsel As New TextureBrush(bild, WrapMode.TileFlipXY), decke As New SolidBrush(Color.FromArgb(CInt(255 * st.Dunkel), st.Welt.Hintergrund))
                    pinsel.TranslateTransform(r.X + (r.Width - bild.Width * s) * st.BildX, r.Y + (r.Height - bild.Height * s) * st.BildY)
                    pinsel.ScaleTransform(s, s)
                    g.FillPath(pinsel, p)
                    g.FillPath(decke, p)
                End Using
            End If
            If st.Rahmen OrElse Not rand.IsEmpty Then
                Using stift As New Pen(If(rand.IsEmpty, st.Welt.Rand, rand), 1.3F)
                    g.DrawPath(stift, p)
                End Using
            End If
        End Using
    End Sub

    Private Sub Schreibe(g As Graphics, t As String, f As Font, c As Color, r As RectangleF, waagrecht As StringAlignment)
        Using b As New SolidBrush(c), sf As New StringFormat(StringFormatFlags.NoWrap) With {.Alignment = waagrecht, .LineAlignment = StringAlignment.Center, .Trimming = StringTrimming.EllipsisCharacter}
            g.DrawString(t, f, b, r, sf)
        End Using
    End Sub

    ''' <summary>Eigenes Bild des Geräts oder gezeichnetes Symbol.</summary>
    Private Sub GeraeteBild(g As Graphics, s As AkkuStand, x As Single, y As Single, groesse As Single, c As Color)
        Dim bild = Bilder.Holen(s.Bild)
        If bild Is Nothing Then
            Symbol(g, s.Art, x, y, groesse, c)
            Return
        End If
        Dim f = Math.Min(groesse / bild.Width, groesse / bild.Height), b = bild.Width * f, h = bild.Height * f
        g.DrawImage(bild, New RectangleF(x + (groesse - b) / 2, y + (groesse - h) / 2, b, h))
    End Sub

    ''' <summary>Geräte-Symbol in einem Quadrat der Größe s.</summary>
    Friend Sub Symbol(g As Graphics, art As GeraeteArt, x As Single, y As Single, s As Single, c As Color)
        Dim zustand = g.Save()
        g.TranslateTransform(x, y)
        g.ScaleTransform(s / 24.0F, s / 24.0F)
        Using stift As New Pen(c, 2.1F) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round, .LineJoin = LineJoin.Round}, fuell As New SolidBrush(c)
            Select Case art
                Case GeraeteArt.Headset
                    g.DrawArc(stift, 4, 3.5F, 16, 17, 180, 180)
                    Using l = Rund(New RectangleF(2.6F, 11.5F, 5, 8.5F), 2), r = Rund(New RectangleF(16.4F, 11.5F, 5, 8.5F), 2)
                        g.FillPath(fuell, l)
                        g.FillPath(fuell, r)
                    End Using
                Case GeraeteArt.Maus
                    Using p = Rund(New RectangleF(6, 2.5F, 12, 19), 6)
                        g.DrawPath(stift, p)
                    End Using
                    g.DrawLine(stift, 12, 6.5F, 12, 9.5F)
                Case GeraeteArt.Tastatur
                    Using p = Rund(New RectangleF(2, 6, 20, 12), 2.5F)
                        g.DrawPath(stift, p)
                    End Using
                    g.DrawLine(stift, 8, 14.4F, 16, 14.4F)
                    For Each px In {6.5F, 10.2F, 13.9F, 17.5F}
                        g.FillEllipse(fuell, px - 1, 9, 2, 2)
                    Next
                Case GeraeteArt.Controller
                    Using p As New GraphicsPath()
                        p.AddBezier(7, 6.5F, 3.5F, 6.5F, 1, 18.5F, 4, 18.5F)
                        p.AddBezier(4, 18.5F, 6, 18.5F, 7, 15, 9, 15)
                        p.AddLine(9, 15, 15, 15)
                        p.AddBezier(15, 15, 17, 15, 18, 18.5F, 20, 18.5F)
                        p.AddBezier(20, 18.5F, 23, 18.5F, 20.5F, 6.5F, 17, 6.5F)
                        p.CloseFigure()
                        g.DrawPath(stift, p)
                    End Using
                    g.FillEllipse(fuell, 6.8F, 9.3F, 2.8F, 2.8F)
                    g.FillEllipse(fuell, 14.4F, 9.3F, 2.8F, 2.8F)
                Case Else
                    Using p = Rund(New RectangleF(2, 7, 17, 10), 2.5F)
                        g.DrawPath(stift, p)
                    End Using
                    g.FillRectangle(fuell, 20.3F, 10, 1.8F, 4)
            End Select
        End Using
        g.Restore(zustand)
    End Sub

    Private Sub Blitz(g As Graphics, x As Single, y As Single, s As Single, c As Color)
        Dim p = {New PointF(0.62F, 0), New PointF(0.12F, 0.56F), New PointF(0.46F, 0.56F), New PointF(0.36F, 1), New PointF(0.88F, 0.4F), New PointF(0.54F, 0.4F)}
        For i = 0 To p.Length - 1
            p(i) = New PointF(x + p(i).X * s, y + p(i).Y * s)
        Next
        Using b As New SolidBrush(c)
            g.FillPolygon(b, p)
        End Using
    End Sub

    Private Sub Balken(g As Graphics, x As Single, y As Single, b As Single, h As Single, prozent As Integer, c As Color, st As Stil)
        If st.Segmente Then
            Dim teil = (b - 9 * 2) / 10
            For i = 0 To 9
                Using p = Rund(New RectangleF(x + i * (teil + 2), y, teil, h), 1.5F), f As New SolidBrush(If(prozent > i * 10, c, st.Welt.Spur))
                    g.FillPath(f, p)
                End Using
            Next
            Return
        End If
        Using p = Rund(New RectangleF(x, y, b, h), h / 2), f As New SolidBrush(st.Welt.Spur)
            g.FillPath(f, p)
        End Using
        If prozent <= 0 Then Return
        Using p = Rund(New RectangleF(x, y, Math.Max(h, b * prozent / 100.0F), h), h / 2), f As New SolidBrush(c)
            g.FillPath(f, p)
        End Using
    End Sub

    Private Sub Ring(g As Graphics, x As Single, y As Single, d As Single, dicke As Single, anteil As Single, c As Color, spur As Color)
        Using leer As New Pen(spur, dicke), voll As New Pen(c, dicke) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round}
            Dim r As New RectangleF(x + dicke / 2, y + dicke / 2, d - dicke, d - dicke)
            g.DrawEllipse(leer, r)
            If anteil > 0.005F Then g.DrawArc(voll, r, -90, Math.Min(359.9F, 360 * anteil))
        End Using
    End Sub

    ' ---------- Anzeigemodi ----------
    ''' <summary>Bild für einen Modus. breite = Bildschirmbreite in Pixeln (für Statusbar und Linie).</summary>
    Friend Function Malen(m As Modus, liste As List(Of AkkuStand), st As Stil, f As Single, breite As Integer) As Bitmap
        Select Case m
            Case Modus.Karte : Return Karte(liste, st, f)
            Case Modus.Mini : Return Mini(liste, st, f)
            Case Modus.Ringe : Return Ringe(liste, st, f)
            Case Modus.Leiste : Return Leiste(liste, st, f, breite)
            Case Modus.Linie : Return RandLinie(liste, st, f, breite)
            Case Else : Return Mini(liste, st, f)
        End Select
    End Function

    Private Function Karte(liste As List(Of AkkuStand), st As Stil, f As Single) As Bitmap
        Dim w = st.Welt, B = If(st.Namen, 236.0F, 160.0F)
        Dim hoehen = liste.Select(Function(s) If(Not st.Namen, 34.0F, If(st.Restzeit AndAlso s.Rest <> "", 60.0F, 46.0F))).ToList()
        Dim h = If(liste.Count = 0, 48, hoehen.Sum() + 10), g As Graphics = Nothing
        Dim bild = Leinwand(B, h, f, g)
        Using zu = g, klein = Schrift(st, 12.5F), gross = Schrift(st, 15, True), winzig = Schrift(st, 11)
            Kasten(g, New RectangleF(0, 0, B, h), st.Ecken, st)
            If liste.Count = 0 Then
                Symbol(g, GeraeteArt.Headset, 14, h / 2 - 11, 22, w.Grau)
                Schreibe(g, T("Kein Gerät an"), klein, w.Grau, New RectangleF(46, 0, B - 50, h), StringAlignment.Near)
            End If
            Dim y As Single = 5
            For i = 0 To liste.Count - 1
                Dim s = liste(i), c = Farbe(s, w)
                If st.Namen Then
                    GeraeteBild(g, s, 13, y + 11, 24, c)
                    Schreibe(g, s.Name, klein, w.Hell, New RectangleF(45, y + 4, 118, 24), StringAlignment.Near)
                    If s.Laedt Then Blitz(g, 164, y + 9.5F, 13, c)
                    Schreibe(g, s.Anzeige, If(s.Stufe = "", gross, klein), c, New RectangleF(150, y + 4, B - 150 - 10, 24), StringAlignment.Far)
                    Balken(g, 47, y + 31, B - 47 - 14, 5, s.Prozent, c, st)
                    If hoehen(i) > 50 Then Schreibe(g, s.Rest, winzig, w.Grau, New RectangleF(45, y + 38, 170, 18), StringAlignment.Near)
                Else
                    GeraeteBild(g, s, 13, y + 7, 20, c)
                    Balken(g, 42, y + 14.5F, 48, 5, s.Prozent, c, st)
                    If s.Laedt Then Blitz(g, 94, y + 11, 12, c)
                    Schreibe(g, s.Anzeige, If(s.Stufe = "", gross, klein), c, New RectangleF(92, y + 5, B - 92 - 8, 24), StringAlignment.Far)
                End If
                y += hoehen(i)
            Next
        End Using
        Return bild
    End Function

    Private Sub MiniFeld(g As Graphics, s As AkkuStand, st As Stil, x As Single, y As Single, sch As Font, schmal As Font)
        Dim c = Farbe(s, st.Welt)
        If s.Laedt Then Blitz(g, x + 6, y + 5.5F, 13, c) Else GeraeteBild(g, s, x + 4, y + 4, 16, c)
        Schreibe(g, s.Anzeige, If(s.Stufe = "", sch, schmal), If(s.Prozent <= s.Grenze AndAlso Not s.Laedt, c, st.Welt.Hell), New RectangleF(x + 20, y, 48, 24), StringAlignment.Near)
    End Sub

    Private Function Mini(liste As List(Of AkkuStand), st As Stil, f As Single) As Bitmap
        Const FELD As Single = 64
        Dim b = If(st.Senkrecht, FELD + 8, liste.Count * FELD + 8), h = If(st.Senkrecht, liste.Count * 24.0F + 2, 24.0F), g As Graphics = Nothing
        Dim bild = Leinwand(b, h, f, g)
        Using zu = g, sch = Schrift(st, 12.5F, True), schmal = Schrift(st, 11, True)
            Kasten(g, New RectangleF(0, 0, b, h), Math.Min(12, st.Ecken), st)
            For i = 0 To liste.Count - 1
                MiniFeld(g, liste(i), st, If(st.Senkrecht, 4, 4 + i * FELD), If(st.Senkrecht, 1 + i * 24, 0), sch, schmal)
            Next
        End Using
        Return bild
    End Function

    Private Function Ringe(liste As List(Of AkkuStand), st As Stil, f As Single) As Bitmap
        Const FELD As Single = 84
        Dim b = Math.Max(1, liste.Count) * FELD + 12, h = If(st.Namen, 104.0F, 88.0F), g As Graphics = Nothing
        Dim bild = Leinwand(b, h, f, g)
        Using zu = g, sch = Schrift(st, 12.5F, True), klein = Schrift(st, 10.5F)
            Kasten(g, New RectangleF(0, 0, b, h), st.Ecken, st)
            For i = 0 To liste.Count - 1
                Dim s = liste(i), x = 6 + i * FELD, c = Farbe(s, st.Welt)
                Ring(g, x + 18, 10, 48, 5, s.Prozent / 100.0F, c, st.Welt.Spur)
                GeraeteBild(g, s, x + 31, 23, 22, st.Welt.Hell)
                If s.Laedt Then Blitz(g, x + 55, 6, 15, c)
                Schreibe(g, s.Anzeige, sch, c, New RectangleF(x, 60, FELD, 20), StringAlignment.Center)
                If st.Namen Then Schreibe(g, s.Name, klein, st.Welt.Grau, New RectangleF(x, 79, FELD, 17), StringAlignment.Center)
            Next
        End Using
        Return bild
    End Function

    Private Function Leiste(liste As List(Of AkkuStand), st As Stil, f As Single, breite As Integer) As Bitmap
        Dim b = breite / f, g As Graphics = Nothing, w = st.Welt
        Dim bild = Leinwand(b, 26, f, g)
        Using zu = g, sch = Schrift(st, 12.5F, True), klein = Schrift(st, 12.5F)
            Dim ohneRand As New Stil With {.Welt = w, .Bild = st.Bild, .BildX = st.BildX, .BildY = st.BildY, .Zoom = st.Zoom, .Dunkel = st.Dunkel}
            Kasten(g, New RectangleF(-2, -2, b + 4, 30), 0, ohneRand)
            Dim feld = Math.Min(If(st.Namen, 280.0F, 150.0F), b / Math.Max(1, liste.Count)), x = (b - feld * liste.Count) / 2
            For Each s In liste
                Dim c = Farbe(s, w), platz = feld - 20, name = If(st.Namen, Math.Max(0, platz - 140), 0)
                GeraeteBild(g, s, x + 10, 5, 16, c)
                If name > 20 Then Schreibe(g, s.Name, klein, w.Hell, New RectangleF(x + 29, 0, name, 26), StringAlignment.Near)
                Dim bx = x + 32 + name
                Balken(g, bx, 10.5F, Math.Max(10, feld - 32 - name - 66), 5, s.Prozent, c, st)
                If s.Laedt Then Blitz(g, x + feld - 63, 7, 12, c)
                Schreibe(g, s.Anzeige, sch, If(s.Prozent <= s.Grenze, c, w.Hell), New RectangleF(x + feld - 54, 0, 54, 26), StringAlignment.Near)
                x += feld
            Next
        End Using
        Return bild
    End Function

    ''' <summary>Hauchdünner Streifen am Bildschirmrand, ein Abschnitt je Gerät.</summary>
    Private Function RandLinie(liste As List(Of AkkuStand), st As Stil, f As Single, breite As Integer) As Bitmap
        Dim b = breite / f, g As Graphics = Nothing
        Dim bild = Leinwand(b, 4, f, g)
        Using zu = g, spur As New SolidBrush(Color.FromArgb(150, st.Welt.Spur))
            Dim teil = (b - 4 * (liste.Count - 1)) / Math.Max(1, liste.Count)
            For i = 0 To liste.Count - 1
                Dim x = i * (teil + 4)
                g.FillRectangle(spur, x, 0, teil, 4)
                Using c As New SolidBrush(Farbe(liste(i), st.Welt))
                    g.FillRectangle(c, x, 0, teil * liste(i).Prozent / 100.0F, 4)
                End Using
            Next
        End Using
        Return bild
    End Function

    ' ---------- Island ----------
    Friend Const INSEL_B As Single = 340, INSEL_H As Single = 84

    ''' <summary>
    ''' Ein Einzelbild der Island. auf = 0: kleine Pille (oder unsichtbar), auf = 1: große Meldung.
    ''' Darf beim Aufspringen kurz über 1 gehen.
    ''' </summary>
    Friend Function Insel(ruhe As List(Of AkkuStand), s As AkkuStand, art As MeldungsArt, auf As Single, st As Stil, f As Single) As Bitmap
        Dim g As Graphics = Nothing, bild = Leinwand(INSEL_B, INSEL_H, f, g), w = st.Welt
        Using zu = g
            Dim hatRuhe = ruhe IsNot Nothing AndAlso ruhe.Count > 0
            Dim kb = If(hatRuhe, Math.Min(4, ruhe.Count) * 64.0F + 16, 60.0F), kh = If(hatRuhe, 30.0F, 8.0F)
            Dim b = kb + (312 - kb) * auf, h = kh + (66 - kh) * auf, x = (INSEL_B - b) / 2
            If Not hatRuhe AndAlso auf < 0.04F Then Return bild
            Dim c = If(s Is Nothing, w.Rand, If(art = MeldungsArt.Schwach, w.Schwach, If(art = MeldungsArt.Laden, w.Laden, Farbe(s, w))))
            Kasten(g, New RectangleF(x, 4, b, h), h / 2, st, If(auf > 0.5F AndAlso art = MeldungsArt.Schwach, c, Color.Empty))

            Dim klar = Math.Max(0, Math.Min(1, 1 - auf * 2.5F))
            If hatRuhe AndAlso klar > 0 Then
                Durchscheinend(g, klar, f, Sub(k)
                                               Using sch = Schrift(st, 12.5F, True), schmal = Schrift(st, 11, True)
                                                   For i = 0 To Math.Min(4, ruhe.Count) - 1
                                                       MiniFeld(k, ruhe(i), st, (INSEL_B - kb) / 2 + 8 + i * 64, 7, sch, schmal)
                                                   Next
                                               End Using
                                           End Sub)
            End If
            klar = Math.Max(0, Math.Min(1, auf * 2 - 1))
            If s IsNot Nothing AndAlso klar > 0 Then
                Durchscheinend(g, klar, f, Sub(k)
                                               Dim l = (INSEL_B - 312) / 2
                                               Using titel = Schrift(st, 14.5F, True), klein = Schrift(st, 12.5F), zahl = Schrift(st, If(s.Stufe <> "", 9.5F, If(s.Prozent > 99, 12, 14)), True)
                                                   GeraeteBild(k, s, l + 20, 23, 28, c)
                                                   Schreibe(k, TitelVon(s, art), titel, w.Hell, New RectangleF(l + 60, 15, 184, 23), StringAlignment.Near)
                                                   Schreibe(k, TextVon(s, art), klein, w.Grau, New RectangleF(l + 60, 36, 184, 21), StringAlignment.Near)
                                                   Ring(k, l + 250, 13, 48, 5, s.Prozent / 100.0F * klar, c, w.Spur)
                                                   Schreibe(k, If(s.Stufe <> "", s.Anzeige, s.Prozent.ToString()), zahl, w.Hell, New RectangleF(l + 246, 13.5F, 57, 48), StringAlignment.Center)
                                               End Using
                                           End Sub)
            End If
        End Using
        Return bild
    End Function

    Friend Function TitelVon(s As AkkuStand, art As MeldungsArt) As String
        Return If(art = MeldungsArt.Schwach, T("Akku fast leer"), If(art = MeldungsArt.Voll, T("Akku voll"), s.Name))
    End Function

    Friend Function TextVon(s As AkkuStand, art As MeldungsArt) As String
        Select Case art
            Case MeldungsArt.Schwach : Return s.Name & " " & T("ans Kabel")
            Case MeldungsArt.Voll : Return s.Name & " " & T("kann vom Kabel")
            Case MeldungsArt.Laden : Return T("Wird geladen")
            Case MeldungsArt.Verbunden : Return T("Verbunden")
            Case Else : Return If(s.Laedt, T("Wird geladen"), If(s.Rest <> "", s.Rest, T("Zwischenstand")))
        End Select
    End Function

    Private Sub Durchscheinend(g As Graphics, deckkraft As Single, f As Single, malen As Action(Of Graphics))
        If deckkraft >= 0.999F Then
            malen(g)
            Return
        End If
        Dim k As Graphics = Nothing
        Using ebene = Leinwand(INSEL_B, INSEL_H, f, k), attr As New ImageAttributes()
            Using zu = k
                malen(k)
            End Using
            attr.SetColorMatrix(New ColorMatrix() With {.Matrix33 = deckkraft})
            Dim zustand = g.Save()
            g.ResetTransform()
            g.DrawImage(ebene, New Rectangle(0, 0, ebene.Width, ebene.Height), 0, 0, ebene.Width, ebene.Height, GraphicsUnit.Pixel, attr)
            g.Restore(zustand)
        End Using
    End Sub

    ' ---------- Zubehör ----------
    ''' <summary>Gestrichelter Rahmen mit Griffen an den Ecken, solange das Overlay eingerichtet wird.</summary>
    Friend Function MitGriffen(bild As Bitmap) As Bitmap
        Using g = Graphics.FromImage(bild), stift As New Pen(Blau, 2) With {.DashStyle = DashStyle.Dash}, fuell As New SolidBrush(Blau), fast As New SolidBrush(Color.FromArgb(3, 0, 0, 0))
            g.FillRectangle(fast, 0, 0, bild.Width, bild.Height)   ' durchsichtige Stellen anklickbar machen
            g.DrawRectangle(stift, 1, 1, bild.Width - 3, bild.Height - 3)
            Dim d = Math.Min(12, bild.Height \ 2)
            For Each p In {New Point(0, 0), New Point(bild.Width - d, 0), New Point(0, bild.Height - d), New Point(bild.Width - d, bild.Height - d)}
                g.FillRectangle(fuell, p.X, p.Y, d, d)
            Next
        End Using
        Return bild
    End Function

    ''' <summary>Symbol für die Taskleiste: Zahl in der Akkufarbe.</summary>
    Friend Function TrayBild(s As AkkuStand) As Bitmap
        Dim g As Graphics = Nothing, st As New Stil()
        Dim bild = Leinwand(32, 32, 1, g)
        Using zu = g
            If s Is Nothing Then
                Symbol(g, GeraeteArt.Headset, 2, 2, 28, Grau)
            Else
                Dim t = s.Prozent.ToString()
                Using p = Rund(New RectangleF(0, 0, 32, 32), 7), hg As New SolidBrush(Farbe(s, st.Welt)), sch = Schrift(st, If(t.Length > 2, 15.0F, 21.0F), True)
                    g.FillPath(hg, p)
                    Schreibe(g, t, sch, Hintergrund, New RectangleF(-6, 0, 44, 32), StringAlignment.Center)
                End Using
            End If
        End Using
        Return bild
    End Function
End Module
