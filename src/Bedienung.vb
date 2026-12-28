Imports System
Imports System.ComponentModel
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>An/Aus-Schalter.</summary>
Friend Class Schalter
    Inherits CheckBox
    Friend Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer, True)
        AutoSize = False
        Cursor = Cursors.Hand
    End Sub
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        g.Clear(BackColor)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim h = Height * 0.72F, b = h * 1.85F, r As New RectangleF(Width - b - 2, (Height - h) / 2, b, h)
        Using p = Zeichner.Rund(r, h / 2), f As New SolidBrush(If(Checked, Zeichner.Blau, Zeichner.Linie)), k As New SolidBrush(If(Checked, Zeichner.Hintergrund, Zeichner.Grau))
            g.FillPath(f, p)
            Dim d = h - 6
            g.FillEllipse(k, If(Checked, r.Right - d - 3, r.X + 3), r.Y + 3, d, d)
            If Focused AndAlso ShowFocusCues Then
                Using s As New Pen(Zeichner.Hell, 1.5F)
                    g.DrawPath(s, p)
                End Using
            End If
        End Using
    End Sub
End Class

''' <summary>Schieberegler mit Zahl. Maus, Mausrad und Pfeiltasten.</summary>
Friend Class Regler
    Inherits Control
    Friend Minimum As Integer = 0, Maximum As Integer = 100, Schritt As Integer = 1
    Friend Einheit As String = " %"
    ''' <summary>Text statt Zahl, wenn der Regler ganz rechts bzw. links steht.</summary>
    Friend TextMax As String = "", TextMin As String = ""
    Private wert As Integer
    Friend Event Geaendert()

    Friend Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.Selectable, True)
        TabStop = True
        Cursor = Cursors.Hand
    End Sub

    <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Friend Property Value As Integer
        Get
            Return wert
        End Get
        Set(neu As Integer)
            neu = Math.Max(Minimum, Math.Min(Maximum, neu))
            If neu = wert Then Return
            wert = neu
            Invalidate()
            RaiseEvent Geaendert()
        End Set
    End Property

    Private ReadOnly Property Textbreite As Integer
        Get
            Return CInt(Font.Height * 4.2)
        End Get
    End Property

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics, bahn = Width - Textbreite - Height
        g.Clear(BackColor)
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim x = Height / 2.0F + bahn * CSng((wert - Minimum) / Math.Max(1, Maximum - Minimum)), m = Height / 2.0F, d = Height * 0.52F
        Using leer As New Pen(Zeichner.Linie, 4) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round}, voll As New Pen(Zeichner.Blau, 4) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round}, k As New SolidBrush(If(Focused, Color.White, Zeichner.Blau))
            g.DrawLine(leer, Height / 2.0F, m, Height / 2.0F + bahn, m)
            If wert > Minimum Then g.DrawLine(voll, Height / 2.0F, m, x, m)
            g.FillEllipse(k, x - d / 2, m - d / 2, d, d)
        End Using
        Dim t = If(wert = Maximum AndAlso TextMax <> "", TextMax, If(wert = Minimum AndAlso TextMin <> "", TextMin, wert & Einheit))
        TextRenderer.DrawText(g, t, Font, New Rectangle(Width - Textbreite, 0, Textbreite, Height), ForeColor, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
    End Sub

    Private Sub AusMaus(x As Integer)
        Dim bahn = Width - Textbreite - Height
        Dim roh = Minimum + (x - Height / 2.0) / bahn * (Maximum - Minimum)
        Value = CInt(Math.Round(roh / Schritt)) * Schritt
    End Sub
    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        Focus()
        AusMaus(e.X)
        MyBase.OnMouseDown(e)
    End Sub
    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If e.Button = MouseButtons.Left Then AusMaus(e.X)
        MyBase.OnMouseMove(e)
    End Sub
    Protected Overrides Function IsInputKey(k As Keys) As Boolean
        Return k = Keys.Left OrElse k = Keys.Right OrElse MyBase.IsInputKey(k)
    End Function
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.KeyCode = Keys.Left Then Value -= Schritt
        If e.KeyCode = Keys.Right Then Value += Schritt
        MyBase.OnKeyDown(e)
    End Sub
    Protected Overrides Sub OnGotFocus(e As EventArgs)
        Invalidate()
        MyBase.OnGotFocus(e)
    End Sub
    Protected Overrides Sub OnLostFocus(e As EventArgs)
        Invalidate()
        MyBase.OnLostFocus(e)
    End Sub
End Class

''' <summary>Dunkle Auswahlliste.</summary>
Friend Class Auswahl
    Inherits ComboBox
    Friend Sub New()
        DropDownStyle = ComboBoxStyle.DropDownList
        FlatStyle = FlatStyle.Flat
        DrawMode = DrawMode.OwnerDrawFixed
        BackColor = Zeichner.Flaeche
        ForeColor = Zeichner.Hell
    End Sub
    Protected Overrides Sub OnDrawItem(e As DrawItemEventArgs)
        If e.Index < 0 Then Return
        Dim aktiv = (e.State And DrawItemState.Selected) <> 0 AndAlso (e.State And DrawItemState.ComboBoxEdit) = 0
        Using b As New SolidBrush(If(aktiv, Zeichner.Linie, Zeichner.Flaeche))
            e.Graphics.FillRectangle(b, e.Bounds)
        End Using
        TextRenderer.DrawText(e.Graphics, Items(e.Index).ToString(), Font, e.Bounds, Zeichner.Hell, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter)
    End Sub
End Class
