Imports System
Imports System.Drawing
Imports System.Runtime.InteropServices
Imports System.Text
Imports Microsoft.Win32.SafeHandles

''' <summary>Alle Windows-Aufrufe an einer Stelle.</summary>
Friend Module Native
    ' --- Fenster ---
    Friend Const WS_EX_TRANSPARENT As Integer = &H20
    Friend Const WS_EX_TOPMOST As Integer = &H8
    Friend Const WS_EX_TOOLWINDOW As Integer = &H80
    Friend Const WS_EX_LAYERED As Integer = &H80000
    Friend Const WS_EX_NOACTIVATE As Integer = &H8000000
    Friend Const GWL_EXSTYLE As Integer = -20

    <StructLayout(LayoutKind.Sequential)>
    Friend Structure PUNKT
        Public X, Y As Integer
        Public Sub New(px As Integer, py As Integer)
            X = px : Y = py
        End Sub
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Friend Structure RECHTECK
        Public Left, Top, Right, Bottom As Integer
    End Structure

    <StructLayout(LayoutKind.Sequential, Pack:=1)>
    Friend Structure BLENDFUNCTION
        Public BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat As Byte
    End Structure

    <DllImport("user32.dll", SetLastError:=True)>
    Friend Function UpdateLayeredWindow(hwnd As IntPtr, hdcDst As IntPtr, ByRef pptDst As PUNKT, ByRef psize As PUNKT,
        hdcSrc As IntPtr, ByRef pptSrc As PUNKT, crKey As Integer, ByRef blend As BLENDFUNCTION, flags As Integer) As Boolean
    End Function
    <DllImport("user32.dll")> Friend Function GetDC(hwnd As IntPtr) As IntPtr
    End Function
    <DllImport("user32.dll")> Friend Function ReleaseDC(hwnd As IntPtr, dc As IntPtr) As Integer
    End Function
    <DllImport("gdi32.dll")> Friend Function CreateCompatibleDC(dc As IntPtr) As IntPtr
    End Function
    <DllImport("gdi32.dll")> Friend Function DeleteDC(dc As IntPtr) As Boolean
    End Function
    <DllImport("gdi32.dll")> Friend Function SelectObject(dc As IntPtr, obj As IntPtr) As IntPtr
    End Function
    <DllImport("gdi32.dll")> Friend Function DeleteObject(obj As IntPtr) As Boolean
    End Function
    <DllImport("user32.dll")> Friend Function SetWindowPos(hwnd As IntPtr, after As IntPtr, x As Integer, y As Integer, cx As Integer, cy As Integer, flags As UInteger) As Boolean
    End Function
    <DllImport("user32.dll", EntryPoint:="GetWindowLongW")> Friend Function GetWindowLong(hwnd As IntPtr, index As Integer) As Integer
    End Function
    <DllImport("user32.dll", EntryPoint:="SetWindowLongW")> Friend Function SetWindowLong(hwnd As IntPtr, index As Integer, wert As Integer) As Integer
    End Function
    <DllImport("user32.dll")> Friend Function GetForegroundWindow() As IntPtr
    End Function
    <DllImport("user32.dll")> Friend Function GetWindowRect(hwnd As IntPtr, ByRef r As RECHTECK) As Boolean
    End Function
    <DllImport("user32.dll", CharSet:=CharSet.Unicode)> Friend Function GetClassName(hwnd As IntPtr, sb As StringBuilder, max As Integer) As Integer
    End Function
    <DllImport("user32.dll")> Friend Function DestroyIcon(h As IntPtr) As Boolean
    End Function

    ' --- HID (USB-Geräte) ---
    <StructLayout(LayoutKind.Sequential)>
    Friend Structure SP_DEVICE_INTERFACE_DATA
        Public cbSize As Integer
        Public InterfaceClassGuid As Guid
        Public Flags As Integer
        Public Reserved As IntPtr
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Friend Structure HIDD_ATTRIBUTES
        Public Size As Integer
        Public VendorID, ProductID, VersionNumber As UShort
    End Structure

    <StructLayout(LayoutKind.Sequential)>
    Friend Structure HIDP_CAPS
        Public Usage, UsagePage As UShort
        Public InputReportByteLength, OutputReportByteLength, FeatureReportByteLength As UShort
        <MarshalAs(UnmanagedType.ByValArray, SizeConst:=17)> Public Reserved As UShort()
        <MarshalAs(UnmanagedType.ByValArray, SizeConst:=10)> Public Zaehler As UShort()
    End Structure

    <DllImport("hid.dll")> Friend Sub HidD_GetHidGuid(ByRef g As Guid)
    End Sub
    <DllImport("hid.dll")> Friend Function HidD_GetAttributes(h As SafeFileHandle, ByRef a As HIDD_ATTRIBUTES) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function
    <DllImport("hid.dll")> Friend Function HidD_GetPreparsedData(h As SafeFileHandle, ByRef p As IntPtr) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function
    <DllImport("hid.dll")> Friend Function HidD_FreePreparsedData(p As IntPtr) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function
    <DllImport("hid.dll")> Friend Function HidP_GetCaps(p As IntPtr, ByRef c As HIDP_CAPS) As Integer
    End Function
    <DllImport("hid.dll")> Friend Function HidD_GetInputReport(h As SafeFileHandle, buf As Byte(), len As Integer) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function
    <DllImport("setupapi.dll", CharSet:=CharSet.Unicode)> Friend Function SetupDiGetClassDevsW(ByRef g As Guid, enumerator As IntPtr, hwnd As IntPtr, flags As Integer) As IntPtr
    End Function
    <DllImport("setupapi.dll")> Friend Function SetupDiEnumDeviceInterfaces(hset As IntPtr, info As IntPtr, ByRef g As Guid, index As Integer, ByRef d As SP_DEVICE_INTERFACE_DATA) As Boolean
    End Function
    <DllImport("setupapi.dll", CharSet:=CharSet.Unicode)> Friend Function SetupDiGetDeviceInterfaceDetailW(hset As IntPtr, ByRef d As SP_DEVICE_INTERFACE_DATA, detail As IntPtr, size As Integer, ByRef needed As Integer, info As IntPtr) As Boolean
    End Function
    <DllImport("setupapi.dll")> Friend Function SetupDiDestroyDeviceInfoList(hset As IntPtr) As Boolean
    End Function
    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode, SetLastError:=True)> Friend Function CreateFileW(name As String, access As UInteger, share As Integer, sec As IntPtr, disp As Integer, flags As Integer, template As IntPtr) As SafeFileHandle
    End Function
    <DllImport("kernel32.dll", SetLastError:=True)> Friend Function WriteFile(h As SafeFileHandle, buf As IntPtr, len As Integer, ByRef done As Integer, ov As IntPtr) As Boolean
    End Function
    <DllImport("kernel32.dll", SetLastError:=True)> Friend Function ReadFile(h As SafeFileHandle, buf As IntPtr, len As Integer, ByRef done As Integer, ov As IntPtr) As Boolean
    End Function
    <DllImport("kernel32.dll", SetLastError:=True)> Friend Function GetOverlappedResult(h As SafeFileHandle, ov As IntPtr, ByRef done As Integer, wait As Boolean) As Boolean
    End Function
    <DllImport("kernel32.dll")> Friend Function CancelIoEx(h As SafeFileHandle, ov As IntPtr) As Boolean
    End Function
    <DllImport("hid.dll")> Friend Function HidD_SetFeature(h As SafeFileHandle, buf As Byte(), len As Integer) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function
    <DllImport("hid.dll")> Friend Function HidD_GetFeature(h As SafeFileHandle, buf As Byte(), len As Integer) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function
    <DllImport("hid.dll")> Friend Function HidD_GetProductString(h As SafeFileHandle, buf As Byte(), len As Integer) As <MarshalAs(UnmanagedType.U1)> Boolean
    End Function

    ' --- Bluetooth-Geräte über die Geräteverwaltung ---
    <StructLayout(LayoutKind.Sequential)>
    Friend Structure SP_DEVINFO_DATA
        Public cbSize As Integer
        Public ClassGuid As Guid
        Public DevInst As Integer
        Public Reserved As IntPtr
    End Structure
    <StructLayout(LayoutKind.Sequential)>
    Friend Structure DEVPROPKEY
        Public fmtid As Guid
        Public pid As Integer
        Public Sub New(g As String, p As Integer)
            fmtid = New Guid(g) : pid = p
        End Sub
    End Structure
    <DllImport("setupapi.dll", CharSet:=CharSet.Unicode, EntryPoint:="SetupDiGetClassDevsW")> Friend Function SetupDiGetClassDevsAlle(g As IntPtr, enumerator As String, hwnd As IntPtr, flags As Integer) As IntPtr
    End Function
    <DllImport("setupapi.dll")> Friend Function SetupDiEnumDeviceInfo(hset As IntPtr, index As Integer, ByRef d As SP_DEVINFO_DATA) As Boolean
    End Function
    <DllImport("setupapi.dll", CharSet:=CharSet.Unicode)> Friend Function SetupDiGetDeviceInstanceIdW(hset As IntPtr, ByRef d As SP_DEVINFO_DATA, sb As StringBuilder, size As Integer, ByRef needed As Integer) As Boolean
    End Function
    <DllImport("setupapi.dll", CharSet:=CharSet.Unicode)> Friend Function SetupDiGetDevicePropertyW(hset As IntPtr, ByRef d As SP_DEVINFO_DATA, ByRef key As DEVPROPKEY, ByRef typ As Integer, buf As Byte(), size As Integer, ByRef needed As Integer, flags As Integer) As Boolean
    End Function

    ' --- Xbox-Controller ---
    <StructLayout(LayoutKind.Sequential)>
    Friend Structure XINPUT_BATTERY
        Public Typ, Stufe As Byte
    End Structure
    <DllImport("xinput1_4.dll")> Friend Function XInputGetBatteryInformation(nr As Integer, devType As Byte, ByRef b As XINPUT_BATTERY) As Integer
    End Function

    ' --- Tastenkürzel ---
    <DllImport("user32.dll")> Friend Function RegisterHotKey(hwnd As IntPtr, id As Integer, modi As Integer, taste As Integer) As Boolean
    End Function
    <DllImport("user32.dll")> Friend Function UnregisterHotKey(hwnd As IntPtr, id As Integer) As Boolean
    End Function

    ' --- Corsair iCUE (nur wenn der Nutzer die DLL selbst dazulegt) ---
    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode, SetLastError:=True)> Friend Function LoadLibraryW(pfad As String) As IntPtr
    End Function
    <DllImport("kernel32.dll", CharSet:=CharSet.Ansi)> Friend Function GetProcAddress(h As IntPtr, name As String) As IntPtr
    End Function
End Module
