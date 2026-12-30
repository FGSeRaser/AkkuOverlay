Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Text

Friend Enum GeraeteArt
    Headset
    Maus
    Tastatur
    Controller
    Sonstiges
End Enum

''' <summary>Akkustand eines Geräts zu einem Zeitpunkt.</summary>
Friend Class AkkuStand
    Public Id As String = ""
    Public Name As String = ""
    ''' <summary>USB-Herstellernummer, um doppelte Funde zu erkennen.</summary>
    Public Marke As String = ""
    Public Art As GeraeteArt = GeraeteArt.Headset
    Public Prozent As Integer
    Public Laedt As Boolean
    ''' <summary>Gesetzt, wenn das Gerät nur grobe Stufen kennt (Xbox-Controller).</summary>
    Public Stufe As String = ""
    ''' <summary>Geschätzte Restzeit in Minuten, 0 = noch unbekannt.</summary>
    Public RestMinuten As Integer
    ''' <summary>Ab hier gilt der Akku als schwach.</summary>
    Public Grenze As Integer = 15

    ''' <summary>Pfad zu einem eigenen Symbolbild.</summary>
    Public Bild As String = ""

    Friend Function Kopie() As AkkuStand
        Return DirectCast(MemberwiseClone(), AkkuStand)
    End Function

    Friend ReadOnly Property Anzeige As String
        Get
            Return If(Stufe <> "", T(Stufe), Prozent & " %")
        End Get
    End Property

    Friend ReadOnly Property Rest As String
        Get
            If RestMinuten <= 0 Then Return ""
            Return T("noch ca.") & " " & If(RestMinuten < 90, Math.Max(5, (RestMinuten \ 5) * 5) & " " & T("Min."), CInt(RestMinuten / 60) & " " & T("Std."))
        End Get
    End Property
End Class

