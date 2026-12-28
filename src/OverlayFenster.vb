Imports System
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Schwebendes Fenster ohne Rahmen. Klicks gehen durch, der Fokus bleibt im Spiel.</summary>
Friend Class OverlayFenster
    Inherits Form

    Friend Event Tastenkuerzel()
    ''' <summary>Beim Einrichten: neue Lage des Fensters (Ziehen).</summary>
    Friend Event Gezogen(lage As Rectangle)
    ''' <summary>Beim Einrichten: Größe mal Faktor. fertig = Maus losgelassen.</summary>
    Friend Event Skaliert(faktor As Double, fertig As Boolean)

    Private einrichtenAn As Boolean
    Private startMaus As Point, startLage As Rectangle, ecke As Boolean, zieht As Boolean
    Private jetzt As Rectangle

    Friend Sub New()
        FormBorderStyle = FormBorderStyle.None
        ShowInTaskbar = False
        StartPosition = FormStartPosition.Manual
        Text = "Akku-Overlay"
    End Sub

    Protected Overrides ReadOnly Property ShowWithoutActivation As Boolean
        Get
            Return True
        End Get
    End Property

    Protected Overrides ReadOnly Property CreateParams As CreateParams
        Get
            Dim p = MyBase.CreateParams
            p.ExStyle = p.ExStyle Or WS_EX_LAYERED Or WS_EX_TRANSPARENT Or WS_EX_TOOLWINDOW Or WS_EX_NOACTIVATE Or WS_EX_TOPMOST
            Return p
        End Get
    End Property

    Friend Property Einrichten As Boolean
        Get
            Return einrichtenAn
        End Get
        Set(an As Boolean)
            einrichtenAn = an
            zieht = False
            Dim stil = GetWindowLong(Handle, GWL_EXSTYLE)
            SetWindowLong(Handle, GWL_EXSTYLE, If(an, stil And Not WS_EX_TRANSPARENT, stil Or WS_EX_TRANSPARENT))
        End Set
    End Property

    Protected Overrides Sub WndProc(ByRef m As Message)
        MyBase.WndProc(m)
        If m.Msg = &H312 Then RaiseEvent Tastenkuerzel()
    End Sub

    Private Function AnEcke(p As Point) As Boolean
        Dim d = Math.Min(18, Math.Max(6, jetzt.Height \ 2))
        Return (p.X < d OrElse p.X >= jetzt.Width - d) AndAlso (p.Y < d OrElse p.Y >= jetzt.Height - d)
    End Function

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        If einrichtenAn AndAlso e.Button = MouseButtons.Left Then
            zieht = True
            ecke = AnEcke(e.Location)
            startMaus = Cursor.Position
            startLage = jetzt
            Capture = True
        End If
        MyBase.OnMouseDown(e)
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If einrichtenAn Then
            If zieht Then
                Dim p = Cursor.Position
                If ecke Then
                    RaiseEvent Skaliert(Skala(p), False)
                Else
                    RaiseEvent Gezogen(New Rectangle(startLage.X + p.X - startMaus.X, startLage.Y + p.Y - startMaus.Y, startLage.Width, startLage.Height))
                End If
            Else
                Cursor = If(AnEcke(e.Location), Cursors.SizeNWSE, Cursors.SizeAll)
            End If
        End If
        MyBase.OnMouseMove(e)
    End Sub

    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        If zieht AndAlso ecke Then RaiseEvent Skaliert(Skala(Cursor.Position), True)
        zieht = False
        Capture = False
        MyBase.OnMouseUp(e)
    End Sub

    Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
        If einrichtenAn AndAlso Not zieht Then RaiseEvent Skaliert(If(e.Delta > 0, 1.08, 1 / 1.08), True)
        MyBase.OnMouseWheel(e)
    End Sub

    ''' <summary>Abstand der Maus zur Fenstermitte im Vergleich zum Anfang.</summary>
    Private Function Skala(p As Point) As Double
        Dim mx = startLage.X + startLage.Width / 2, my = startLage.Y + startLage.Height / 2
        ' Sehr breite Anzeigen (Statusbar) werden nur über die Höhe gezogen
        If startLage.Width > startLage.Height * 20 Then Return Math.Max(0.2, 1 + (p.Y - startMaus.Y) * Math.Sign(startMaus.Y - my) / Math.Max(12.0, startLage.Height))
        Dim vorher = Math.Sqrt((startMaus.X - mx) ^ 2 + (startMaus.Y - my) ^ 2), nachher = Math.Sqrt((p.X - mx) ^ 2 + (p.Y - my) ^ 2)
        Return Math.Max(0.2, nachher / Math.Max(1, vorher))
    End Function

    ''' <summary>Zeigt das Bild an dieser Stelle. Das Bild wird danach freigegeben.</summary>
    Friend Sub Zeigen(bild As Bitmap, ort As Point, deckkraft As Integer)
        Using bild
            Dim schirm = GetDC(IntPtr.Zero), speicher = CreateCompatibleDC(schirm)
            Dim hbmp = bild.GetHbitmap(Color.FromArgb(0)), alt = SelectObject(speicher, hbmp)
            Try
                Dim ziel As New PUNKT(ort.X, ort.Y), groesse As New PUNKT(bild.Width, bild.Height), quelle As New PUNKT(0, 0)
                Dim mix As New BLENDFUNCTION With {.SourceConstantAlpha = CByte(deckkraft * 255 \ 100), .AlphaFormat = 1}
                UpdateLayeredWindow(Handle, schirm, ziel, groesse, speicher, quelle, 0, mix, 2)
                jetzt = New Rectangle(ort, bild.Size)
            Finally
                SelectObject(speicher, alt)
                DeleteObject(hbmp)
                DeleteDC(speicher)
                ReleaseDC(IntPtr.Zero, schirm)
            End Try
        End Using
        If Not Visible Then
            Show()
            NachVorn()
        End If
    End Sub

    Friend Sub NachVorn()
        SetWindowPos(Handle, New IntPtr(-1), 0, 0, 0, 0, &H1UI Or &H2UI Or &H10UI)   ' Größe/Ort lassen, nicht aktivieren
    End Sub
