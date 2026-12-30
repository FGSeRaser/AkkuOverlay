Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Web.Script.Serialization
Imports System.Windows.Forms

''' <summary>Headsets vieler Marken über das freie Programm HeadsetControl (eigener Prozess, liegt in "tools").</summary>
Friend Module HeadsetHelfer
    Friend ReadOnly Pfad As String = Path.Combine(Application.StartupPath, "tools", "headsetcontrol.exe")

    ' Corsair-Funksticks (z. B. Virtuoso SE) fangen an zu knacksen oder hängen sich auf, wenn man sie
    ' zu oft anspricht. Darum werden sie nur alle paar Minuten einzeln gefragt, alles andere wie gehabt.
    Private bekannt As New List(Of String)                                 ' "1b1c:0a3e" – Geräte, die der Helfer kennt
    Private usbStand As String = Nothing                                   ' angeschlossene USB-Geräte beim letzten Komplettlauf
    Private ReadOnly zuletzt As New Dictionary(Of String, Date)            ' Gerät -> letzte Abfrage
    Private ReadOnly merk As New Dictionary(Of String, List(Of AkkuStand)) ' Gerät -> letztes Ergebnis

    Friend Function Schluessel(vid As String, pid As String) As String
        Dim norm = Function(x As String) x.Trim().ToLowerInvariant().Replace("0x", "").PadLeft(4, "0"c)
        Return norm(vid) & ":" & norm(pid)
    End Function

    ''' <summary>"0x1b1c:0x0a3e" (Id im Overlay, bleibt wegen der gespeicherten Einstellungen so) -> "1b1c:0a3e"</summary>
    Friend Function AusId(id As String) As String
        Dim teile = id.Split(":"c)
        Return If(teile.Length = 2, Schluessel(teile(0), teile(1)), id)
    End Function

    Friend Function IstCorsair(id As String) As Boolean
        Return id.StartsWith("1b1c:")
    End Function

    Friend Function Lesen(protokoll As StringBuilder, usb As List(Of HidQuelle.HidGeraet), corsairSekunden As Integer, normalSekunden As Integer) As List(Of AkkuStand)
        Dim stand = String.Join(",", usb.Select(Function(x) Schluessel(x.Vid.ToString("x"), x.Pid.ToString("x"))).Distinct().OrderBy(Function(x) x))
        ' Erster Lauf, Gerät an-/abgesteckt oder kein Corsair dabei: wie bisher alles auf einmal fragen
        If stand <> usbStand OrElse Not bekannt.Exists(AddressOf IstCorsair) Then
            Dim gefunden As New List(Of String)
            Dim alle = Aufrufen("-b -o json", protokoll, gefunden)
            bekannt = gefunden
            usbStand = stand
            merk.Clear()
            For Each id In bekannt
                Dim dieses = id
                zuletzt(id) = Date.Now
                merk(id) = alle.Where(Function(x) AusId(x.Id) = dieses).Select(Function(x) x.Kopie()).ToList()
            Next
            Return alle
        End If
        ' Ein Corsair ist dabei: jedes Gerät einzeln fragen, den Corsair nur alle corsairSekunden
        Dim liste As New List(Of AkkuStand)
        For Each id In bekannt
            Dim alt As List(Of AkkuStand) = Nothing
            Dim hat = merk.TryGetValue(id, alt) AndAlso alt.Count > 0
            ' Liefert der Corsair gerade nichts (Headset aus), normal oft nachsehen, damit er nach dem Einschalten schnell auftaucht
            Dim warten = If(IstCorsair(id) AndAlso hat, Math.Max(corsairSekunden, normalSekunden), 0)
            Dim seit = If(zuletzt.ContainsKey(id), (Date.Now - zuletzt(id)).TotalSeconds, Double.MaxValue)
            If seit >= warten - 5 Then
                alt = Aufrufen("-d " & id & " -b -o json", protokoll, Nothing)
                merk(id) = alt
                zuletzt(id) = Date.Now
            Else
                protokoll.AppendLine("Headset-Helfer: " & id & " geschont, nächste Abfrage in " & CInt(warten - seit) & " s")
            End If
            liste.AddRange(alt.Select(Function(x) x.Kopie()))
        Next
        Return liste
    End Function

    Private Function Aufrufen(argumente As String, protokoll As StringBuilder, gefunden As List(Of String)) As List(Of AkkuStand)
        Dim info As New ProcessStartInfo(Pfad, argumente) With {.UseShellExecute = False, .CreateNoWindow = True, .RedirectStandardOutput = True, .StandardOutputEncoding = Encoding.UTF8}
        Using p = Process.Start(info)
            Dim ausgabe = p.StandardOutput.ReadToEndAsync()
            If Not p.WaitForExit(12000) Then
                p.Kill()
                protokoll.AppendLine("Headset-Helfer: keine Antwort")
                Return New List(Of AkkuStand)
            End If
            Return Auswerten(ausgabe.GetAwaiter().GetResult(), protokoll, gefunden)
        End Using
    End Function

    Friend Function Auswerten(json As String, protokoll As StringBuilder, Optional gefunden As List(Of String) = Nothing) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        Dim wurzel = TryCast(New JavaScriptSerializer().DeserializeObject(json), Dictionary(Of String, Object))
        Dim geraete As Object = Nothing
        If wurzel Is Nothing OrElse Not wurzel.TryGetValue("devices", geraete) OrElse TryCast(geraete, Object()) Is Nothing Then Return liste
        For Each d In DirectCast(geraete, Object()).OfType(Of Dictionary(Of String, Object))()
            Dim name = Feld(d, "product")
            If name = "" Then name = Feld(d, "device")
            Dim id = Schluessel(Feld(d, "id_vendor"), Feld(d, "id_product"))
            If gefunden IsNot Nothing AndAlso Not gefunden.Contains(id) Then gefunden.Add(id)
            Dim akku As Object = Nothing
            Dim werte = If(d.TryGetValue("battery", akku), TryCast(akku, Dictionary(Of String, Object)), Nothing)
            Dim level As Integer
            If werte Is Nothing OrElse Not Integer.TryParse(Feld(werte, "level"), level) OrElse level < 0 OrElse level > 100 Then
                protokoll.AppendLine("Headset-Helfer: " & name & " erkannt, aber kein Akkustand (aus?)")
                Continue For
            End If
            Dim zustand = Feld(werte, "status")
            If zustand <> "BATTERY_AVAILABLE" AndAlso zustand <> "BATTERY_CHARGING" Then Continue For
            protokoll.AppendLine("Headset-Helfer: " & name & " = " & level & " %")
            liste.Add(New AkkuStand With {.Id = Feld(d, "id_vendor") & ":" & Feld(d, "id_product"), .Name = GHubQuelle.Kurz(name), .Marke = Feld(d, "id_vendor").Replace("0x", ""),
                .Art = GeraeteArt.Headset, .Prozent = level, .Laedt = zustand = "BATTERY_CHARGING"})
        Next
        Return liste
    End Function

    Private Function Feld(d As Dictionary(Of String, Object), k As String) As String
        Dim o As Object = Nothing
        Return If(d.TryGetValue(k, o) AndAlso o IsNot Nothing, o.ToString(), "")
    End Function