''' <summary>Fragt alle Quellen ab und wirft doppelte Geräte raus.</summary>
Friend Module Abfrage
    Friend Demo As Boolean
    ' So oft wird ein Corsair-Headset höchstens gefragt (der Funkstick knackst sonst), dazu der normale Abstand
    Friend CorsairSekunden As Integer = 300
    Friend NormalSekunden As Integer = 45

    Friend Function Alle(protokoll As StringBuilder) As List(Of AkkuStand)
        If Demo Then Return DemoGeraete()
        Dim liste As New List(Of AkkuStand)
        Dim hubLaeuft = False
        Try
            liste.AddRange(GHubQuelle.Lesen(protokoll))
            hubLaeuft = True
        Catch ex As Exception
            protokoll.AppendLine("G HUB: nicht erreichbar (" & Wurzel(ex) & ")")
        End Try
        Dim hubHeadset = liste.Exists(Function(x) x.Art = GeraeteArt.Headset)

        Dim usb As New List(Of HidQuelle.HidGeraet)
        Versuch("USB", protokoll, Function()
                                      usb = HidQuelle.Auflisten()
                                      Return Nothing
                                  End Function, liste)

        Dim helfer = File.Exists(HeadsetHelfer.Pfad)
        If Not helfer Then protokoll.AppendLine("Headset-Helfer fehlt (tools\headsetcontrol.exe), nur PRO X und Cloud II")
        Versuch("Headsets", protokoll, Function()
                                           Dim h = If(helfer, HeadsetHelfer.Lesen(protokoll, usb, CorsairSekunden, NormalSekunden), HidQuelle.Lesen(usb, protokoll))
                                           ' Meldet G HUB das Headset schon, das Logitech-Headset nicht doppelt zeigen
                                           Return h.Where(Function(x) Not (hubHeadset AndAlso x.Id.ToLowerInvariant().Contains("046d"))).ToList()
                                       End Function, liste)
        If Not hubLaeuft Then Versuch("Logitech", protokoll, Function() LogitechDirekt.Lesen(usb, protokoll), liste)
        Dim corsairHeadset = liste.Exists(Function(x) x.Marke = "1b1c")
        Versuch("iCUE", protokoll, Function() Corsair.Lesen(protokoll, corsairHeadset).Where(Function(x) Not (corsairHeadset AndAlso x.Art = GeraeteArt.Headset)).ToList(), liste)
        Versuch("Razer", protokoll, Function() Razer.Lesen(usb, protokoll), liste)
        Versuch("ASUS/SteelSeries", protokoll, Function() AsusUndSteelSeries.Lesen(usb, protokoll), liste)
        Versuch("Controller", protokoll, Function() Controller.Lesen(usb, protokoll), liste)
        Versuch("Bluetooth", protokoll, Function() Bluetooth.Lesen(protokoll), liste)

        For Each g In usb.GroupBy(Function(x) x.Vid.ToString("X4") & ":" & x.Pid.ToString("X4"))
            protokoll.AppendLine("USB " & g.Key & " " & g.First().Produkt & " [" & String.Join(" ", g.Select(Function(x) x.SeitenNr.ToString("X") & "/" & x.Usage.ToString("X") & ":" & x.EinLaenge & "," & x.AusLaenge & "," & x.MerkLaenge)) & "]")
        Next
        Return Aufraeumen(liste)
    End Function

    ''' <summary>Gleicher Name = gleiches Gerät (z. B. über G HUB und Bluetooth gefunden). Danach nach Art sortieren.</summary>
    Friend Function Aufraeumen(liste As List(Of AkkuStand)) As List(Of AkkuStand)
        Return liste.GroupBy(Function(x) If(x.Id.StartsWith("BT:") OrElse liste.Exists(Function(y) y.Id.StartsWith("BT:") AndAlso y.Name.Equals(x.Name, StringComparison.OrdinalIgnoreCase)), x.Name.ToLowerInvariant(), x.Id)).
            Select(Function(g) g.First()).OrderBy(Function(x) x.Art).ThenBy(Function(x) x.Name).ToList()
    End Function

    Private Sub Versuch(name As String, protokoll As StringBuilder, lesen As Func(Of List(Of AkkuStand)), ziel As List(Of AkkuStand))
        Try
            Dim neu = lesen()
            If neu IsNot Nothing Then ziel.AddRange(neu)
        Catch ex As Exception
            protokoll.AppendLine(name & ": Fehler (" & Wurzel(ex) & ")")
        End Try
    End Sub

    Friend Function Wurzel(ex As Exception) As String
        While ex.InnerException IsNot Nothing
            ex = ex.InnerException
        End While
        Return ex.Message
    End Function

    Private Function DemoGeraete() As List(Of AkkuStand)
        Return New List(Of AkkuStand) From {
            New AkkuStand With {.Id = "d1", .Name = "PRO X Wireless", .Prozent = 14, .RestMinuten = 150},
            New AkkuStand With {.Id = "d2", .Name = "Virtuoso SE", .Prozent = 82, .RestMinuten = 960},
            New AkkuStand With {.Id = "d3", .Name = "G502 X", .Art = GeraeteArt.Maus, .Prozent = 64, .Laedt = True},
            New AkkuStand With {.Id = "d4", .Name = "G915", .Art = GeraeteArt.Tastatur, .Prozent = 27, .RestMinuten = 480},
            New AkkuStand With {.Id = "d5", .Name = "Xbox-Controller", .Art = GeraeteArt.Controller, .Prozent = 60, .Stufe = "mittel"}}
    End Function
End Module

''' <summary>Schätzt die Restzeit aus dem bisherigen Verbrauch.</summary>
Friend Class RestzeitSchaetzer
    Private Class Start
        Public Zeit As Date
        Public Prozent, Letzter As Integer
    End Class
    Private ReadOnly starts As New Dictionary(Of String, Start)

    Friend Sub Eintragen(s As AkkuStand, jetzt As Date)
        Dim a As Start = Nothing
        If s.Laedt OrElse s.Stufe <> "" Then
            starts.Remove(s.Id)
            Return
        End If
        If Not starts.TryGetValue(s.Id, a) OrElse s.Prozent > a.Letzter + 1 Then
            starts(s.Id) = New Start With {.Zeit = jetzt, .Prozent = s.Prozent, .Letzter = s.Prozent}
            Return
        End If
        a.Letzter = s.Prozent
        Dim weg = a.Prozent - s.Prozent, minuten = (jetzt - a.Zeit).TotalMinutes
        If weg >= 3 AndAlso minuten >= 20 Then s.RestMinuten = CInt(Math.Min(20000, s.Prozent * minuten / weg))
    End Sub

    ''' <summary>Gerät war aus: neu anfangen, sonst zählt die Pause als Laufzeit.</summary>
    Friend Sub Vergessen(vorhanden As IEnumerable(Of String))
        For Each id In starts.Keys.Except(vorhanden).ToList()
            starts.Remove(id)
        Next
    End Sub
