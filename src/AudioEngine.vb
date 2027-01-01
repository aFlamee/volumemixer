Imports System.Runtime.InteropServices
Imports System.Threading
Imports System.Windows.Threading
Imports NAudio.CoreAudioApi
Imports NAudio.CoreAudioApi.Interfaces

' Core Audio delivers notifications on COM threads. Only the MTA dispatcher owns devices and sessions.
Friend NotInheritable Class AudioEngine
    Implements IDisposable, IMMNotificationClient, IAudioSessionEventsHandler

    Private ReadOnly ui As Dispatcher = Dispatcher.CurrentDispatcher
    Private ReadOnly worker As New Thread(AddressOf Run) With {.IsBackground = True, .Name = "Core Audio"}
    Private ReadOnly outputs As New List(Of MMDevice)
    Private ReadOnly sessions As New List(Of Session)
    Private ReadOnly boosts As New Dictionary(Of String, BoostGroup)
    Private ReadOnly recovery As BoostRecovery
    Private devices As MMDeviceEnumerator
    Private master As AudioEndpointVolume
    Private audio As Dispatcher
    Private retry As DispatcherTimer
    Private pending As Integer
    Private closing As Integer
    Private requested As Long
    Private applied As Long
    Private Const Levels As Integer = 1
    Private Const Apps As Integer = 2
    Private Const DevicesChanged As Integer = 4
    Private Const ActiveChanged As Integer = 8

    Public Event Changed(channels As List(Of Channel))
    Public Event BoostUnavailable()

    Public Sub New(Optional recoveryFolder As String = Nothing)
        recovery = New BoostRecovery(If(recoveryFolder, Preferences.Folder))
    End Sub

    Public Sub Start()
        worker.SetApartmentState(ApartmentState.MTA)
        worker.Start()
    End Sub

    Private Sub Run()
        audio = Dispatcher.CurrentDispatcher
        retry = New DispatcherTimer With {.Interval = TimeSpan.FromSeconds(4)}
        AddHandler retry.Tick, Sub()
                                   retry.Stop()
                                   Refresh(DevicesChanged)
                               End Sub
        Try
            If Volatile.Read(closing) <> 0 Then Return
            Refresh(DevicesChanged)
            Dispatcher.Run()
        Finally
            ReleaseDevices()
        End Try
    End Sub

    Private Sub Refresh(what As Integer)
        If Volatile.Read(closing) <> 0 OrElse audio Is Nothing OrElse audio.HasShutdownStarted Then Return
        If Interlocked.Or(pending, what) <> 0 Then Return
        audio.BeginInvoke(Sub()
                              Dim work = Interlocked.Exchange(pending, 0)
                              Try
                                  If (work And DevicesChanged) <> 0 Then
                                      Connect()
                                  ElseIf (work And Apps) <> 0 Then
                                      ReadSessions()
                                  End If
                                  Publish((work And (Apps Or ActiveChanged)) <> 0)
                              Catch ex As Exception When IsAudioError(ex)
                                  StopBoosts()
                                  retry.Start()
                              End Try
                          End Sub, DispatcherPriority.Background)
    End Sub

    Private Shared Function IsAudioError(ex As Exception) As Boolean
        Return TypeOf ex Is COMException OrElse TypeOf ex Is InvalidComObjectException OrElse
               TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is UnauthorizedAccessException OrElse
               TypeOf ex Is ArgumentException OrElse TypeOf ex Is IO.IOException OrElse
               TypeOf ex Is NotSupportedException
    End Function

    Private Sub Connect()
        ReleaseDevices()
        devices = New MMDeviceEnumerator()
        Marshal.ThrowExceptionForHR(devices.RegisterEndpointNotificationCallback(Me))
        Dim defaultId As String = Nothing
        If devices.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) Then
            Using primary = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
                defaultId = primary.ID
            End Using
        End If
        For Each device In devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            Try
                outputs.Add(device)
                If device.ID = defaultId Then
                    master = device.AudioEndpointVolume
                    AddHandler master.OnVolumeNotification, Sub() Refresh(Levels)
                End If
                AddHandler device.AudioSessionManager.OnSessionCreated, Sub() Refresh(Apps)
            Catch ex As Exception When IsAudioError(ex)
                retry.Start()
            End Try
        Next
        ReadSessions()
    End Sub

    Private Sub ReadSessions()
        ' A running boost needs its original control until the volume has been restored.
        Dim previous = sessions.ToList()
        sessions.Clear()
        For Each device In outputs
            Try
                Dim manager = device.AudioSessionManager
                manager.RefreshSessions()
                Dim available = manager.Sessions
                For i = 0 To available.Count - 1
                    Dim control = available(i)
                    Try
                        If control.State = AudioSessionState.AudioSessionStateExpired OrElse
                           control.GetProcessID = Environment.ProcessId Then Continue For
                        Dim instance = control.GetSessionInstanceIdentifier
                        Dim existing = previous.FirstOrDefault(Function(s) s.Instance = instance)
                        If existing IsNot Nothing Then
                            previous.Remove(existing)
                            sessions.Add(existing)
                            Continue For
                        End If
                        Dim app = If(control.IsSystemSoundsSession,
                                     New Channel(Channel.Sounds, "System sounds"),
                                     Channel.FromProcess(control.GetProcessID, control.GetSessionIdentifier))
                        If app Is Nothing OrElse control.SimpleAudioVolume Is Nothing Then Continue For
                        Dim item As New Session(control, app, device.ID)
                        control.RegisterEventClient(Me)
                        sessions.Add(item)
                        control = Nothing
                    Catch ex As Exception When IsAudioError(ex)
                        ' A process can exit between enumeration and registration.
                    Finally
                        Release(control)
                    End Try
                Next
            Catch ex As Exception When IsAudioError(ex)
                retry.Start()
            End Try
        Next
        For Each gone In previous
            EndBoost(gone.App.Id)
            Release(gone.Control)
        Next
        Dim normal = sessions.Where(Function(s) Not boosts.ContainsKey(s.App.Id))
        For Each item In normal
            recovery.Restore(item)
        Next
        recovery.Clear(normal)
    End Sub

    Private Sub Publish(checkTree As Boolean)
        Dim tree = If(checkTree AndAlso boosts.Count > 0, New ProcessTree(), Nothing)
        For Each id In boosts.Keys.ToArray()
            If Not boosts(id).IsCurrent(sessions, tree) Then EndBoost(id)
        Next
        Dim result As New List(Of Channel)
        If master IsNot Nothing Then
            result.Add(New Channel(Channel.Master, "System", "", CInt(master.MasterVolumeLevelScalar * 100), master.Mute))
        End If
        For Each group In sessions.GroupBy(Function(s) s.App.Id)
            Dim sample = group.OrderByDescending(Function(s) s.Active).First()
            If sample.App.Id = Channel.Sounds AndAlso Not sample.Active Then Continue For
            Dim volume = sample.Control.SimpleAudioVolume
            Dim level = If(boosts.ContainsKey(group.Key), boosts(group.Key).Level, CInt(volume.Volume * 100))
            result.Add(sample.App.WithVolume(level, volume.Mute))
        Next
        Dim revision = applied
        ui.BeginInvoke(Sub() Deliver(result, revision))
    End Sub

    Private Sub Deliver(result As List(Of Channel), revision As Long)
        ' A queued snapshot must not undo newer clicks or knob steps already displayed by the UI.
        If revision = Volatile.Read(requested) Then RaiseEvent Changed(result)
    End Sub

    Public Sub SetLevel(id As String, level As Integer?, muted As Boolean?)
        If audio Is Nothing OrElse audio.HasShutdownStarted Then Return
        Dim revision = Interlocked.Increment(requested)
        audio.BeginInvoke(Sub()
                              applied = revision
                              Try
                                  If id = Channel.Master Then
                                      If master Is Nothing Then Return
                                      If level.HasValue Then master.MasterVolumeLevelScalar = Math.Clamp(level.Value, 0, 100) / 100.0F
                                      If muted.HasValue Then master.Mute = muted.Value
                                  Else
                                      If level.HasValue Then
                                          If level.Value > 100 AndAlso id <> Channel.Sounds Then
                                              SetBoost(id, level.Value)
                                          Else
                                              EndBoost(id)
                                          End If
                                      End If
                                      For Each session In sessions
                                          If session.App.Id <> id Then Continue For
                                          Dim volume = session.Control.SimpleAudioVolume
                                          If level.HasValue AndAlso level.Value <= 100 Then volume.Volume = Math.Max(0, level.Value) / 100.0F
                                          If muted.HasValue Then volume.Mute = muted.Value
                                      Next
                                  End If
                                  Refresh(Levels)
                              Catch ex As Exception When IsAudioError(ex)
                                  Refresh(DevicesChanged)
                              End Try
                          End Sub)
    End Sub

    Private Sub SetBoost(id As String, value As Integer)
        If boosts.ContainsKey(id) Then
            boosts(id).Level = value
            Return
        End If
        Dim selected = sessions.Where(Function(s) s.App.Id = id AndAlso s.Active).ToArray()
        Try
            Dim group As BoostGroup = Nothing
            group = New BoostGroup(selected, sessions, value, recovery, Sub() audio.BeginInvoke(Sub() BoostFailed(id, group)))
            boosts.Add(id, group)
        Catch ex As Exception When IsAudioError(ex) OrElse TypeOf ex Is TimeoutException OrElse
                                    TypeOf ex Is InvalidCastException OrElse TypeOf ex Is EntryPointNotFoundException
            BoostFailed(id, Nothing)
        End Try
    End Sub

    Private Sub BoostFailed(id As String, group As BoostGroup)
        If group IsNot Nothing AndAlso (Not boosts.ContainsKey(id) OrElse boosts(id) IsNot group) Then Return
        EndBoost(id)
        Refresh(Levels)
        ui.BeginInvoke(Sub() AnnounceFailure())
    End Sub

    Private Sub AnnounceFailure()
        RaiseEvent BoostUnavailable()
    End Sub

    Private Sub EndBoost(id As String)
        Dim group As BoostGroup = Nothing
        If boosts.Remove(id, group) Then group.Dispose()
    End Sub

    Private Shared Sub Release(item As IDisposable)
        Try
            item?.Dispose()
        Catch ex As Exception When IsAudioError(ex)
            GC.SuppressFinalize(item)
        End Try
    End Sub

    Private Sub StopBoosts()
        For Each id In boosts.Keys.ToArray()
            EndBoost(id)
        Next
    End Sub

    Private Sub ReleaseDevices()
        StopBoosts()
        For Each session In sessions
            Release(session.Control)
        Next
        sessions.Clear()
        master = Nothing
        For Each device In outputs
            Release(device)
        Next
        outputs.Clear()
        If devices IsNot Nothing Then
            Try
                devices.UnregisterEndpointNotificationCallback(Me)
            Catch ex As Exception When IsAudioError(ex)
            End Try
            Release(devices)
            devices = Nothing
        End If
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        If Interlocked.Exchange(closing, 1) <> 0 Then Return
        audio?.BeginInvokeShutdown(DispatcherPriority.Send)
        If worker.IsAlive Then worker.Join()
    End Sub

    Private Sub VolumeChanged(level As Single, muted As Boolean) Implements IAudioSessionEventsHandler.OnVolumeChanged
        Refresh(Levels)
    End Sub

    Private Sub StateChanged(state As AudioSessionState) Implements IAudioSessionEventsHandler.OnStateChanged
        Refresh(If(state = AudioSessionState.AudioSessionStateExpired, Apps, ActiveChanged))
    End Sub

    Private Sub Disconnected(reason As AudioSessionDisconnectReason) Implements IAudioSessionEventsHandler.OnSessionDisconnected
        Refresh(Apps)
    End Sub

    Private Sub DeviceChanged(id As String) Implements IMMNotificationClient.OnDeviceAdded, IMMNotificationClient.OnDeviceRemoved
        Refresh(DevicesChanged)
    End Sub

    Private Sub DeviceStateChanged(id As String, state As DeviceState) Implements IMMNotificationClient.OnDeviceStateChanged
        Refresh(DevicesChanged)
    End Sub

    Private Sub DefaultChanged(flow As DataFlow, role As Role, id As String) Implements IMMNotificationClient.OnDefaultDeviceChanged
        If flow = DataFlow.Render AndAlso role = Role.Multimedia Then Refresh(DevicesChanged)
    End Sub

    Private Sub PropertyChanged(id As String, key As PropertyKey) Implements IMMNotificationClient.OnPropertyValueChanged
    End Sub

    Private Sub MetadataChanged(value As String) Implements IAudioSessionEventsHandler.OnDisplayNameChanged, IAudioSessionEventsHandler.OnIconPathChanged
    End Sub

    Private Sub ChannelChanged(count As UInteger, values As IntPtr, index As UInteger) Implements IAudioSessionEventsHandler.OnChannelVolumeChanged
    End Sub

    Private Sub GroupChanged(ByRef id As Guid) Implements IAudioSessionEventsHandler.OnGroupingParamChanged
    End Sub
End Class
