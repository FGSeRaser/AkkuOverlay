Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Web.Script.Serialization
Imports System.Windows.Forms
Imports Microsoft.Win32

Friend Enum Modus
    Karte
    Mini
    Ringe
    Leiste
    Insel
    Linie
    Aus
End Enum

''' <summary>Eigene Einstellungen für ein einzelnes Gerät.</summary>
Public Class GeraeteWahl
    Public Property Id As String = ""
    Public Property EigenerName As String = ""
    Public Property Zeigen As Boolean = True
    ''' <summary>0 = allgemeine Warngrenze benutzen</summary>
    Public Property Grenze As Integer
    ''' <summary>Eigenes Symbolbild, leer = gezeichnetes Symbol</summary>
    Public Property Bild As String = ""
End Class

''' <summary>Ort und Größe eines Anzeigemodus.</summary>
Public Class Platz
    ''' <summary>0-3 = Ecken (oben rechts, oben links, unten rechts, unten links), 4 = oben Mitte, 5 = unten Mitte, 6 = selbst gezogen</summary>
    Public Property Ort As Integer
    Public Property Groesse As Integer = 100
    ' Selbst gezogen: Abstand zur näheren Kante (0 = links/oben, 1 = Mitte, 2 = rechts/unten)
    Public Property KanteX As Integer
    Public Property KanteY As Integer
    Public Property AbstandX As Integer
    Public Property AbstandY As Integer

    Friend Function Punkt(r As Rectangle, g As Size, rand As Integer) As Point
        Dim kx = KanteX, ky = KanteY, dx = AbstandX, dy = AbstandY
        If Ort < 6 Then
            kx = {2, 0, 2, 0, 1, 1}(Ort) : ky = {0, 0, 2, 2, 0, 2}(Ort)
            dx = {-rand, rand, 0}(If(kx = 2, 0, If(kx = 0, 1, 2))) : dy = If(ky = 0, rand, -rand)
        End If
        Dim x = {r.Left, r.Left + (r.Width - g.Width) \ 2, r.Right - g.Width}(kx) + dx
        Dim y = {r.Top, r.Top + (r.Height - g.Height) \ 2, r.Bottom - g.Height}(ky) + dy
        Return New Point(Math.Max(r.Left, Math.Min(x, r.Right - g.Width)), Math.Max(r.Top, Math.Min(y, r.Bottom - g.Height)))
    End Function

    Friend Sub Merken(r As Rectangle, fenster As Rectangle)
        Ort = 6
        KanteX = Drittel(fenster.Left + fenster.Width / 2 - r.Left, r.Width)
        KanteY = Drittel(fenster.Top + fenster.Height / 2 - r.Top, r.Height)
        AbstandX = fenster.Left - {r.Left, r.Left + (r.Width - fenster.Width) \ 2, r.Right - fenster.Width}(KanteX)
        AbstandY = fenster.Top - {r.Top, r.Top + (r.Height - fenster.Height) \ 2, r.Bottom - fenster.Height}(KanteY)
        If KanteX = 1 AndAlso Math.Abs(AbstandX) < 14 Then AbstandX = 0   ' in der Mitte einrasten
    End Sub

    Private Shared Function Drittel(wert As Double, gesamt As Integer) As Integer
        Return If(wert < gesamt / 3, 0, If(wert > gesamt * 2 / 3, 2, 1))
    End Function
End Class

Public Class Einstellungen
    ' Anzeige
    Public Property Sichtbar As Boolean = True
    Public Property ModusDesktop As Integer = 0
    Public Property ModusSpiel As Integer = 1
    Public Property Plaetze As New List(Of Platz)
    Public Property Bildschirm As Integer
    Public Property Deckkraft As Integer = 92
    Public Property DeckkraftSpiel As Integer = 70
    ''' <summary>0 = kleine Pille bleibt sichtbar, 1 = erscheint nur bei Meldungen</summary>
    Public Property InselRuhe As Integer
    Public Property MiniSenkrecht As Boolean
    Public Property NurUnter As Integer = 100
    Public Property RestzeitZeigen As Boolean = True
    ' Aussehen
    Public Property Design As Integer
    Public Property EigeneFarben As Integer() = {}
    Public Property HintergrundBild As String = ""
    Public Property BildX As Integer = 50
    Public Property BildY As Integer = 50
    Public Property BildZoom As Integer = 100
    Public Property BildDunkel As Integer = 55
    Public Property Ecken As Integer = 13
    Public Property Schrift As String = "Segoe UI"
    Public Property BalkenStil As Integer
    Public Property Rahmen As Boolean = True
    Public Property NamenZeigen As Boolean = True
    ' Meldungen
    Public Property WarnGrenze As Integer = 15
    Public Property NochmalWarnen As Boolean = True
    ''' <summary>0 = aus, sonst alle so viel Prozent</summary>
    Public Property StufenMelden As Integer = 10
    Public Property VollMelden As Boolean = True
    Public Property LadenMelden As Boolean = True
    Public Property VerbundenMelden As Boolean
    Public Property ImSpielNurWarnen As Boolean = True
    Public Property HinweisSekunden As Integer = 6
    Public Property Animationen As Boolean = True
    Public Property Ton As Boolean = True
    Public Property Lautstaerke As Integer = 40
    Public Property TonDatei As String = ""
    ' System
    Public Property Sprachwahl As Integer
    Public Property AutoUpdate As Boolean = True
    Public Property Abstand As Integer = 45
    Public Property CorsairMinuten As Integer = 5
    Public Property Kuerzel As Boolean = True
    Public Property Geraete As New List(Of GeraeteWahl)

    Friend Shared ReadOnly Ordner As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FGSeRaser", "AkkuOverlay")
    Private Shared ReadOnly Datei As String = Path.Combine(Ordner, "einstellungen.json")
    Private Const RUN As String = "Software\Microsoft\Windows\CurrentVersion\Run"

    Friend Shared Function Neu() As Boolean
        Return Not File.Exists(Datei)
    End Function

    Friend Shared Function Laden() As Einstellungen
        Dim e As Einstellungen = Nothing
        Try
            If File.Exists(Datei) Then e = New JavaScriptSerializer().Deserialize(Of Einstellungen)(File.ReadAllText(Datei))
        Catch   ' kaputte Datei: mit Standardwerten weitermachen
        End Try
        If e Is Nothing Then e = New Einstellungen()
        e.Pruefen()
        Return e
    End Function

    Friend Sub Pruefen()
        If Plaetze Is Nothing Then Plaetze = New List(Of Platz)
        For i = Plaetze.Count To 5
            Plaetze.Add(New Platz With {.Ort = {0, 0, 0, 4, 4, 5}(i)})
        Next
        For Each p In Plaetze
            p.Ort = Klemmen(p.Ort, 0, 6) : p.Groesse = Klemmen(p.Groesse, 50, 300)
            p.KanteX = Klemmen(p.KanteX, 0, 2) : p.KanteY = Klemmen(p.KanteY, 0, 2)
        Next
        ModusDesktop = Klemmen(ModusDesktop, 0, 6) : ModusSpiel = Klemmen(ModusSpiel, 0, 6)
        Deckkraft = Klemmen(Deckkraft, 20, 100) : DeckkraftSpiel = Klemmen(DeckkraftSpiel, 20, 100)
        InselRuhe = Klemmen(InselRuhe, 0, 1) : NurUnter = Klemmen(NurUnter, 10, 100)
        Design = Klemmen(Design, 0, Farbwelt.Alle.Length)
        If EigeneFarben Is Nothing Then EigeneFarben = {}
        BildX = Klemmen(BildX, 0, 100) : BildY = Klemmen(BildY, 0, 100) : BildZoom = Klemmen(BildZoom, 100, 400) : BildDunkel = Klemmen(BildDunkel, 0, 90)
        Ecken = Klemmen(Ecken, 0, 24) : BalkenStil = Klemmen(BalkenStil, 0, 1)
        WarnGrenze = Klemmen(WarnGrenze, 5, 50) : HinweisSekunden = Klemmen(HinweisSekunden, 3, 30) : Lautstaerke = Klemmen(Lautstaerke, 5, 100)
        If Not {0, 5, 10, 20, 25}.Contains(StufenMelden) Then StufenMelden = 10
        Sprachwahl = Klemmen(Sprachwahl, 0, 2) : Abstand = Klemmen(Abstand, 15, 600) : CorsairMinuten = Klemmen(CorsairMinuten, 1, 30)
        If Geraete Is Nothing Then Geraete = New List(Of GeraeteWahl)
    End Sub

    Private Shared Function Klemmen(w As Integer, min As Integer, max As Integer) As Integer
        Return Math.Max(min, Math.Min(max, w))
    End Function

    Friend Function Welt() As Farbwelt
        If Design < Farbwelt.Alle.Length Then Return Farbwelt.Alle(Design)
        Return New Farbwelt("Eigenes", If(EigeneFarben.Length = 9, EigeneFarben, Farbwelt.Alle(0).Werte()))
    End Function

    Friend Function Wahl(s As AkkuStand) As GeraeteWahl
        ' Nach Art und Name suchen: Kennungen können sich nach einem Neustart ändern
        Dim g = Geraete.FirstOrDefault(Function(x) x.Id = s.Art.ToString() & "|" & s.Name)
        If g Is Nothing Then
            g = New GeraeteWahl With {.Id = s.Art.ToString() & "|" & s.Name}
            Geraete.Add(g)
        End If
        Return g
    End Function

    ''' <summary>Gerät mit eigenem Namen, eigener Grenze und eigenem Bild.</summary>
    Friend Function Angepasst(s As AkkuStand) As AkkuStand
        Dim w = Wahl(s), k = s.Kopie()
        If Not String.IsNullOrWhiteSpace(w.EigenerName) Then k.Name = w.EigenerName
        k.Grenze = If(w.Grenze > 0, w.Grenze, WarnGrenze)
        k.Bild = w.Bild
        Return k
    End Function

    ''' <summary>Bild in den eigenen Ordner kopieren, damit es bleibt, auch wenn das Original verschwindet.</summary>
    Friend Shared Function BildUebernehmen(quelle As String) As String
        Using test = Image.FromFile(quelle)   ' wirft, wenn es kein Bild ist
        End Using
        Dim ziel = Path.Combine(Ordner, "bilder", Guid.NewGuid().ToString("N") & Path.GetExtension(quelle))
        Directory.CreateDirectory(Path.GetDirectoryName(ziel))
        File.Copy(quelle, ziel)
        Return ziel
    End Function

    Friend Sub Speichern()
        If Abfrage.Demo Then Return
        Try
            Directory.CreateDirectory(Ordner)
            File.WriteAllText(Datei, New JavaScriptSerializer().Serialize(Me))
        Catch ex As Exception
            MessageBox.Show(T("Einstellungen konnten nicht gespeichert werden: ") & ex.Message, "Akku-Overlay")
        End Try
    End Sub

    Friend Shared Property Autostart As Boolean
        Get
            Using k = Registry.CurrentUser.OpenSubKey(RUN)
                Return k IsNot Nothing AndAlso k.GetValue("AkkuOverlay") IsNot Nothing
            End Using
        End Get
        Set(an As Boolean)
            Using k = Registry.CurrentUser.CreateSubKey(RUN)
                If an Then
                    k.SetValue("AkkuOverlay", """" & Application.ExecutablePath & """")
                Else
                    k.DeleteValue("AkkuOverlay", False)
                End If
            End Using
        End Set
    End Property
End Class