End Class

''' <summary>Entscheidet, wann gewarnt wird: einmal an der Grenze, auf Wunsch noch bei 10 und 5 %.</summary>
Friend Class Warner
    Private ReadOnly letzteStufe As New Dictionary(Of String, Integer)
    Private ReadOnly warAmLaden As New HashSet(Of String)

    Friend Function Pruefen(stand As AkkuStand, grenze As Integer, Optional nochmal As Boolean = True) As Boolean
        If stand.Laedt OrElse stand.Prozent > grenze + 3 Then
            letzteStufe.Remove(stand.Id)   ' geladen: beim nächsten Mal wieder warnen
            Return False
        End If
        Dim stufe = Integer.MaxValue
        For Each s In If(nochmal, {grenze, 10, 5}, {grenze})
            If s <= grenze AndAlso stand.Prozent <= s AndAlso s < stufe Then stufe = s
        Next
        If stufe = Integer.MaxValue Then Return False
        Dim alt As Integer
        If letzteStufe.TryGetValue(stand.Id, alt) AndAlso alt <= stufe Then Return False
        letzteStufe(stand.Id) = stufe
        Return True
    End Function

    ''' <summary>Meldet genau einmal, wenn ein Gerät am Kabel voll wird.</summary>
    Friend Function GeradeVoll(stand As AkkuStand) As Boolean
        If stand.Laedt AndAlso stand.Prozent < 100 Then warAmLaden.Add(stand.Id)
        Return stand.Prozent >= 100 AndAlso warAmLaden.Remove(stand.Id)
    End Function
End Class

Friend Enum MeldungsArt
    Schwach
    Voll
    Stufe
    Laden
    Verbunden
End Enum

''' <summary>Erkennt, was seit der letzten Abfrage passiert ist: Prozent-Schritt, Kabel dran, Gerät an.</summary>
Friend Class Beobachter
    Private Class Merker
        Public Unten, Oben As Integer
        Public Lud As Boolean
    End Class
    Private ReadOnly merkliste As New Dictionary(Of String, Merker)
    Private erste As Boolean = True

    Friend Function Neues(liste As List(Of AkkuStand), schritt As Integer) As List(Of KeyValuePair(Of AkkuStand, MeldungsArt))
        Dim raus As New List(Of KeyValuePair(Of AkkuStand, MeldungsArt))
        For Each id In merkliste.Keys.Except(liste.Select(Function(x) x.Id)).ToList()
            merkliste.Remove(id)
        Next
        For Each s In liste
            Dim m As Merker = Nothing
            If Not merkliste.TryGetValue(s.Id, m) Then
                m = New Merker With {.Lud = s.Laedt}
                merkliste(s.Id) = m
                Grenzen(m, s.Prozent, schritt)
                If Not erste Then raus.Add(New KeyValuePair(Of AkkuStand, MeldungsArt)(s, MeldungsArt.Verbunden))
                Continue For
            End If
            If s.Laedt AndAlso Not m.Lud Then raus.Add(New KeyValuePair(Of AkkuStand, MeldungsArt)(s, MeldungsArt.Laden))
            m.Lud = s.Laedt
            If s.Prozent <= m.Unten OrElse s.Prozent >= m.Oben Then
                Grenzen(m, s.Prozent, schritt)
                If schritt > 0 AndAlso s.Prozent < 100 AndAlso raus.All(Function(x) x.Key IsNot s) Then raus.Add(New KeyValuePair(Of AkkuStand, MeldungsArt)(s, MeldungsArt.Stufe))
            End If
        Next
        erste = False
        Return raus
    End Function

    ' Nächste Marken über und unter dem Stand. Zittert der Wert um eine Marke, meldet sie sich so nur einmal.
    Private Shared Sub Grenzen(m As Merker, p As Integer, schritt As Integer)
        Dim s = If(schritt = 0, 10, schritt)
        m.Unten = ((p - 1) \ s) * s
        If p <= m.Unten OrElse p <= 1 Then m.Unten = -1
        m.Oben = (p \ s) * s + s
    End Sub
End Class
