Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Net.WebSockets
Imports System.Text
Imports System.Threading
Imports System.Web.Script.Serialization

''' <summary>Liest die Akkustände aller Logitech-Geräte aus dem laufenden G HUB (nur lokal auf diesem PC).</summary>
Friend Module GHubQuelle
    Friend Function Lesen(protokoll As StringBuilder) As List(Of AkkuStand)
        Try
            Return Lesen("ws://localhost:9010", protokoll)
        Catch ex As WebSocketException
            Return Lesen("ws://127.0.0.1:9010", protokoll)   ' falls "localhost" nicht aufgelöst wird
        End Try
    End Function

    Private Function Lesen(adresse As String, protokoll As StringBuilder) As List(Of AkkuStand)
        Dim ergebnis As New List(Of AkkuStand)
        Using ende As New CancellationTokenSource(4000), ws As New ClientWebSocket()
            ws.Options.SetRequestHeader("Origin", "file://")
            ws.Options.AddSubProtocol("json")
            ws.ConnectAsync(New Uri(adresse), ende.Token).GetAwaiter().GetResult()
            Senden(ws, "/devices/list", ende.Token)

            Dim offen As New Dictionary(Of String, AkkuStand)
            Dim listeDa = False
            Try
                While Not listeDa OrElse offen.Count > 0
                    Dim nachricht = TryCast(New JavaScriptSerializer() With {.MaxJsonLength = 20000000}.DeserializeObject(Empfangen(ws, ende.Token)), Dictionary(Of String, Object))
                    If nachricht Is Nothing Then Continue While
                    Dim pfad = Text(nachricht, "path")
                    Dim inhalt = Objekt(nachricht, "payload")

                    If pfad = "/devices/list" AndAlso Not listeDa Then
                        listeDa = True
                        If inhalt Is Nothing Then Exit While
                        For Each g In Geraete(inhalt)
                            offen(g.Id) = g
                            Senden(ws, "/battery/" & g.Id & "/state", ende.Token)
                        Next
                    ElseIf pfad.StartsWith("/battery/dev") AndAlso pfad.EndsWith("/state") Then
                        Dim id = pfad.Split("/"c)(2)
                        Dim g As AkkuStand = Nothing
                        If offen.TryGetValue(id, g) Then
                            offen.Remove(id)
                            If inhalt IsNot Nothing AndAlso inhalt.ContainsKey("percentage") Then
                                g.Prozent = Math.Max(0, Math.Min(100, Convert.ToInt32(inhalt("percentage"))))
                                g.Laedt = inhalt.ContainsKey("charging") AndAlso TypeOf inhalt("charging") Is Boolean AndAlso CBool(inhalt("charging"))
                                ergebnis.Add(g)
                                protokoll.AppendLine("G HUB: " & g.Name & " = " & g.Prozent & " %" & If(g.Laedt, " (lädt)", ""))
                            Else
                                protokoll.AppendLine("G HUB: " & g.Name & " = kein Akkustand (aus?)")
                            End If
                        End If
                    End If
                End While
            Catch ex As OperationCanceledException
                protokoll.AppendLine("G HUB: Antwort unvollständig")   ' behalten, was schon da ist
            End Try
            If listeDa AndAlso ergebnis.Count = 0 Then protokoll.AppendLine("G HUB: verbunden, aber kein Gerät mit Akku aktiv")
            ws.Abort()
        End Using
        Return ergebnis
    End Function

    Private Function Geraete(inhalt As Dictionary(Of String, Object)) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        Dim roh As Object = Nothing
        If Not inhalt.TryGetValue("deviceInfos", roh) Then Return liste
        For Each eintrag In TryCast(roh, Object())
            Dim d = TryCast(eintrag, Dictionary(Of String, Object))
            If d Is Nothing Then Continue For
            Dim faehig = Objekt(d, "capabilities")
            If faehig Is Nothing OrElse Not faehig.ContainsKey("hasBatteryStatus") OrElse Not True.Equals(faehig("hasBatteryStatus")) Then Continue For
            Dim zustand = Text(d, "state").ToUpperInvariant()
            If zustand = "ABSENT" OrElse zustand = "NOT_CONNECTED" Then Continue For
            Dim g As New AkkuStand With {.Id = Text(d, "id"), .Name = Kurz(Text(d, "extendedDisplayName"))}
            If g.Id = "" Then Continue For
            If g.Name = "" Then g.Name = "Logitech-Gerät"
            Select Case Text(d, "deviceType").ToUpperInvariant()
                Case "HEADSET" : g.Art = GeraeteArt.Headset
                Case "MOUSE" : g.Art = GeraeteArt.Maus
                Case "KEYBOARD" : g.Art = GeraeteArt.Tastatur
                Case Else : g.Art = GeraeteArt.Sonstiges
            End Select
            liste.Add(g)
        Next
        Return liste
    End Function

    ''' <summary>"Logitech PRO X Wireless Gaming Headset" wird zu "PRO X Wireless".</summary>
    Friend Function Kurz(name As String) As String
        For Each weg In {"Logitech ", "Corsair ", "SteelSeries ", " Gaming Headset", " Gaming Mouse", " Gaming Keyboard", " Gaming Receiver", " Gaming Dongle", " LIGHTSPEED", " USB Receiver"}
            Dim i = name.IndexOf(weg, StringComparison.OrdinalIgnoreCase)
            If i >= 0 AndAlso name.Length > weg.Length Then name = name.Remove(i, weg.Length)
        Next
        Return name.Trim()
    End Function

    Private Sub Senden(ws As ClientWebSocket, pfad As String, ct As CancellationToken)
        Dim b = Encoding.UTF8.GetBytes("{""msgId"":"""",""verb"":""GET"",""path"":""" & pfad & """}")
        ws.SendAsync(New ArraySegment(Of Byte)(b), WebSocketMessageType.Text, True, ct).GetAwaiter().GetResult()
    End Sub

    Private Function Empfangen(ws As ClientWebSocket, ct As CancellationToken) As String
        Dim puffer(16383) As Byte
        Using ms As New MemoryStream()
            Do
                Dim r = ws.ReceiveAsync(New ArraySegment(Of Byte)(puffer), ct).GetAwaiter().GetResult()
                If r.MessageType = WebSocketMessageType.Close Then Throw New IOException("Verbindung beendet")
                ms.Write(puffer, 0, r.Count)
                If r.EndOfMessage Then Return Encoding.UTF8.GetString(ms.ToArray())
            Loop
        End Using
    End Function

    Private Function Text(d As Dictionary(Of String, Object), schluessel As String) As String
        Dim o As Object = Nothing
        Return If(d.TryGetValue(schluessel, o) AndAlso o IsNot Nothing, o.ToString(), "")
    End Function

    Private Function Objekt(d As Dictionary(Of String, Object), schluessel As String) As Dictionary(Of String, Object)
        Dim o As Object = Nothing
        Return If(d.TryGetValue(schluessel, o), TryCast(o, Dictionary(Of String, Object)), Nothing)
    End Function
End Module
