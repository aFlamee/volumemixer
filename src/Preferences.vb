Imports System.IO
Imports System.Text.Json
Imports System.Windows.Input
Imports Microsoft.Win32

Public Class Binding
    Public Property Id As String
    Public Property Name As String
    Public Property KeyCode As Integer
    Public Property Modifiers As ModifierKeys

    Public ReadOnly Property Caption As String
        Get
            If KeyCode >= &H7C AndAlso KeyCode <= &H7F AndAlso Modifiers = ModifierKeys.None Then
                Return {"○", "△", "□", "×"}(KeyCode - &H7C)
            End If
            Return Shortcut
        End Get
    End Property

    Public Function Shortcut(Optional controlKey As String = "Ctrl") As String
        Dim parts As New List(Of String)
        If Modifiers.HasFlag(ModifierKeys.Control) Then parts.Add(controlKey)
        If Modifiers.HasFlag(ModifierKeys.Alt) Then parts.Add("Alt")
        If Modifiers.HasFlag(ModifierKeys.Shift) Then parts.Add("Shift")
        If Modifiers.HasFlag(ModifierKeys.Windows) Then parts.Add("Win")
        Dim key = KeyInterop.KeyFromVirtualKey(KeyCode)
        Dim keyName = (New KeyConverter).ConvertToInvariantString(key)
        parts.Add(If(keyName, key.ToString()))
        Return String.Join("+", parts)
    End Function

    Public Shared Function CanAssign(code As Integer, modifiers As ModifierKeys) As Boolean
        If code < 1 OrElse code > 254 OrElse CInt(modifiers) < 0 OrElse CInt(modifiers) > 15 Then Return False
        Select Case code
            Case 1 To 6, 8, 9, 13, 16 To 18, 27, 46, 91, 92, 123, 160 To 165, 173 To 175
                Return False
        End Select
        If (modifiers And (ModifierKeys.Alt Or ModifierKeys.Control Or ModifierKeys.Windows)) <> 0 Then Return True
        Return (code >= 112 AndAlso code <= 135) OrElse (code >= 166 AndAlso code <= 183) OrElse
               code = 19 OrElse code = 145
    End Function
End Class

Public Class Preferences
    Public Shared ReadOnly Folder As String = IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Volumemixer")
    Private Shared ReadOnly FileName As String = Path.Combine(Folder, "settings.json")
    Private Const RunKey As String = "Software\Microsoft\Windows\CurrentVersion\Run"
    Private Const RunName As String = "Volumemixer"

    Public Property WindowLeft As Double?
    Public Property WindowTop As Double?
    Public Property Language As String = "en"
    Public Property StepSize As Integer = 2
    Public Property AppOrder As New List(Of String)
    Public Property Bindings As New List(Of Binding) From {
        New Binding With {.Id = "spotify", .Name = "Spotify", .KeyCode = &H7C},
        New Binding With {.Id = "discord", .Name = "Discord", .KeyCode = &H7D},
        New Binding With {.Id = "helium", .Name = "Helium", .KeyCode = &H7E},
        New Binding With {.Id = Channel.Master, .Name = "System", .KeyCode = &H7F}
    }

    Public Shared Function Load() As Preferences
        Try
            If File.Exists(FileName) Then
                Dim prefs = JsonSerializer.Deserialize(Of Preferences)(File.ReadAllText(FileName))
                If prefs?.Bindings IsNot Nothing Then
                    Dim seen As New HashSet(Of String)
                    prefs.Bindings = prefs.Bindings.Where(
                        Function(b) b IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(b.Id) AndAlso
                            Not String.IsNullOrWhiteSpace(b.Name) AndAlso Binding.CanAssign(b.KeyCode, b.Modifiers) AndAlso
                            seen.Add(b.Id)).ToList()
                    prefs.StepSize = Math.Clamp(prefs.StepSize, 1, 10)
                    If prefs.AppOrder Is Nothing Then prefs.AppOrder = New List(Of String)()
                    If prefs.Language <> "de" Then prefs.Language = "en"
                    Return prefs
                End If
            End If
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is JsonException OrElse
                                    TypeOf ex Is UnauthorizedAccessException
        End Try
        Return New Preferences()
    End Function

    Public Function Save() As Boolean
        Try
            Directory.CreateDirectory(Folder)
            Dim temp = FileName & ".tmp"
            File.WriteAllText(temp, JsonSerializer.Serialize(Me, New JsonSerializerOptions With {
                .IgnoreReadOnlyProperties = True, .WriteIndented = True}))
            File.Move(temp, FileName, True)
            Return True
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            Return False
        End Try
    End Function

    Public Shared Property StartWithWindows As Boolean
        Get
            Using key = Registry.CurrentUser.OpenSubKey(RunKey)
                Return key?.GetValue(RunName) IsNot Nothing
            End Using
        End Get
        Set(value As Boolean)
            Using key = Registry.CurrentUser.CreateSubKey(RunKey)
                If value Then
                    key.SetValue(RunName, $"""{Environment.ProcessPath}"" --tray")
                Else
                    key.DeleteValue(RunName, False)
                End If
            End Using
        End Set
    End Property
End Class
