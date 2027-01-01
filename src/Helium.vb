Imports System.IO
Imports System.IO.Pipes
Imports System.Text.Json
Imports System.Threading
Imports System.Windows.Threading
Imports Microsoft.Win32

Friend NotInheritable Class Helium
    Implements IDisposable

    Private Const Host As String = "app.volumemixer.helium"
    Private Const HostKey As String = "Software\Chromium\NativeMessagingHosts\" & Host
    Public Const Origin As String = "chrome-extension://jhjjpfgmikloedcikpcdkddoneihibba/"
    Private Shared ReadOnly PipeName As String = Host & "." & Process.GetCurrentProcess().SessionId
    Private ReadOnly ui As Dispatcher = Dispatcher.CurrentDispatcher
    Private ReadOnly cancel As New CancellationTokenSource()
    Private ReadOnly writeLock As New SemaphoreSlim(1)
    Private ReadOnly waiting As New Dictionary(Of Integer, (Revision As Long, Intended As Channel))
    Private revision As Long
    Private current As NamedPipeServerStream
    Private server As Task

    Public Event Changed(tabs As List(Of Channel), connected As Boolean)
    Public Event BoostUnavailable()

    Public Shared ReadOnly Property Registered As Boolean
        Get
            Using key = Registry.CurrentUser.OpenSubKey(HostKey)
                Return key?.GetValue("") IsNot Nothing
            End Using
        End Get
    End Property

    Public Shared Function Install() As String
        Dim folder = Path.Combine(Preferences.Folder, "Helium")
        For Each file In {"manifest.json", "media.js", "worker.js", "icon.png",
                          "_locales\en\messages.json", "_locales\de\messages.json"}
            Dim destination = Path.Combine(folder, file)
            Directory.CreateDirectory(Path.GetDirectoryName(destination))
            Using embedded = GetType(Helium).Assembly.GetManifestResourceStream("Helium." & file)
                If embedded Is Nothing Then Throw New FileNotFoundException(file)
                Using output = IO.File.Create(destination)
                    embedded.CopyTo(output)
                End Using
            End Using
        Next
        Dim manifest = Path.Combine(Preferences.Folder, "helium-host.json")
        Dim settings = New With {
            .name = Host, .description = "Mixer for Helium", .type = "stdio",
            .path = Environment.ProcessPath, .allowed_origins = {Origin}}
        File.WriteAllText(manifest, JsonSerializer.Serialize(settings))
        Using key = Registry.CurrentUser.CreateSubKey(HostKey)
            key.SetValue("", manifest)
        End Using
        Return folder
    End Function

    ' Helium starts a separate instance with redirected standard handles. It does not create a window.
    Public Shared Async Function ForwardAsync() As Task
        Try
            Using client As New NamedPipeClientStream(".", PipeName, PipeDirection.InOut,
                                                       PipeOptions.Asynchronous Or PipeOptions.CurrentUserOnly)
                Await client.ConnectAsync(750).ConfigureAwait(False)
                Dim input = Console.OpenStandardInput()
                Dim output = Console.OpenStandardOutput()
                Await Task.WhenAny(input.CopyToAsync(client), client.CopyToAsync(output)).ConfigureAwait(False)
            End Using
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is TimeoutException OrElse
                                    TypeOf ex Is UnauthorizedAccessException
            ' No mixer is running or the browser disconnected.
        End Try
    End Function

    Public Sub Start()
        If server Is Nothing OrElse server.IsCompleted Then server = Task.Run(AddressOf Serve)
    End Sub

    Private Async Function Serve() As Task
        While Not cancel.IsCancellationRequested
            Try
                Using pipe As New NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                                                        PipeOptions.Asynchronous Or PipeOptions.CurrentUserOnly)
                    Await pipe.WaitForConnectionAsync(cancel.Token)
                    Await WriteFrame(pipe, JsonSerializer.SerializeToUtf8Bytes(New With {.ready = True}))
                    current = pipe
                    Dim header(3) As Byte
                    While pipe.IsConnected AndAlso Not cancel.IsCancellationRequested
                        Await pipe.ReadExactlyAsync(header.AsMemory(), cancel.Token)
                        Dim length = BitConverter.ToInt32(header)
                        If length < 2 OrElse length > 262144 Then Exit While
                        Dim payload(length - 1) As Byte
                        Await pipe.ReadExactlyAsync(payload.AsMemory(), cancel.Token)
                        Dim snapshot = JsonSerializer.Deserialize(Of Snapshot)(payload)
                        If snapshot?.tabs Is Nothing Then Exit While
                        Report(snapshot.tabs, True)
                    End While
                End Using
            Catch ex As OperationCanceledException
                Exit While
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is JsonException OrElse
                                        TypeOf ex Is UnauthorizedAccessException
                If current Is Nothing Then Exit While
            Finally
                current = Nothing
                If Not cancel.IsCancellationRequested Then Report(Array.Empty(Of TabInfo)(), False)
            End Try
        End While
    End Function

    Private Shared Function CleanTitle(title As String) As String
        If String.IsNullOrWhiteSpace(title) Then Return "Helium"
        Return title.Substring(0, Math.Min(140, title.Length)).ReplaceLineEndings(" ").Trim()
    End Function

    Private Sub Report(items As TabInfo(), connected As Boolean)
        ui.BeginInvoke(Sub() Notify(items, connected))
    End Sub

    Private Sub Notify(items As TabInfo(), connected As Boolean)
        Dim channels As New List(Of Channel)
        Dim live As New HashSet(Of Integer)
        For Each item As TabInfo In items
            If item Is Nothing OrElse item.id <= 0 OrElse Not live.Add(item.id) Then Continue For
            ' Keep the newest knob position until the browser has applied that specific command.
            If waiting.ContainsKey(item.id) AndAlso item.revision < waiting(item.id).Revision Then
                channels.Add(waiting(item.id).Intended)
            Else
                If waiting.Remove(item.id) AndAlso item.unavailable Then RaiseEvent BoostUnavailable()
                channels.Add(New Channel("tab:" & item.id, CleanTitle(item.title), "", item.volume, item.muted))
            End If
            If channels.Count = 128 Then Exit For
        Next
        For Each gone In waiting.Keys.Except(live).ToList()
            waiting.Remove(gone)
        Next
        RaiseEvent Changed(channels, connected)
    End Sub

    Public Async Sub Adjust(app As Channel, volume As Integer?, muted As Boolean?)
        Dim pipe = current
        If pipe Is Nothing Then Return
        revision += 1
        Dim id = Integer.Parse(app.Id.Substring(4))
        waiting(id) = (revision, app)
        Dim command = New With {.id = id, .volume = volume, .muted = muted, .revision = revision}
        Await writeLock.WaitAsync()
        Try
            If pipe Is current Then Await WriteFrame(pipe, JsonSerializer.SerializeToUtf8Bytes(command))
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is InvalidOperationException OrElse
                                    TypeOf ex Is OperationCanceledException
        Finally
            writeLock.Release()
        End Try
    End Sub

    Private Async Function WriteFrame(pipe As Stream, payload As Byte()) As Task
        Dim packet(payload.Length + 3) As Byte
        BitConverter.GetBytes(payload.Length).CopyTo(packet, 0)
        payload.CopyTo(packet, 4)
        Await pipe.WriteAsync(packet.AsMemory(), cancel.Token)
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        cancel.Cancel()
    End Sub

    Private Class Snapshot
        Public Property tabs As TabInfo()
    End Class

    Private Class TabInfo
        Public Property id As Integer
        Public Property revision As Long
        Public Property unavailable As Boolean
        Public Property title As String
        Public Property volume As Integer
        Public Property muted As Boolean
    End Class
End Class
