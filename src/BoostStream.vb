Imports System.Runtime.InteropServices
Imports System.Threading
Imports NAudio.CoreAudioApi
Imports NAudio.Wave

' WASAPI process loopback is post-fader. Leave only a quiet reference on the original path.
' The isolated source remains at -60 dB. A separate render session supplies the audible signal.
Friend NotInheritable Class BoostStream
    Implements IDisposable

    Public Const Reference As Single = 0.001F
    Private ReadOnly pid As Integer
    Private ReadOnly deviceId As String
    Private ReadOnly stopped As New ManualResetEvent(False)
    Private ReadOnly armed As New ManualResetEvent(False)
    Private ReadOnly initialized As New TaskCompletionSource(Of Boolean)(TaskCreationOptions.RunContinuationsAsynchronously)
    Private ReadOnly thread As New Thread(AddressOf Pump) With {.IsBackground = True, .Name = "Mixer gain"}
    Private ReadOnly failed As Action
    Private gain As Single
    Private disposed As Boolean

    Public Sub New(pid As Integer, deviceId As String, failed As Action)
        If pid <= 0 OrElse pid = Environment.ProcessId Then Throw New InvalidOperationException()
        Me.pid = pid
        Me.deviceId = deviceId
        Me.failed = failed
        thread.SetApartmentState(ApartmentState.MTA)
        thread.Start()
        Try
            initialized.Task.WaitAsync(TimeSpan.FromSeconds(4)).GetAwaiter().GetResult()
        Catch
            Dispose()
            Throw
        End Try
    End Sub

    Public Sub SetLevel(value As Integer)
        Volatile.Write(gain, Math.Clamp(value, 0, 200) / 100.0F / Reference)
        armed.Set()
    End Sub

    Private Sub Pump()
        Try
            Using devices As New MMDeviceEnumerator(), output = devices.GetDevice(deviceId),
                  capture = (New ProcessLoopback()).Activate(pid), render = output.AudioClient,
                  packet As New AutoResetEvent(False)
                Dim format = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2)
                Const loopback = AudioClientStreamFlags.Loopback Or AudioClientStreamFlags.AutoConvertPcm Or AudioClientStreamFlags.EventCallback
                Const playback = AudioClientStreamFlags.AutoConvertPcm Or AudioClientStreamFlags.SrcDefaultQuality Or AudioClientStreamFlags.NoPersist
                capture.Initialize(AudioClientShareMode.Shared, loopback, 300000, 0, format, Guid.Empty)
                capture.SetEventHandle(packet.SafeWaitHandle.DangerousGetHandle())
                render.Initialize(AudioClientShareMode.Shared, playback, 600000, 0, format, Guid.Empty)
                Dim input = capture.AudioCaptureClient
                Dim writer = render.AudioRenderClient
                Dim capacity = render.BufferSize
                If capacity < 480 Then Throw New InvalidOperationException()
                Dim samples(capacity * 2 - 1) As Single
                Dim events As WaitHandle() = {stopped, packet}
                capture.Start()
                initialized.TrySetResult(True)
                If WaitHandle.WaitAny({stopped, armed}) = 0 Then Return
                ' Discard pre-attenuation packets, including the short Windows volume ramp.
                Dim start = Environment.TickCount64 + 70
                Dim playing As Boolean = False
                While WaitHandle.WaitAny(events) = 1
                    While input.GetNextPacketSize() > 0 AndAlso Not stopped.WaitOne(0)
                        Dim frames As Integer
                        Dim flags As AudioClientBufferFlags
                        Dim data = input.GetBuffer(frames, flags)
                        Try
                            If Environment.TickCount64 < start OrElse frames <= 0 OrElse frames > capacity Then Continue While
                            If render.CurrentPadding > capacity - frames Then Continue While
                            Dim silence = data = IntPtr.Zero OrElse (flags And AudioClientBufferFlags.Silent) <> 0
                            If Not silence Then
                                Marshal.Copy(data, samples, 0, frames * 2)
                                silence = Not Amplify(samples, frames * 2, Volatile.Read(gain))
                            End If
                            Dim destination = writer.GetBuffer(frames)
                            If Not silence Then Marshal.Copy(samples, 0, destination, frames * 2)
                            writer.ReleaseBuffer(frames, If(silence, AudioClientBufferFlags.Silent, AudioClientBufferFlags.None))
                            If Not playing Then
                                render.Start()
                                playing = True
                            End If
                        Finally
                            input.ReleaseBuffer(frames)
                        End Try
                    End While
                End While
                capture.Stop()
                If playing Then render.Stop()
            End Using
        Catch ex As Exception
            If Not initialized.TrySetException(ex) AndAlso Not stopped.WaitOne(0) Then failed()
        End Try
    End Sub

    Private Shared Function Amplify(data As Single(), length As Integer, factor As Single) As Boolean
        If factor = 0 Then Return False
        For i = 0 To length - 1
            Dim sample = data(i)
            ' Reject an unattenuated packet if another mixer has changed the reference.
            If Not Single.IsFinite(sample) OrElse Math.Abs(sample) > Reference * 1.15F Then Return False
            Dim scaled = sample * factor
            Dim magnitude = Math.Abs(scaled)
            If magnitude > 0.88F Then
                scaled = MathF.CopySign(0.88F + 0.12F * MathF.Tanh((magnitude - 0.88F) / 0.12F), scaled)
            End If
            data(i) = scaled
        Next
        Return True
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        If disposed Then Return
        disposed = True
        stopped.Set()
        If thread.Join(750) Then
            stopped.Dispose()
            armed.Dispose()
        End If
    End Sub
End Class
