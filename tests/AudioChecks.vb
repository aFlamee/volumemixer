Imports System.IO
Imports System.Text.Json
Imports System.Windows.Input
Imports System.Windows.Threading
Imports NAudio.CoreAudioApi
Imports NAudio.Wave
Imports Wpf = System.Windows

Module AudioChecks
    Private last As New List(Of Channel)
    Private ReadOnly self As String = Process.GetCurrentProcess().ProcessName.ToLowerInvariant()

    <MTAThread>
    Public Sub Main(args As String())
        Try
            RunChecks(args)
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub

    Private Sub RunChecks(args As String())
        If args.Contains("--signal") Then
            Signal.Play()
            Return
        End If
        Check(Not Binding.CanAssign(&H41, ModifierKeys.None), "Unmodified letters must stay available")
        Check(Binding.CanAssign(&H41, ModifierKeys.Control Or ModifierKeys.Shift), "Modified shortcut")
        Check(Not Binding.CanAssign(&HAF, ModifierKeys.None), "Reserve volume up for the knob")
        Dim keys = New Preferences().Bindings
        Check(keys.Select(Function(b) b.KeyCode).SequenceEqual({124, 125, 126, 127}), "F13 to F16")
        Check(keys.Select(Function(b) b.Caption).SequenceEqual({"○", "△", "□", "×"}), "Keychron symbols")
        CheckLanguage()
        CheckLogoPosition()
        CheckAppOrder()
        CheckSlider()
        If args.Contains("--no-audio") Then Return
        Dim folder = Directory.CreateTempSubdirectory("Mixer-Checks-")
        Try
            CheckPlayback(folder.FullName)
        Finally
            If Not folder.EnumerateFileSystemInfos().Any() Then folder.Delete()
        End Try
    End Sub

    Private Sub CheckLanguage()
        Dim prefs = JsonSerializer.Deserialize(Of Preferences)("{""StepSize"":5}")
        Dim english As New UiText(prefs.Language)
        Check(prefs.Language = "en" AndAlso english.Settings = "Settings", "Older settings default to English")
        prefs.Language = "de"
        Dim saved = JsonSerializer.Serialize(prefs, New JsonSerializerOptions With {.IgnoreReadOnlyProperties = True})
        Dim restored = JsonSerializer.Deserialize(Of Preferences)(saved)
        Dim german As New UiText(restored.Language)
        Check(german.Settings = "Einstellungen" AndAlso restored.StepSize = 5, "German and step size survive reload")
        Check(english.DisplayName(Channel.Sounds, "Systemtöne") = "System sounds" AndAlso
              german.DisplayName("tab:8", "System sounds") = "System sounds", "Translate system sounds by ID only")
    End Sub

    Private Sub CheckLogoPosition()
        Dim work As New Wpf.Rect(-1920, 0, 1920, 1040)
        Dim anchor As New Wpf.Point(-100, 940)
        Dim panel = MainWindow.WindowPosition(work, New Wpf.Size(406, 423), anchor)
        Check(panel = New Wpf.Point(-408, 615), "The expanded mixer fits above the taskbar on the logo's monitor")
        Dim logo = MainWindow.WindowPosition(work, New Wpf.Size(88, 88), anchor)
        Check(logo = anchor, "Collapsing returns the logo to its drop position")
    End Sub

    Private Sub CheckAppOrder()
        Dim saved As New List(Of String) From {"spotify", "discord", "helium"}
        Dim visible As New List(Of String) From {"spotify", "helium", "steam"}
        Dim moved = MainWindow.MoveApp(saved, visible, 2, 0)
        Check(moved.SequenceEqual({"steam", "spotify", "discord", "helium"}), "Moving a new app keeps offline apps in order")
        Check(saved(0) = "spotify", "Previewing a move leaves the saved order intact")
        Check(MainWindow.MoveApp(saved, visible, 0, 2).SequenceEqual({"discord", "helium", "steam", "spotify"}),
              "Dragging down places the app after the destination")
    End Sub

    Private Sub CheckSlider()
        For Each width In {212, 220, 224, 227, 240, 244, 247, 280, 305, 366, 488}
            For Each offset In {0.0, 0.25, 0.5, 0.75}
                Dim reached As New HashSet(Of Integer)
                For pixel = -1 To width + 1
                    reached.Add(VolumeSlider.Snap((pixel + offset) / width, 200))
                Next
                If Not reached.SetEquals(Enumerable.Range(0, 201)) Then Throw New InvalidOperationException($"Width {width} at offset {offset}")
            Next
        Next
        Console.WriteLine("OK  All 201 values reachable on app and tab sliders at multiple pixel offsets")
        For Each maximum In {100, 200}
            For mark = 10 To maximum - 10 Step 10
                For Each side In {-1, 1}
                    Dim near = (mark + side * 1.9) / maximum
                    If VolumeSlider.Snap(near, maximum, mark + side * 5) <> mark OrElse
                       VolumeSlider.Snap(near, maximum, mark) <> mark + side * 2 Then
                        Throw New InvalidOperationException($"Drag to {mark} and fine adjustment on a {maximum}% slider")
                    End If
                Next
            Next
        Next
        Console.WriteLine("OK  Drags snap from both sides and new drags can leave each mark")
        Check(VolumeSlider.Snap(49.4 / 200, 200, 40) = 50, "Dragging close to 50 snaps")
        For value = 41 To 49
            Dim pixel = Math.Round(value * 247 / 200)
            Check(VolumeSlider.Snap(pixel / 247, 200) = value, $"Clicking the closest pixel selects {value}")
        Next
    End Sub

    Private Sub CheckPlayback(folder As String)
        Using audio As New AudioEngine(folder), meter = New ProcessLoopback().Activate(Environment.ProcessId)
            meter.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback Or AudioClientStreamFlags.AutoConvertPcm,
                             300000, 0, WaveFormat.CreateIeeeFloatWaveFormat(48000, 2), Guid.Empty)
            meter.Start()
            AddHandler audio.Changed, Sub(items) last = items
            audio.Start()
            WaitFor(Function() ReadChannel(Channel.Master) IsNot Nothing, "Default device detected")
            Dim system = ReadChannel(Channel.Master)
            Using child = Process.Start(New ProcessStartInfo(Environment.ProcessPath, "--signal") With {
                .UseShellExecute = False, .CreateNoWindow = True, .RedirectStandardInput = True})
                Try
                    WaitFor(Function() ReadChannel(self) IsNot Nothing, "New reference session detected")
                    Dim tree As New ProcessTree()
                    Dim targets As New HashSet(Of Integer) From {Environment.ProcessId, child.Id}
                    Check(tree.Root(child.Id, targets) = Environment.ProcessId, "Related processes share one capture root")
                    targets.Remove(Environment.ProcessId)
                    Check(tree.Root(Environment.ProcessId, targets) = 0, "Test source excludes the mixer")
                    Using devices As New MMDeviceEnumerator(), output = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia),
                          session = FindTestSession(output, child.Id)
                        Dim windows = session.SimpleAudioVolume
                        Dim original = windows.Volume
                        Dim muted = windows.Mute
                        Try
                            CheckLevels(audio, meter)
                            CheckRestoration(audio, windows, folder)
                            Check(system.Volume = ReadChannel(Channel.Master).Volume AndAlso
                                  system.Muted = ReadChannel(Channel.Master).Muted, "Master volume stayed unchanged")
                        Finally
                            audio.Dispose()
                            windows.Volume = original
                            windows.Mute = muted
                        End Try
                    End Using
                Finally
                    child.StandardInput.Close()
                    child.WaitForExit(2500)
                    meter.Stop()
                End Try
            End Using
        End Using
    End Sub

    Private Function FindTestSession(output As MMDevice, pid As Integer) As AudioSessionControl
        Dim sessions = output.AudioSessionManager.Sessions
        For index = 0 To sessions.Count - 1
            Dim session = sessions(index)
            If session.GetProcessID = pid Then Return session
            session.Dispose()
        Next
        Throw New InvalidOperationException("Missing test audio session")
    End Function

    Private Sub CheckLevels(audio As AudioEngine, meter As AudioClient)
        audio.SetLevel(self, 37, False)
        WaitFor(Function() ReadChannel(self).Volume = 37 AndAlso Not ReadChannel(self).Muted, "App volume")
        audio.SetLevel(self, Nothing, True)
        WaitFor(Function() ReadChannel(self).Muted, "App mute")
        audio.SetLevel(self, 64, False)
        WaitFor(Function() ReadChannel(self).Volume = 64 AndAlso Not ReadChannel(self).Muted, "Unmute")
        Dim shown = 64
        AddHandler audio.Changed, Sub(items) shown = ReadChannel(self).Volume
        For i = 1 To 20
            shown -= 2
            audio.SetLevel(self, shown, Nothing)
            Dispatcher.CurrentDispatcher.Invoke(Sub() Threading.Thread.Sleep(5), DispatcherPriority.Background)
        Next
        WaitFor(Function() ReadChannel(self).Volume = 24, "Twenty quick two-point steps")
        audio.SetLevel(self, 100, False)
        WaitFor(Function() ReadChannel(self).Volume = 100, "Unity level")
        Dim nominal = Signal.Peak(meter)
        Check(nominal > 0, "Process loopback sees the test signal")
        For Each value In {101, 150, 200}
            audio.SetLevel(self, value, False)
            WaitFor(Function() ReadChannel(self).Volume = value, $"Boost {value}")
            Dim ratio = Signal.Peak(meter) / nominal
            Check(Math.Abs(ratio - value / 100.0) < 0.02, $"Measured amplitude {ratio:F3}")
        Next
        audio.SetLevel(self, Nothing, True)
        WaitFor(Function() ReadChannel(self).Muted, "Mute above 100")
        Check(Signal.Peak(meter) < nominal * 0.01, "Boost output silent")
        audio.SetLevel(self, 100, False)
        WaitFor(Function() ReadChannel(self).Volume = 100 AndAlso Not ReadChannel(self).Muted, "Back to normal")
        Check(Math.Abs(Signal.Peak(meter) / nominal - 1) < 0.01, "Original path restored")
    End Sub

    Private Sub CheckRestoration(audio As AudioEngine, windows As SimpleAudioVolume, folder As String)
        audio.SetLevel(self, 145, False)
        WaitFor(Function() ReadChannel(self).Volume = 145, "Boost before external adjustment")
        windows.Volume = 0.41F
        WaitFor(Function() ReadChannel(self).Volume = 41, "External volume change wins")
        audio.SetLevel(self, 165, False)
        WaitFor(Function() ReadChannel(self).Volume = 165, "Boost before shutdown")
        Dim recoveryFile = Path.Combine(folder, "audio-restore.json")
        Check(File.Exists(recoveryFile), "Saved pre-boost volume")
        Dim saved = File.ReadAllBytes(recoveryFile)
        audio.Dispose()
        Check(Math.Abs(windows.Volume - 0.41F) < 0.00001F, "Shutdown restored 41 percent")
        Check(Not File.Exists(recoveryFile), "Recovery entry removed")

        ' Recreate the state left behind by a crash, using only the test process and its own journal.
        File.WriteAllBytes(recoveryFile, saved)
        windows.Volume = BoostStream.Reference
        Using restarted As New AudioEngine(folder)
            Dim ready As Boolean
            AddHandler restarted.Changed, Sub(items) ready = items.Any(Function(c) c.Id = self AndAlso c.Volume = 41)
            restarted.Start()
            WaitFor(Function() ready, "Startup recovered the pre-boost volume")
            Check(Not File.Exists(recoveryFile), "Recovered entry removed")
        End Using
    End Sub

    Private Function ReadChannel(id As String) As Channel
        Return last.SingleOrDefault(Function(c) c.Id = id)
    End Function

    Private Sub Check(ok As Boolean, label As String)
        If Not ok Then Throw New InvalidOperationException(label)
        Console.WriteLine("OK  " & label)
    End Sub

    Private Sub WaitFor(condition As Func(Of Boolean), label As String)
        Dim timeout = Stopwatch.StartNew()
        While Not condition() AndAlso timeout.ElapsedMilliseconds < 6000
            Dispatcher.CurrentDispatcher.Invoke(Sub() Threading.Thread.Sleep(10), DispatcherPriority.Background)
        End While
        If Not condition() Then Console.WriteLine("Audio sessions: " & String.Join(", ", last.Select(Function(c) c.Id)))
        Check(condition(), label)
    End Sub
End Module
