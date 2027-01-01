Imports System.Runtime.InteropServices
Imports System.Windows.Threading
Imports NAudio.CoreAudioApi
Imports NAudio.Wave

' A 20 Hz reference at -114 dBFS, below the resolution of 16-bit playback.
Friend Class Signal
    Implements ISampleProvider

    Public ReadOnly Property WaveFormat As WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2) Implements ISampleProvider.WaveFormat
    Private phase As Integer

    Public Function Read(samples As Single(), offset As Integer, count As Integer) As Integer Implements ISampleProvider.Read
        For pos = offset To offset + count - 1 Step 2
            samples(pos) = CSng(Math.Sin(phase * 2 * Math.PI / 2400) * 0.000002)
            samples(pos + 1) = samples(pos)
            phase = (phase + 1) Mod 2400
        Next
        Return count
    End Function

    Public Shared Sub Play()
        Using player As New WasapiOut(AudioClientShareMode.Shared, 40)
            player.Init(New Signal())
            player.Play()
            Console.ReadLine()
            player.Stop()
        End Using
    End Sub

    Public Shared Function Peak(client As AudioClient) As Double
        Dim input = client.AudioCaptureClient
        Dim peakValue As Single = 0
        Dim watch = Stopwatch.StartNew()
        While watch.ElapsedMilliseconds < 420
            While input.GetNextPacketSize() > 0
                Dim count As Integer
                Dim flags As AudioClientBufferFlags
                Dim data = input.GetBuffer(count, flags)
                Try
                    If watch.ElapsedMilliseconds < 200 OrElse data = IntPtr.Zero OrElse
                       (flags And AudioClientBufferFlags.Silent) <> 0 Then Continue While
                    Dim samples(count * 2 - 1) As Single
                    Marshal.Copy(data, samples, 0, samples.Length)
                    For Each sample In samples
                        peakValue = Math.Max(peakValue, Math.Abs(sample))
                    Next
                Finally
                    input.ReleaseBuffer(count)
                End Try
            End While
            Dispatcher.CurrentDispatcher.Invoke(Sub() Threading.Thread.Sleep(3), DispatcherPriority.Background)
        End While
        Return peakValue
    End Function
End Class