End Class

''' <summary>Die Island: ruht als kleine Pille oder unsichtbar und klappt für Meldungen auf.</summary>
Friend Class InselSteuerung
    Friend ReadOnly Fenster As New OverlayFenster()
    Private ReadOnly uhr As New Timer() With {.Interval = 15}
    Private ReadOnly schlange As New System.Collections.Generic.Queue(Of System.Collections.Generic.KeyValuePair(Of AkkuStand, MeldungsArt))
    Private ReadOnly lauf As New System.Diagnostics.Stopwatch()

    Friend Ruhe As System.Collections.Generic.List(Of AkkuStand)   ' Nothing = in Ruhe unsichtbar
    Friend Stil As New Stil()
    Friend Faktor As Single = 1
    Friend Ort As Func(Of Size, Point)
    Friend Deckkraft As Integer = 95
    Friend Animiert As Boolean = True
    Friend Sekunden As Integer = 6

    Private meldung As AkkuStand, art As MeldungsArt
    Private phase As Integer   ' 0 = Ruhe, 1 = geht auf, 2 = offen, 3 = geht zu
    Private letztes As String = ""

    Friend Sub New()
        AddHandler uhr.Tick, Sub() Schritt()
    End Sub

    Friend Sub Melden(s As AkkuStand, a As MeldungsArt)
        If a = MeldungsArt.Schwach Then
            ' Wichtig geht vor: wartende Kleinigkeiten verwerfen
            For i = 1 To schlange.Count
                Dim x = schlange.Dequeue()
                If x.Value = MeldungsArt.Schwach Then schlange.Enqueue(x)
            Next
        ElseIf schlange.Count > 3 Then
            Return
        End If
        schlange.Enqueue(New System.Collections.Generic.KeyValuePair(Of AkkuStand, MeldungsArt)(s, a))
        If phase = 0 Then Naechste()
    End Sub

    Private Sub Naechste()
        If schlange.Count = 0 Then
            phase = 0
            meldung = Nothing
            uhr.Stop()
            RuheZeigen()
            Return
        End If
        Dim x = schlange.Dequeue()
        meldung = x.Key : art = x.Value
        phase = 1
        lauf.Restart()
        uhr.Interval = 15
        uhr.Start()
        Schritt()
        Fenster.NachVorn()
    End Sub

    Private Sub Schritt()
        Dim ms = lauf.ElapsedMilliseconds
        Select Case phase
            Case 1
                Dim t = If(Animiert, Math.Min(1, ms / 520.0), 1)
                Bild(CSng(Federn(t)))
                If t >= 1 Then
                    phase = 2
                    lauf.Restart()
                    uhr.Interval = 100
                End If
            Case 2
                If ms >= Sekunden * 1000 Then
                    phase = 3
                    lauf.Restart()
                    uhr.Interval = 15
                End If
            Case 3
                Dim t = If(Animiert, Math.Min(1, ms / 320.0), 1)
                Bild(CSng(1 - t * t * (3 - 2 * t)))
                If t >= 1 Then Naechste()
        End Select
    End Sub

    ''' <summary>Schnell los, kurz übers Ziel, sanft zurück.</summary>
    Friend Shared Function Federn(t As Double) As Double
        If t >= 1 Then Return 1
        Return 1 - Math.Exp(-6.5 * t) * Math.Cos(8.5 * t) * (1 - t)
    End Function

    Private Sub Bild(auf As Single)
        Dim b = Zeichner.Insel(Ruhe, meldung, art, auf, Stil, Faktor)
        letztes = ""
        Fenster.Zeigen(b, Ort(b.Size), Deckkraft)
    End Sub

    Friend Sub RuheZeigen()
        If phase <> 0 OrElse Fenster.Einrichten Then Return
        If Ruhe Is Nothing OrElse Ruhe.Count = 0 Then
            If Fenster.Visible Then Fenster.Hide()
            letztes = ""
            Return
        End If
        Dim groesse As New Size(CInt(Math.Ceiling(Zeichner.INSEL_B * Faktor)), CInt(Math.Ceiling(Zeichner.INSEL_H * Faktor))), wo = Ort(groesse)
        Dim stempel = Stil.Stempel() & Faktor & Deckkraft & wo.ToString()
        For Each s In Ruhe
            stempel &= "|" & s.Id & s.Name & s.Prozent & s.Laedt & s.Grenze & s.Bild
        Next
        If stempel = letztes AndAlso Fenster.Visible Then Return
        Fenster.Zeigen(Zeichner.Insel(Ruhe, Nothing, MeldungsArt.Stufe, 0, Stil, Faktor), wo, Deckkraft)
        letztes = stempel
    End Sub
End Class
