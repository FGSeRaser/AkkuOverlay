Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Net
Imports System.Security.Cryptography
Imports System.Web.Script.Serialization
Imports System.Windows.Forms

''' <summary>Sucht neue Versionen in den GitHub-Releases und installiert sie.</summary>
Friend Module Aktualisierung
    Private Const ABFRAGE_URL As String = "https://api.github.com/repos/FGSeRaser/AkkuOverlay/releases/latest"
    Private Const PAKET As String = "Akku-Overlay.zip"
    Private Const ALT As String = ".alt"

    Friend Class Fund
        Public Version As Version
        Public Adresse, Pruefsumme As String
    End Class

    Friend ReadOnly Property Hier As Version
        Get
            Return New Version(Application.ProductVersion)
        End Get
    End Property

    ''' <summary>Neuere Version oder Nothing. Läuft im Hintergrund, wirft bei Netzfehlern.</summary>
    Friend Function Suchen() As Fund
        ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol Or SecurityProtocolType.Tls12
        Using w = Netz()
            Dim f = Lesen(w.DownloadString(ABFRAGE_URL))
            Return If(f IsNot Nothing AndAlso f.Version > Hier, f, Nothing)
        End Using
    End Function

    Friend Function Lesen(json As String) As Fund
        Dim d = TryCast(New JavaScriptSerializer().DeserializeObject(json), Dictionary(Of String, Object))
        Dim v As Version = Nothing
        If d Is Nothing OrElse Not d.ContainsKey("tag_name") OrElse Not Version.TryParse(d("tag_name").ToString().TrimStart("v"c), v) Then Return Nothing
        For Each a In TryCast(d("assets"), Object()).OfType(Of Dictionary(Of String, Object))()
            Dim summe As Object = Nothing
            If a("name").ToString() <> PAKET OrElse Not a.TryGetValue("digest", summe) OrElse summe Is Nothing Then Continue For
            Dim adresse = a("browser_download_url").ToString()
            If Not adresse.StartsWith("https://github.com/FGSeRaser/AkkuOverlay/", StringComparison.OrdinalIgnoreCase) Then Continue For
            Return New Fund With {.Version = New Version(v.Major, v.Minor, Math.Max(0, v.Build), 0), .Adresse = adresse, .Pruefsumme = summe.ToString().Replace("sha256:", "")}
        Next
        Return Nothing
    End Function

    ''' <summary>Lädt, prüft und tauscht die Dateien. Danach muss das Programm neu starten.</summary>
    Friend Sub Installieren(f As Fund)
        Dim daten As Byte()
        Using w = Netz()
            daten = w.DownloadData(f.Adresse)
        End Using
        Einspielen(daten, f.Pruefsumme, Application.StartupPath)
    End Sub

    Friend Sub Einspielen(daten As Byte(), pruefsumme As String, ordner As String)
        Using sha = SHA256.Create()
            Dim ist = BitConverter.ToString(sha.ComputeHash(daten)).Replace("-", "")
            If Not ist.Equals(pruefsumme, StringComparison.OrdinalIgnoreCase) Then Throw New InvalidDataException("SHA-256")
        End Using
        Dim wurzel = Path.GetFullPath(ordner).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        Dim getauscht As New List(Of String), angelegt As New List(Of String)
        Try
            Using z As New ZipArchive(New MemoryStream(daten))
                For Each e In z.Entries.Where(Function(x) x.Name <> "")
                    Dim teil = e.FullName.Replace("\"c, "/"c)
                    Dim ziel = Path.GetFullPath(Path.Combine(wurzel, teil.Substring(teil.IndexOf("/"c) + 1).Replace("/"c, Path.DirectorySeparatorChar)))
                    If Not ziel.StartsWith(wurzel, StringComparison.OrdinalIgnoreCase) Then Throw New InvalidDataException(e.FullName)
                    Directory.CreateDirectory(Path.GetDirectoryName(ziel))
                    If File.Exists(ziel) Then
                        ' Laufende Programme lassen sich nicht überschreiben, aber umbenennen
                        File.Delete(ziel & ALT)
                        File.Move(ziel, ziel & ALT)
                        getauscht.Add(ziel)
                    Else
                        angelegt.Add(ziel)
                    End If
                    Using von = e.Open(), nach = File.Create(ziel)
                        von.CopyTo(nach)
                    End Using
                Next
            End Using
        Catch
            ' Alles zurück, damit nie eine halbe Version liegen bleibt
            For Each d In getauscht
                File.Delete(d)
                File.Move(d & ALT, d)
            Next
            For Each d In angelegt
                File.Delete(d)
            Next
            Throw
        End Try
    End Sub

    ''' <summary>Alte Dateien vom letzten Update wegräumen.</summary>
    Friend Sub Aufraeumen()
        For Each ordner In {Application.StartupPath, Path.Combine(Application.StartupPath, "tools")}
            If Not Directory.Exists(ordner) Then Continue For
            For Each d In {"AkkuOverlay.exe", "README.md", "README.de.md", "headsetcontrol.exe", "HeadsetControl-LICENSE.txt", "HeadsetControl-QUELLE.txt"}
                Try
                    File.Delete(Path.Combine(ordner, d & ALT))
                Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                    ' noch in Benutzung: beim nächsten Start
                End Try
            Next
        Next
    End Sub

    Private Function Netz() As WebClient
        Dim w As New WebClient()
        w.Headers.Add("User-Agent", "AkkuOverlay/" & Application.ProductVersion)
        Return w
    End Function
End Module
