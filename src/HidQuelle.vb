Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Threading
Imports Microsoft.Win32.SafeHandles

''' <summary>
''' Fragt den Akku direkt über den Funk-Stick ab, ohne Hersteller-Software.
''' Protokoll-Wissen aus dem Open-Source-Projekt HeadsetControl (github.com/Sapd/HeadsetControl).
''' </summary>
Friend Module HidQuelle
    Friend Class HidGeraet
        Public Pfad As String
        Public Produkt As String = ""
        Public MerkLaenge As Integer
        Public Vid, Pid, SeitenNr, Usage As Integer
        Public EinLaenge, AusLaenge As Integer
    End Class

    ''' <summary>Ersatz, falls der Headset-Helfer fehlt: nur PRO X und Cloud II.</summary>
    Friend Function Lesen(alle As List(Of HidGeraet), protokoll As StringBuilder) As List(Of AkkuStand)
        Dim ergebnis As New List(Of AkkuStand)
        For Each g In alle
            If g.AusLaenge = 0 Then Continue For
            Dim stand As AkkuStand = Nothing
            If g.Vid = &H46D AndAlso (g.Pid = &HAAA OrElse g.Pid = &HABA OrElse g.Pid = &HAA7) AndAlso g.SeitenNr = &HFF43 AndAlso g.Usage = &H202 Then
                stand = ProX(g, protokoll)
            ElseIf g.Vid = &H3F0 AndAlso (g.Pid = &H696 OrElse g.Pid = &H18B) AndAlso g.SeitenNr = &HFF90 Then
                stand = CloudII(g, protokoll, False)
            ElseIf g.Vid = &H951 AndAlso g.Pid = &H1718 AndAlso g.AusLaenge >= 62 Then
                stand = CloudII(g, protokoll, True)
            End If
            If stand Is Nothing Then Continue For
            stand.Id = g.Vid.ToString("X4") & ":" & g.Pid.ToString("X4")
            If Not ergebnis.Exists(Function(x) x.Id = stand.Id) Then ergebnis.Add(stand)
        Next
        Return ergebnis
    End Function

    ' ---------- Logitech G PRO X Wireless ----------
    Private Function ProX(g As HidGeraet, protokoll As StringBuilder) As AkkuStand
        Dim anfrage(19) As Byte
        anfrage(0) = &H11 : anfrage(1) = &HFF : anfrage(2) = &H6 : anfrage(3) = &HD
        Dim a = Fragen(g, anfrage, protokoll, False,
            Function(r) r.Length > 6 AndAlso ((r(2) = &H6 AndAlso r(3) = &HD) OrElse
                                              ((r(2) = &HFF OrElse r(2) = &H8F) AndAlso r(3) = &H6 AndAlso r(4) = &HD)))
        Return ProXAuswerten(a)
    End Function

    Friend Function ProXAuswerten(a As Byte()) As AkkuStand
        If a Is Nothing OrElse a.Length < 7 OrElse a(2) <> &H6 Then Return Nothing   ' Headset ist aus
        Dim millivolt = (CInt(a(4)) << 8) Or a(5)
        If millivolt < 3320 Then Return Nothing
        Return New AkkuStand With {.Name = "PRO X Wireless", .Prozent = Kurve(millivolt), .Laedt = a(6) = 3}
    End Function

    ''' <summary>Akkuspannung in Prozent umrechnen (Schätzwert).</summary>
    Friend Function Kurve(mv As Integer) As Integer
        Dim p = {100, 50, 30, 20, 5, 0}
        Dim v = {4150, 3830, 3780, 3740, 3670, 3320}
        If mv >= v(0) Then Return 100
        For i = 0 To v.Length - 2
            If mv >= v(i + 1) Then Return p(i + 1) + (mv - v(i + 1)) * (p(i) - p(i + 1)) \ (v(i) - v(i + 1))
        Next
        Return 0
    End Function

    ' ---------- HyperX Cloud II Wireless ----------
    Private Function CloudII(g As HidGeraet, protokoll As StringBuilder, kingston As Boolean) As AkkuStand
        Dim stand = Fragen(g, CloudAnfrage(2, kingston), protokoll, kingston, CloudFilter(2, kingston))
        If stand Is Nothing Then Return Nothing
        Dim laden = Fragen(g, CloudAnfrage(3, kingston), protokoll, kingston, CloudFilter(3, kingston))
        Return CloudAuswerten(stand, laden)
    End Function

    Friend Function CloudAuswerten(stand As Byte(), laden As Byte()) As AkkuStand
        If stand Is Nothing OrElse stand.Length < 8 OrElse stand(7) = 0 OrElse stand(7) > 100 Then Return Nothing
        Return New AkkuStand With {.Name = "Cloud II Wireless", .Prozent = stand(7),
            .Laedt = laden IsNot Nothing AndAlso laden.Length > 4 AndAlso laden(4) = 1}
    End Function

    Private Function CloudFilter(befehl As Byte, kingston As Boolean) As Func(Of Byte(), Boolean)
        Return Function(r) r.Length > 7 AndAlso r(0) = If(kingston, &HB, &H6) AndAlso r(2) = &HBB AndAlso r(3) = befehl
    End Function

    Private Function CloudAnfrage(befehl As Byte, kingston As Boolean) As Byte()
        If Not kingston Then Return New Byte() {&H6, &HFF, &HBB, befehl}
        Return New Byte() {&H6, 0, 2, 0, &H9A, 0, 0, &H68, &H4A, &H8E, &HA, 0, 0, 0, &HBB, befehl}
    End Function

    ' ---------- USB-Grundlagen ----------
    ' Name und Berichtsgrößen nur einmal pro Gerät auslesen: jedes Auslesen ist eine Anfrage an den Funkstick.
    Private ReadOnly gemerkt As New Dictionary(Of String, HidGeraet)(StringComparer.OrdinalIgnoreCase)

    Friend Function Auflisten() As List(Of HidGeraet)
        Dim liste As New List(Of HidGeraet)
        Dim gesehen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim klasse As Guid
        HidD_GetHidGuid(klasse)
        Dim satz = SetupDiGetClassDevsW(klasse, IntPtr.Zero, IntPtr.Zero, &H12)   ' nur angeschlossene
        If satz = New IntPtr(-1) Then Return liste
        Try
            Dim i = 0
            Do
                Dim d As New SP_DEVICE_INTERFACE_DATA
                d.cbSize = Marshal.SizeOf(d)
                If Not SetupDiEnumDeviceInterfaces(satz, IntPtr.Zero, klasse, i, d) Then Exit Do
                i += 1
                Dim laenge = 0
                SetupDiGetDeviceInterfaceDetailW(satz, d, IntPtr.Zero, 0, laenge, IntPtr.Zero)
                If laenge <= 4 Then Continue Do
                Dim p = Marshal.AllocHGlobal(laenge)
                Dim pfad = ""
                Try
                    Marshal.WriteInt32(p, If(IntPtr.Size = 8, 8, 6))
                    If SetupDiGetDeviceInterfaceDetailW(satz, d, p, laenge, laenge, IntPtr.Zero) Then pfad = Marshal.PtrToStringUni(IntPtr.Add(p, 4))
                Finally
                    Marshal.FreeHGlobal(p)
                End Try
                If pfad = "" Then Continue Do
                gesehen.Add(pfad)
                Dim g As HidGeraet = Nothing
                If Not gemerkt.TryGetValue(pfad, g) Then
                    g = Eigenschaften(pfad)
                    gemerkt(pfad) = g   ' auch Nothing merken: gesperrte Geräte nicht ständig neu anfassen
                End If
                If g IsNot Nothing Then liste.Add(g)
            Loop
        Finally
            SetupDiDestroyDeviceInfoList(satz)
        End Try
        For Each weg In gemerkt.Keys.Where(Function(k) Not gesehen.Contains(k)).ToList()
            gemerkt.Remove(weg)   ' abgesteckt: beim nächsten Einstecken neu auslesen
        Next
        Return liste
    End Function

    Private Function Eigenschaften(pfad As String) As HidGeraet
        Using h = CreateFileW(pfad, 0UI, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)
            If h.IsInvalid Then Return Nothing
            Dim a As New HIDD_ATTRIBUTES
            a.Size = Marshal.SizeOf(a)
            If Not HidD_GetAttributes(h, a) Then Return Nothing
            Dim daten As IntPtr
            If Not HidD_GetPreparsedData(h, daten) Then Return Nothing
            Try
                Dim c As New HIDP_CAPS
                HidP_GetCaps(daten, c)
                Dim name(253) As Byte
                Dim produkt = If(HidD_GetProductString(h, name, name.Length), Encoding.Unicode.GetString(name).Split(ChrW(0))(0).Trim(), "")
                Return New HidGeraet With {.Pfad = pfad, .Vid = a.VendorID, .Pid = a.ProductID, .SeitenNr = c.UsagePage, .Usage = c.Usage,
                    .EinLaenge = c.InputReportByteLength, .AusLaenge = c.OutputReportByteLength,
                    .MerkLaenge = c.FeatureReportByteLength, .Produkt = produkt}
            Finally
                HidD_FreePreparsedData(daten)
            End Try
        End Using
    End Function

    ''' <summary>Schickt eine Anfrage und wartet höchstens warten Millisekunden auf die passende Antwort.</summary>
    Friend Function Fragen(g As HidGeraet, anfrage As Byte(), protokoll As StringBuilder, vorher As Boolean, passt As Func(Of Byte(), Boolean), Optional warten As Integer = 1000) As Byte()
        Using h = CreateFileW(g.Pfad, &HC0000000UI, 3, IntPtr.Zero, 3, &H40000000, IntPtr.Zero)
            If h.IsInvalid Then
                protokoll.AppendLine("USB: kein Zugriff, Fehler " & Marshal.GetLastWin32Error())
                Return Nothing
            End If
            If vorher Then
                Dim vor(Math.Max(64, g.EinLaenge) - 1) As Byte
                vor(0) = 6
                HidD_GetInputReport(h, vor, vor.Length)
            End If
            Dim raus(Math.Max(g.AusLaenge, anfrage.Length) - 1) As Byte
            Array.Copy(anfrage, raus, anfrage.Length)
            If Uebertragen(h, raus, True, 500) < 0 Then
                protokoll.AppendLine("USB: Senden fehlgeschlagen")
                Return Nothing
            End If
            Dim uhr = Stopwatch.StartNew()
            While uhr.ElapsedMilliseconds < warten
                Dim rein(g.EinLaenge - 1) As Byte
                Dim n = Uebertragen(h, rein, False, CInt(Math.Max(1, warten - uhr.ElapsedMilliseconds)))
                If n < 0 Then Exit While
                If passt(rein) Then
                    protokoll.AppendLine("USB: " & g.Produkt & " Antwort " & BitConverter.ToString(rein, 0, Math.Min(12, rein.Length)))
                    Return rein
                End If
            End While
            Return Nothing
        End Using
    End Function

    Private Function Uebertragen(h As SafeFileHandle, daten As Byte(), schreiben As Boolean, ms As Integer) As Integer
        Dim puffer = Marshal.AllocHGlobal(daten.Length)
        Dim ov = Marshal.AllocHGlobal(Marshal.SizeOf(GetType(NativeOverlapped)))
        Using ereignis As New ManualResetEvent(False)
            Try
                If schreiben Then Marshal.Copy(daten, 0, puffer, daten.Length)
                Marshal.StructureToPtr(New NativeOverlapped With {.EventHandle = ereignis.SafeWaitHandle.DangerousGetHandle()}, ov, False)
                Dim n = 0
                Dim ok = If(schreiben, WriteFile(h, puffer, daten.Length, n, ov), ReadFile(h, puffer, daten.Length, n, ov))
                If Not ok Then
                    If Marshal.GetLastWin32Error() <> 997 Then Return -1   ' 997 = läuft noch
                    If Not ereignis.WaitOne(ms) Then
                        CancelIoEx(h, ov)
                        GetOverlappedResult(h, ov, n, True)   ' Abbruch abwarten, erst dann Speicher freigeben
                        Return -1
                    End If
                End If
                If Not GetOverlappedResult(h, ov, n, False) Then Return -1
                If Not schreiben Then Marshal.Copy(puffer, daten, 0, daten.Length)
                Return n
            Finally
                Marshal.FreeHGlobal(puffer)
                Marshal.FreeHGlobal(ov)
            End Try
        End Using
    End Function

    ''' <summary>Nächsten Eingabebericht mitlesen, ohne etwas zu senden (Controller melden sich ständig).</summary>
    Friend Function Mitlesen(g As HidGeraet, warten As Integer) As Byte()
        Using h = CreateFileW(g.Pfad, &H80000000UI, 3, IntPtr.Zero, 3, &H40000000, IntPtr.Zero)
            If h.IsInvalid Then Return Nothing
            Dim rein(g.EinLaenge - 1) As Byte
            Return If(Uebertragen(h, rein, False, warten) > 0, rein, Nothing)
        End Using
    End Function
End Module