End Module

''' <summary>Logitech-Mäuse und -Tastaturen direkt über den Empfänger (HID++ 2.0), wenn G HUB nicht läuft.</summary>
Friend Module LogitechDirekt
    Private Class Ziel
        Public Name As String
        Public Art As GeraeteArt
        Public Nummer, Platz As Byte
        Public Funktion As Integer
    End Class
    Private ReadOnly bekannt As New Dictionary(Of String, Ziel)

    Friend Function Lesen(alle As List(Of HidQuelle.HidGeraet), protokoll As StringBuilder) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        For Each g In alle.Where(Function(x) x.Vid = &H46D AndAlso x.SeitenNr = &HFF00 AndAlso (x.Usage And &HFF) = 2 AndAlso x.AusLaenge = 20)
            For Each nr In New Byte() {1, 2, 3, 4, 5, 6, 255}
                Dim id = g.Pfad.ToLowerInvariant() & "#" & nr
                Dim z As Ziel = Nothing
                If Not bekannt.TryGetValue(id, z) Then
                    z = Erkennen(g, nr, protokoll)
                    If z Is Nothing Then Continue For
                    bekannt(id) = z
                End If
                Dim a = Rufen(g, nr, z.Platz, If(z.Funktion = &H1004, CByte(1), CByte(0)), {0, 0, 0}, protokoll)
                Dim s = Auswerten(a, z.Funktion)
                If s Is Nothing Then Continue For
                s.Id = "LOGI:" & g.Pid.ToString("X4") & ":" & nr
                s.Name = GHubQuelle.Kurz(z.Name) : s.Art = z.Art
                liste.Add(s)
            Next
        Next
        Return liste
    End Function

    Private Function Erkennen(g As HidQuelle.HidGeraet, nr As Byte, protokoll As StringBuilder) As Ziel
        For Each f In {&H1004, &H1000, &H1001}
            Dim a = Rufen(g, nr, 0, 0, {CByte(f >> 8), CByte(f And 255), 0}, protokoll)
            If a Is Nothing Then Return Nothing   ' Platz leer oder Gerät schläft
            If a(4) = 0 Then Continue For
            Dim z As New Ziel With {.Nummer = nr, .Platz = a(4), .Funktion = f, .Name = "Logitech-Gerät", .Art = GeraeteArt.Maus}
            Dim n = Rufen(g, nr, 0, 0, {0, 5, 0}, protokoll)
            If n IsNot Nothing AndAlso n(4) <> 0 Then
                Dim platz = n(4), laenge = Rufen(g, nr, platz, 0, {0, 0, 0}, protokoll), name = ""
                While laenge IsNot Nothing AndAlso name.Length < laenge(4)
                    Dim teil = Rufen(g, nr, platz, 1, {CByte(name.Length), 0, 0}, protokoll)
                    If teil Is Nothing Then Exit While
                    name &= Encoding.ASCII.GetString(teil, 4, Math.Min(16, laenge(4) - name.Length))
                End While
                If name.Trim(ChrW(0), " "c) <> "" Then z.Name = name.Trim(ChrW(0), " "c)
                Dim typ = Rufen(g, nr, platz, 2, {0, 0, 0}, protokoll)
                If typ IsNot Nothing Then z.Art = If(typ(4) = 0 OrElse typ(4) = 2, GeraeteArt.Tastatur, If(typ(4) = 8, GeraeteArt.Headset, GeraeteArt.Maus))
            End If
            Return z
        Next
        Return Nothing
    End Function

    Private Function Rufen(g As HidQuelle.HidGeraet, nr As Byte, platz As Byte, funktion As Byte, werte As Byte(), protokoll As StringBuilder) As Byte()
        Dim a(19) As Byte, kennung = CByte(funktion * 16 + 10)
        a(0) = &H11 : a(1) = nr : a(2) = platz : a(3) = kennung
        Array.Copy(werte, 0, a, 4, 3)
        Dim r = HidQuelle.Fragen(g, a, protokoll, False, Function(x) x(1) = nr AndAlso ((x(2) = platz AndAlso x(3) = kennung) OrElse (x(2) >= &H8F AndAlso x(3) = platz AndAlso x(4) = kennung)), 300)
        Return If(r IsNot Nothing AndAlso r(2) = platz, r, Nothing)
    End Function

    Friend Function Auswerten(a As Byte(), funktion As Integer) As AkkuStand
        If a Is Nothing Then Return Nothing
        Dim p As Integer = a(4), laedt As Boolean
        Select Case funktion
            Case &H1004
                laedt = a(6) = 1 OrElse a(6) = 2
                If p = 0 Then p = If((a(5) And 8) <> 0, 100, If((a(5) And 4) <> 0, 60, If((a(5) And 2) <> 0, 15, 5)))
            Case &H1000
                laedt = a(6) = 1 OrElse a(6) = 2 OrElse a(6) = 4
                If p = 0 Then Return Nothing
            Case &H1001
                Dim mv = CInt(a(4)) * 256 + a(5)
                If mv < 3000 Then Return Nothing
                p = HidQuelle.Kurve(mv)
                laedt = (a(6) And &H80) <> 0 AndAlso (a(6) And 7) = 0
        End Select
        Return New AkkuStand With {.Prozent = Math.Min(100, p), .Laedt = laedt}
    End Function
End Module

''' <summary>Razer-Mäuse und -Tastaturen direkt über den Empfänger.</summary>
Friend Module Razer
    Private ReadOnly kennungen As New Dictionary(Of Integer, Byte)

    Friend Function Lesen(alle As List(Of HidQuelle.HidGeraet), protokoll As StringBuilder) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        For Each gruppe In alle.Where(Function(x) x.Vid = &H1532 AndAlso x.MerkLaenge = 91).GroupBy(Function(x) x.Pid)
            For Each g In gruppe
                Dim s = Geraet(g, protokoll)
                If s Is Nothing Then Continue For
                liste.Add(s)
                Exit For
            Next
        Next
        Return liste
    End Function

    Private Function Geraet(g As HidQuelle.HidGeraet, protokoll As StringBuilder) As AkkuStand
        Using h = CreateFileW(g.Pfad, 0UI, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)
            If h.IsInvalid Then Return Nothing
            Dim merk As Byte
            For Each k In If(kennungen.TryGetValue(g.Pid, merk), {merk}, New Byte() {&H1F, &H3F, &HFF})
                Dim level = Fragen(h, k, &H80)
                If level <= 0 Then Continue For
                kennungen(g.Pid) = k
                Dim name = If(g.Produkt = "", "Razer-Gerät", g.Produkt)
                protokoll.AppendLine("Razer: " & name & " Rohwert " & level)
                Return New AkkuStand With {.Id = "RAZER:" & g.Pid.ToString("X4"), .Name = GHubQuelle.Kurz(name), .Prozent = CInt(level * 100 / 255), .Laedt = Fragen(h, k, &H84) = 1,
                    .Art = If(Regex.IsMatch(name, "BlackWidow|DeathStalker|Huntsman|Keyboard|Turret", RegexOptions.IgnoreCase), GeraeteArt.Tastatur, GeraeteArt.Maus)}
            Next
        End Using
        Return Nothing
    End Function

    Friend Function Paket(kennung As Byte, befehl As Byte) As Byte()
        Dim b(90) As Byte   ' Stelle 0 = Berichtsnummer, danach 90 Byte Inhalt
        b(2) = kennung : b(6) = 2 : b(7) = 7 : b(8) = befehl
        For i = 3 To 88
            b(89) = b(89) Xor b(i)
        Next
        Return b
    End Function

    Private Function Fragen(h As Microsoft.Win32.SafeHandles.SafeFileHandle, kennung As Byte, befehl As Byte) As Integer
        If Not HidD_SetFeature(h, Paket(kennung, befehl), 91) Then Return -1
        For versuch = 1 To 5
            Thread.Sleep(30)
            Dim a(90) As Byte
            If Not HidD_GetFeature(h, a, 91) Then Return -1
            If a(1) = 1 Then Continue For   ' Gerät ist noch beschäftigt
            Return If(a(1) = 2 AndAlso a(7) = 7 AndAlso a(8) = befehl, a(10), -1)
        Next
        Return -1
    End Function
