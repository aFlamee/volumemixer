Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text.Json
Imports NAudio.CoreAudioApi
Imports NAudio.CoreAudioApi.Interfaces

Friend NotInheritable Class Session
    Public ReadOnly Control As AudioSessionControl
    Public ReadOnly App As Channel
    Public ReadOnly Output As String
    Public ReadOnly Instance As String
    Public ReadOnly Pid As Integer

    Public Sub New(audio As AudioSessionControl, source As Channel, device As String)
        Control = audio
        App = source
        Output = device
        Instance = audio.GetSessionInstanceIdentifier
        Pid = CInt(audio.GetProcessID)
    End Sub

    Public ReadOnly Property Active As Boolean
        Get
            Return Control.State = AudioSessionState.AudioSessionStateActive
        End Get
    End Property
End Class

' Keep a recovery value until Windows acknowledges that the reference level is gone.
Friend NotInheritable Class BoostRecovery
    Private ReadOnly fileName As String
    Private ReadOnly entries As New Dictionary(Of String, Single)

    Public Sub New(folder As String)
        fileName = Path.Combine(folder, "audio-restore.json")
        Try
            If File.Exists(fileName) Then
                entries = If(JsonSerializer.Deserialize(Of Dictionary(Of String, Single))(File.ReadAllText(fileName)), entries)
            End If
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is JsonException
        End Try
    End Sub

    Private Shared Function Key(item As Session) As String
        Return item.Output & "|" & item.App.Id
    End Function

    Public Shared Function IsReference(value As Single) As Boolean
        Return Math.Abs(value - BoostStream.Reference) < 0.00001F
    End Function

    Public Sub Save(items As IEnumerable(Of Session))
        For Each item In items
            entries.TryAdd(Key(item), item.Control.SimpleAudioVolume.Volume)
        Next
        Write()
    End Sub

    Public Sub Restore(item As Session)
        Dim original As Single
        If Not entries.TryGetValue(Key(item), original) Then Return
        Dim volume = item.Control.SimpleAudioVolume
        If IsReference(volume.Volume) Then volume.Volume = Math.Clamp(original, 0.0F, 1.0F)
    End Sub

    Public Sub Clear(items As IEnumerable(Of Session))
        Dim changed = False
        For Each item In items
            If entries.Remove(Key(item)) Then changed = True
        Next
        If Not changed Then Return
        Try
            Write()
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            ' A stale entry is harmless unless the level is exactly the private reference value.
        End Try
    End Sub

    Private Sub Write()
        Directory.CreateDirectory(Path.GetDirectoryName(fileName))
        If entries.Count = 0 Then
            File.Delete(fileName)
            Return
        End If
        File.WriteAllText(fileName & ".tmp", JsonSerializer.Serialize(entries))
        File.Move(fileName & ".tmp", fileName, True)
    End Sub
End Class

Friend NotInheritable Class BoostGroup
    Implements IDisposable

    Private ReadOnly members As Session()
    Private ReadOnly streams As New List(Of BoostStream)
    Private ReadOnly recovery As BoostRecovery
    Private ReadOnly original As New Dictionary(Of String, Single)
    Private ReadOnly outputs As Dictionary(Of Integer, String)
    Private current As Integer

    Public Sub New(sources As Session(), sessions As IEnumerable(Of Session), level As Integer,
                   recovery As BoostRecovery, failed As Action)
        If sources.Length = 0 Then Throw New InvalidOperationException()
        Me.recovery = recovery
        members = sources
        outputs = New ProcessTree().Outputs(sources, sessions)
        If outputs Is Nothing Then Throw New NotSupportedException()
        Try
            For Each output In outputs
                streams.Add(New BoostStream(output.Key, output.Value, failed))
            Next
            recovery.Save(members)
            For Each item In members
                original.Add(item.Instance, item.Control.SimpleAudioVolume.Volume)
            Next
            For Each item In members
                Dim volume = item.Control.SimpleAudioVolume
                volume.Volume = BoostStream.Reference
                If Not BoostRecovery.IsReference(volume.Volume) Then Throw New InvalidOperationException()
            Next
            Me.Level = level
        Catch
            Dispose()
            Throw
        End Try
    End Sub

    Public Property Level As Integer
        Get
            Return current
        End Get
        Set(value As Integer)
            current = Math.Clamp(value, 101, 200)
            For Each stream In streams
                stream.SetLevel(current)
            Next
        End Set
    End Property

    Public Function IsCurrent(sessions As IEnumerable(Of Session), tree As ProcessTree) As Boolean
        Dim active = sessions.Where(Function(s) s.App.Id = members(0).App.Id AndAlso s.Active).ToArray()
        If active.Length <> members.Length OrElse active.Any(
            Function(s) Not original.ContainsKey(s.Instance) OrElse Not BoostRecovery.IsReference(s.Control.SimpleAudioVolume.Volume)) Then Return False
        If tree Is Nothing Then Return True
        Dim nextOutputs = tree.Outputs(active, sessions)
        Return nextOutputs IsNot Nothing AndAlso nextOutputs.Count = outputs.Count AndAlso
            outputs.All(Function(pair) nextOutputs.GetValueOrDefault(pair.Key) = pair.Value)
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        For Each stream In streams
            stream.Dispose()
        Next
        Dim restored = True
        For Each item In members
            If Not original.ContainsKey(item.Instance) Then Continue For
            Try
                Dim volume = item.Control.SimpleAudioVolume
                If BoostRecovery.IsReference(volume.Volume) Then
                    volume.Volume = original(item.Instance)
                    If Math.Abs(volume.Volume - original(item.Instance)) > 0.00001F Then restored = False
                End If
            Catch ex As Exception When TypeOf ex Is COMException OrElse TypeOf ex Is InvalidOperationException OrElse
                                        TypeOf ex Is InvalidComObjectException OrElse TypeOf ex Is UnauthorizedAccessException
                restored = False
            End Try
        Next
        If restored AndAlso original.Count > 0 Then recovery.Clear(members)
    End Sub
End Class
