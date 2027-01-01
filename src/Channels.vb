Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text

Public Class Channel
    Public Const Master As String = "@system"
    Public Const Sounds As String = "@sounds"

    Public ReadOnly Property Id As String
    Public ReadOnly Property Name As String
    Public ReadOnly Property Path As String
    Public ReadOnly Property Volume As Integer
    Public ReadOnly Property Muted As Boolean
    Public ReadOnly Property Maximum As Integer
        Get
            Return If(Id = Master OrElse Id = Sounds, 100, 200)
        End Get
    End Property

    Public Sub New(id As String, name As String, Optional path As String = "",
                   Optional volume As Integer = 0, Optional muted As Boolean = False)
        Me.Id = id
        Me.Name = name
        Me.Path = path
        Me.Volume = Math.Clamp(volume, 0, Maximum)
        Me.Muted = muted
    End Sub

    Public Function WithVolume(level As Integer, mute As Boolean) As Channel
        Return New Channel(Id, Name, Path, level, mute)
    End Function

    Public ReadOnly Property IsTab As Boolean
        Get
            Return Id.StartsWith("tab:", StringComparison.Ordinal)
        End Get
    End Property

    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode)>
    Private Shared Function QueryDosDevice(drive As String, path As StringBuilder, capacity As Integer) As Integer
    End Function

    ' Windows includes the image path even for games that deny access to Process.MainModule.
    Private Shared Function SessionFile(sessionId As String) As String
        Dim start = sessionId.IndexOf("|\Device\", StringComparison.OrdinalIgnoreCase)
        Dim finish = sessionId.LastIndexOf(".exe", StringComparison.OrdinalIgnoreCase) + 4
        If start < 0 OrElse finish <= start Then Return Nothing
        Dim image = sessionId.Substring(start + 1, finish - start - 1)
        Dim buffer As New StringBuilder(512)
        For Each root In Environment.GetLogicalDrives()
            Dim drive = root.TrimEnd("\"c)
            If QueryDosDevice(drive, buffer, buffer.Capacity) = 0 Then Continue For
            Dim prefix = buffer.ToString() & "\"
            If image.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) Then Return root & image.Substring(prefix.Length)
        Next
        Return Nothing
    End Function

    Public Shared Function FromProcess(pid As UInteger, sessionId As String) As Channel
        Dim file = SessionFile(sessionId)
        Dim label = IO.Path.GetFileNameWithoutExtension(file)
        If String.IsNullOrWhiteSpace(label) Then
            Try
                Using appProcess = Process.GetProcessById(CInt(pid))
                    label = appProcess.ProcessName
                    file = appProcess.MainModule?.FileName
                End Using
            Catch ex As Exception When TypeOf ex Is ComponentModel.Win32Exception OrElse
                                        TypeOf ex Is ArgumentException OrElse TypeOf ex Is InvalidOperationException
            End Try
        End If
        If String.IsNullOrWhiteSpace(label) OrElse label.StartsWith("#") Then Return Nothing

        Dim key = label.ToLowerInvariant()
        Dim product As String = Nothing
        If IO.File.Exists(file) Then
            Try
                product = FileVersionInfo.GetVersionInfo(file).ProductName?.Trim()
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            End Try
        End If
        If key = "chrome" AndAlso (String.Equals(product, "Helium", StringComparison.OrdinalIgnoreCase) OrElse
                                   If(file, "").Contains("\Helium\", StringComparison.OrdinalIgnoreCase)) Then key = "helium"
        Select Case key
            Case "helium"
                label = "Helium"
            Case "spotify"
                label = "Spotify"
            Case "discord"
                label = "Discord"
            Case "msedge"
                label = "Microsoft Edge"
            Case "firefox"
                label = "Firefox"
            Case Else
                If Not String.IsNullOrWhiteSpace(product) AndAlso
                   Not {"Electron", "Microsoft® Windows® Operating System", "Chromium", "Unreal Engine"}.Contains(product) Then
                    label = product
                End If
        End Select
        Return New Channel(key, label, If(file, ""))
    End Function
End Class