End Module

''' <summary>ASUS-ROG/TUF- und SteelSeries-Mäuse. Es werden nur bekannte Modelle angesprochen.</summary>
Friend Module AsusUndSteelSeries
    ' Produktnummer -> Name; "*" am Ende: Maus meldet nur Viertel-Schritte
    Friend ReadOnly Asus As New Dictionary(Of Integer, String) From {
        {&H18A0, "Gladius II Wireless*"}, {&H18B4, "Strix Carry*"}, {&H18E3, "Chakram*"}, {&H18E5, "Chakram*"}, {&H1906, "Pugio II*"}, {&H1908, "Pugio II*"},
        {&H1947, "Strix Impact II*"}, {&H1949, "Strix Impact II*"}, {&H195E, "Keris Wireless*"}, {&H1960, "Keris Wireless*"}, {&H1977, "Spatha X"}, {&H1979, "Spatha X"},
        {&H197D, "Gladius III"}, {&H197F, "Gladius III"}, {&H19F4, "TUF M4 Wireless"}, {&H1A18, "Chakram X"}, {&H1A1A, "Chakram X"}, {&H1A24, "ASUS MD200"},
        {&H1A57, "Keris EVA*"}, {&H1A59, "Keris EVA*"}, {&H1A66, "Keris Aimpoint"}, {&H1A68, "Keris Aimpoint"}, {&H1A70, "Gladius III Aimpoint"}, {&H1A72, "Gladius III Aimpoint"},
        {&H1A8D, "TX Gaming Mouse"}, {&H1A92, "Harpe Ace"}, {&H1A94, "Harpe Ace"}, {&H1ACE, "ROG-Maus (Omni)"}, {&H1AD0, "Harpe II Ace"}, {&H1AF3, "TX Gaming Mini"}, {&H1AF5, "TX Gaming Mini"},
        {&H1B0A, "Gladius III EVA-02"}, {&H1B0C, "Gladius III EVA-02"}, {&H1B16, "Keris II Ace"}, {&H1B63, "Harpe Ace Mini"}, {&H1B67, "Harpe Ace Extreme"}, {&H1C0C, "Keris II Origin"},
        {&H1C56, "TUF Mini Miku"}, {&H1C57, "TUF Mini Miku"}, {&H1C69, "Harpe II Ace"}, {&H1CD3, "ProArt MD301"}, {&H1CD5, "ProArt MD301"}, {&H1D4C, "Keris II Origin KJP"}}

    Private ReadOnly Steel As New Dictionary(Of Integer, String) From {
        {&H1838, "Aerox 3 Wireless"}, {&H1878, "Aerox 3 Wireless"}, {&H183A, "Aerox 3 Wireless"}, {&H187A, "Aerox 3 Wireless"}, {&H1852, "Aerox 5 Wireless"}, {&H185C, "Aerox 5 Wireless"}, {&H1860, "Aerox 5 Wireless"},
        {&H1854, "Aerox 5 Wireless"}, {&H185E, "Aerox 5 Wireless"}, {&H1862, "Aerox 5 Wireless"}, {&H1858, "Aerox 9 Wireless"}, {&H1874, "Aerox 9 Wireless"}, {&H185A, "Aerox 9 Wireless"}, {&H1876, "Aerox 9 Wireless"},
        {&H1840, "Prime Wireless"}, {&H1842, "Prime Wireless"}, {&H1848, "Prime Mini Wireless"}, {&H184A, "Prime Mini Wireless"},
        {&H1830, "Rival 3 Wireless"}, {&H1872, "Rival 3 Wireless Gen 2"}, {&H1726, "Rival 650"}, {&H172B, "Rival 650"}}
    Private ReadOnly SteelFunk As Integer() = {&H1838, &H1878, &H1852, &H185C, &H1860, &H1858, &H1874, &H1840, &H1848}
    Private ReadOnly SteelAlt As Integer() = {&H1830, &H1872, &H1726, &H172B}

    Friend Function Lesen(alle As List(Of HidQuelle.HidGeraet), protokoll As StringBuilder) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        For Each g In alle.Where(Function(x) x.SeitenNr >= &HFF00 AndAlso x.AusLaenge > 0 AndAlso x.EinLaenge > 0)
            Dim s As AkkuStand = Nothing, name = "", id = g.Vid.ToString("X4") & ":" & g.Pid.ToString("X4")
            If liste.Exists(Function(x) x.Id = id) Then Continue For
            If g.Vid = &HB05 AndAlso Asus.TryGetValue(g.Pid, name) AndAlso g.AusLaenge >= 64 Then
                Dim omni = g.Pid = &H1ACE OrElse g.Pid = &H1AD0
                If omni AndAlso Not g.Pfad.ToLowerInvariant().Contains("mi_02&col03") Then Continue For
                Dim a = HidQuelle.Fragen(g, {If(omni, CByte(3), CByte(0)), &H12, 7}, protokoll, False, Function(r) r.Length > 10 AndAlso r(1) = &H12 AndAlso r(2) = 7, 500)
                s = AsusAuswerten(a, name.EndsWith("*"))
                name = name.TrimEnd("*"c)
            ElseIf g.Vid = &H1038 AndAlso Steel.TryGetValue(g.Pid, name) Then
                Dim alt = SteelAlt.Contains(g.Pid), befehl = If(alt, CByte(&HAA), If(SteelFunk.Contains(g.Pid), CByte(&HD2), CByte(&H92)))
                Dim a = HidQuelle.Fragen(g, If(alt, New Byte() {0, befehl, 1}, New Byte() {0, befehl}), protokoll, False, Function(r) r.Length > 3 AndAlso (alt OrElse r(1) = befehl), 300)
                s = SteelAuswerten(a, alt)
            End If
            If s Is Nothing Then Continue For
            s.Id = id : s.Name = name : s.Art = GeraeteArt.Maus
            liste.Add(s)
        Next
        Return liste
    End Function

    Friend Function AsusAuswerten(a As Byte(), viertel As Boolean) As AkkuStand
        If a Is Nothing Then Return Nothing
        Dim p = a(5) * If(viertel, 25, 1)
        If p <= 0 OrElse p > 100 Then Return Nothing   ' Maus schläft
        Return New AkkuStand With {.Prozent = p, .Laedt = a(10) > 0}
    End Function

    Friend Function SteelAuswerten(a As Byte(), alt As Boolean) As AkkuStand
        If a Is Nothing Then Return Nothing
        Dim p = If(alt, CInt(a(1)), ((a(2) And &H7F) - 1) * 5)
        If p < 0 OrElse p > 100 OrElse (alt AndAlso p = 0) Then Return Nothing
        Return New AkkuStand With {.Prozent = p, .Laedt = If(alt, a(3) <> 0, (a(2) And &H80) <> 0)}
    End Function
End Module

''' <summary>Xbox- und PlayStation-Controller.</summary>
Friend Module Controller
    Friend Function Lesen(alle As List(Of HidQuelle.HidGeraet), protokoll As StringBuilder) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        Try
            For i = 0 To 3
                Dim b As XINPUT_BATTERY
                If XInputGetBatteryInformation(i, 0, b) <> 0 OrElse (b.Typ <> 2 AndAlso b.Typ <> 3) Then Continue For
                Dim stufe = Math.Min(3, CInt(b.Stufe))
                liste.Add(New AkkuStand With {.Id = "XBOX:" & i, .Name = "Xbox-Controller" & If(i > 0, " " & (i + 1), ""), .Art = GeraeteArt.Controller,
                    .Prozent = {5, 15, 60, 100}(stufe), .Stufe = {"leer", "schwach", "mittel", "voll"}(stufe)})
            Next
        Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
            protokoll.AppendLine("Xbox: nicht verfügbar")
        End Try
        Dim nr = 0
        For Each g In alle.Where(Function(x) x.Vid = &H54C AndAlso x.SeitenNr = 1 AndAlso x.Usage = 5)
            Dim ps5 = g.Pid = &HCE6 OrElse g.Pid = &HDF2, ps4 = g.Pid = &H5C4 OrElse g.Pid = &H9CC
            If Not ps5 AndAlso Not ps4 Then Continue For
            Dim s = SonyAuswerten(HidQuelle.Mitlesen(g, 200), ps5)
            If s Is Nothing Then
                protokoll.AppendLine("PlayStation: Controller sendet per Bluetooth keinen Akkustand (Steam starten hilft oft)")
                Continue For
            End If
            nr += 1
            s.Id = "SONY:" & nr : s.Name = If(ps5, "DualSense", "DualShock 4") & If(nr > 1, " " & nr, "") : s.Art = GeraeteArt.Controller
            liste.Add(s)
        Next
        Return liste
    End Function

    Friend Function SonyAuswerten(r As Byte(), ps5 As Boolean) As AkkuStand
        If r Is Nothing Then Return Nothing
        Dim stelle = -1
        If ps5 Then
            If r(0) = 1 AndAlso r.Length = 64 Then stelle = 53
            If r(0) = &H31 AndAlso r.Length > 54 Then stelle = 54
        Else
            If r(0) = 1 AndAlso r.Length = 64 Then stelle = 30
            If r(0) = &H11 AndAlso r.Length > 32 Then stelle = 32
        End If
        If stelle < 0 Then Return Nothing
        Dim level = r(stelle) And 15, oben = r(stelle) >> 4
        If ps5 Then
            If oben > 2 Then Return Nothing
            Return New AkkuStand With {.Prozent = If(oben = 2, 100, Math.Min(100, level * 10 + 5)), .Laedt = oben = 1}
        End If
        Return New AkkuStand With {.Prozent = Math.Min(100, level * 10 + If(level < 10, 5, 0)), .Laedt = (oben And 1) = 1 AndAlso level < 11}
    End Function
End Module

''' <summary>Alles, was Windows selbst als Bluetooth-Gerät mit Akku kennt (Kopfhörer, Mäuse, Tastaturen).</summary>
Friend Module Bluetooth
    Private Class Eintrag
        Public Name As String = ""
        Public Akku As Integer = -1
        Public Verbunden As Boolean
        Public Geraeteklasse As String = ""
    End Class

    Friend Function Lesen(protokoll As StringBuilder) As List(Of AkkuStand)
        Dim funde As New Dictionary(Of String, Eintrag)
        For Each bus In {"BTHENUM", "BTHLE"}
            Dim satz = SetupDiGetClassDevsAlle(IntPtr.Zero, bus, IntPtr.Zero, 6)   ' angeschlossen, alle Klassen
            If satz = New IntPtr(-1) Then Continue For
            Try
                Dim i = 0
                Do
                    Dim d As New SP_DEVINFO_DATA
                    d.cbSize = Marshal.SizeOf(d)
                    If Not SetupDiEnumDeviceInfo(satz, i, d) Then Exit Do
                    i += 1
                    Dim id As New StringBuilder(512), n = 0
                    If Not SetupDiGetDeviceInstanceIdW(satz, d, id, 512, n) Then Continue Do
                    Dim adresse = AdresseAus(id.ToString())
                    If adresse = "" Then Continue Do
                    Dim e As Eintrag = Nothing
                    If Not funde.TryGetValue(adresse, e) Then
                        e = New Eintrag()
                        funde(adresse) = e
                    End If
                    Dim akku = Eigenschaft(satz, d, New DEVPROPKEY("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2))
                    If akku IsNot Nothing AndAlso akku.Length > 0 AndAlso akku(0) <= 100 Then e.Akku = akku(0)
                    If id.ToString().ToUpperInvariant().Contains("\DEV_") Then
                        Dim name = Eigenschaft(satz, d, New DEVPROPKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14))
                        If name IsNot Nothing Then e.Name = Encoding.Unicode.GetString(name).TrimEnd(ChrW(0))
                        Dim an = Eigenschaft(satz, d, New DEVPROPKEY("83DA6326-97A6-4088-9453-A1923F573B29", 15))
                        If an IsNot Nothing AndAlso an.Length > 0 AndAlso an(0) <> 0 Then e.Verbunden = True
                    End If
                Loop
            Finally
                SetupDiDestroyDeviceInfoList(satz)
            End Try
        Next
        Dim liste As New List(Of AkkuStand)
        For Each f In funde.Where(Function(x) x.Value.Akku >= 0)
            protokoll.AppendLine("Bluetooth: " & f.Value.Name & " = " & f.Value.Akku & " %" & If(f.Value.Verbunden, "", " (nicht verbunden)"))
            If f.Value.Verbunden Then liste.Add(New AkkuStand With {.Id = "BT:" & f.Key, .Name = GHubQuelle.Kurz(f.Value.Name), .Prozent = f.Value.Akku, .Art = ArtAusName(f.Value.Name)})
        Next
        Return liste
    End Function

    Friend Function AdresseAus(id As String) As String
        Dim m = Regex.Match(id, "DEV_([0-9A-F]{12})|[&_]([0-9A-F]{12})_C[0-9A-F]{8}", RegexOptions.IgnoreCase)
        Return (m.Groups(1).Value & m.Groups(2).Value).ToUpperInvariant()
    End Function

    Private Function ArtAusName(n As String) As GeraeteArt
        If Regex.IsMatch(n, "controller|gamepad|xbox|joy-con", RegexOptions.IgnoreCase) Then Return GeraeteArt.Controller
        If Regex.IsMatch(n, "mouse|maus|\bMX (Master|Anywhere)", RegexOptions.IgnoreCase) Then Return GeraeteArt.Maus
        If Regex.IsMatch(n, "keyboard|tastatur|\bkeys\b", RegexOptions.IgnoreCase) Then Return GeraeteArt.Tastatur
        If Regex.IsMatch(n, "head|bud|ear|pod|WH-|WF-|phone|soundcore|virtuoso", RegexOptions.IgnoreCase) Then Return GeraeteArt.Headset
        Return GeraeteArt.Sonstiges
    End Function

    Private Function Eigenschaft(satz As IntPtr, d As SP_DEVINFO_DATA, key As DEVPROPKEY) As Byte()
        Dim b(511) As Byte, typ = 0, n = 0
        If Not SetupDiGetDevicePropertyW(satz, d, key, typ, b, b.Length, n, 0) Then Return Nothing
        Array.Resize(b, Math.Min(n, b.Length))
        Return b
    End Function
End Module

''' <summary>
''' Corsair-Geräte über iCUE. Braucht iCUESDK.x64_2019.dll aus Corsairs iCUE SDK im Ordner "tools";
''' die Datei liegt aus Lizenzgründen nicht bei.
''' </summary>
Friend Module Corsair
    <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Sub ZustandNeu(kontext As IntPtr, daten As IntPtr)
    <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Function DConnect(cb As ZustandNeu, kontext As IntPtr) As Integer
    <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Function DGeraete(ByRef filter As Integer, max As Integer, liste As IntPtr, ByRef anzahl As Integer) As Integer
    <UnmanagedFunctionPointer(CallingConvention.Cdecl)> Private Delegate Function DLesen(id As IntPtr, eigenschaft As Integer, index As UInteger, wert As IntPtr) As Integer
    Private Const GROESSE As Integer = 396
    Private zustand As Integer
    Private gestartet As Boolean
    Private geraete As DGeraete, wertLesen As DLesen
    Private ReadOnly rueckruf As New ZustandNeu(Sub(k, d) zustand = Marshal.ReadInt32(d))

    Friend Function Lesen(protokoll As StringBuilder, ohneHeadset As Boolean) As List(Of AkkuStand)
        Dim liste As New List(Of AkkuStand)
        If Not gestartet Then
            Dim datei = Path.Combine(Application.StartupPath, "tools", "iCUESDK.x64_2019.dll")
            If Not File.Exists(datei) Then Return liste
            Dim h = LoadLibraryW(datei)
            If h = IntPtr.Zero Then
                protokoll.AppendLine("iCUE: DLL lässt sich nicht laden")
                Return liste
            End If
            geraete = Marshal.GetDelegateForFunctionPointer(Of DGeraete)(GetProcAddress(h, "CorsairGetDevices"))
            wertLesen = Marshal.GetDelegateForFunctionPointer(Of DLesen)(GetProcAddress(h, "CorsairReadDeviceProperty"))
            Marshal.GetDelegateForFunctionPointer(Of DConnect)(GetProcAddress(h, "CorsairConnect"))(rueckruf, IntPtr.Zero)
            gestartet = True
            For i = 1 To 20
                If zustand = 6 Then Exit For
                Thread.Sleep(100)
            Next
        End If
        protokoll.AppendLine("iCUE: " & If(zustand = 6, "verbunden", "nicht verbunden (Zustand " & zustand & ")"))
        If zustand <> 6 Then Return liste
        Dim puffer = Marshal.AllocHGlobal(GROESSE * 64), wert = Marshal.AllocHGlobal(32)
        Try
            Dim filter = -1, anzahl = 0
            If geraete(filter, 64, puffer, anzahl) <> 0 Then Return liste
            For i = 0 To anzahl - 1
                Dim p = IntPtr.Add(puffer, i * GROESSE)
                Dim typ = Marshal.ReadInt32(p)
                If ohneHeadset AndAlso typ = 8 Then Continue For   ' kommt schon vom Headset-Helfer: den Funkstick nicht doppelt fragen
                If wertLesen(IntPtr.Add(p, 4), 9, 0UI, wert) <> 0 OrElse Marshal.ReadInt32(wert) <> 1 Then Continue For
                Dim level = Marshal.ReadInt32(wert, 8)
                Dim name = Marshal.PtrToStringAnsi(IntPtr.Add(p, 260))
                protokoll.AppendLine("iCUE: " & name & " = " & level & " %")
                If level < 0 OrElse level > 100 Then Continue For
                liste.Add(New AkkuStand With {.Id = "ICUE:" & Marshal.PtrToStringAnsi(IntPtr.Add(p, 4)), .Name = name, .Marke = "1b1c", .Prozent = level,
                    .Art = If(typ = 1, GeraeteArt.Tastatur, If(typ = 2, GeraeteArt.Maus, If(typ = 8, GeraeteArt.Headset, If(typ = &H1000, GeraeteArt.Controller, GeraeteArt.Sonstiges))))})
            Next
        Finally
            Marshal.FreeHGlobal(puffer)
            Marshal.FreeHGlobal(wert)
        End Try
        Return liste
    End Function
End Module
