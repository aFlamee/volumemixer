Imports System.ComponentModel
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Interop
Imports System.Windows.Threading
Imports Forms = System.Windows.Forms

Partial Public Class MainWindow
    Inherits Window

    Private ReadOnly prefs As Preferences = Preferences.Load()
    Private ReadOnly engine As New AudioEngine()
    Private ReadOnly browser As New Helium()
    Private ReadOnly rows As New Dictionary(Of String, MixRow)
    Private ReadOnly noticeTimer As New DispatcherTimer With {.Interval = TimeSpan.FromSeconds(4)}
    Private audioChannels As New List(Of Channel)
    Private tabChannels As New List(Of Channel)
    Private target As String = Channel.Master
    Private hotkeys As Hotkeys
    Private tray As Forms.NotifyIcon
    Private handle As IntPtr
    Private quitting As Boolean

    Public Sub New()
        InitializeComponent()
        AddHandler IsVisibleChanged, Sub()
                                         If IsVisible Then RenderChannels()
                                     End Sub
        AddHandler noticeTimer.Tick, Sub()
                                         noticeTimer.Stop()
                                         Notice.Visibility = Visibility.Collapsed
                                     End Sub
    End Sub

    Private Sub Ready(sender As Object, e As EventArgs)
        handle = New WindowInteropHelper(Me).Handle
        hotkeys = New Hotkeys(handle)
        AddHandler hotkeys.Selected, Sub(id) SelectTarget(If(target = id, Channel.Master, id))
        AddHandler hotkeys.VolumeCommand, AddressOf TurnKnob
        hotkeys.Bind(prefs.Bindings)
        If hotkeys.Conflicts.Any() Then ShowNotice("Hotkey bereits belegt")
        SetupTray()
        AddHandler engine.Changed, AddressOf AudioUpdated
        AddHandler engine.BoostUnavailable, Sub() ShowNotice("Verstärkung nicht verfügbar")
        engine.Start()
        AddHandler browser.Changed, AddressOf TabsUpdated
        AddHandler browser.BoostUnavailable, Sub() ShowNotice("Dieser Tab unterstützt keine Verstärkung")
        If Helium.Registered Then browser.Start()
        Reposition()
    End Sub

    Private Sub SetupTray()
        Dim menu As New Forms.ContextMenuStrip()
        menu.Items.Add("Mixer öffnen", Nothing, Sub() Restore())
        menu.Items.Add("Einstellungen", Nothing, Sub()
                                                    Restore()
                                                    ShowSettings(True)
                                                End Sub)
        menu.Items.Add(New Forms.ToolStripSeparator())
        menu.Items.Add("Beenden", Nothing, Sub()
                                               quitting = True
                                               Close()
                                           End Sub)
        Using iconStream = Application.GetResourceStream(New Uri("pack://application:,,,/assets/mixer.ico")).Stream
            tray = New Forms.NotifyIcon With {.Text = "Mixer", .Icon = New System.Drawing.Icon(iconStream, 32, 32),
                                             .ContextMenuStrip = menu, .Visible = True}
        End Using
        AddHandler tray.MouseClick, Sub(s, evt)
                                        If evt.Button <> Forms.MouseButtons.Left Then Return
                                        If IsVisible Then
                                            HideMixer()
                                        Else
                                            Restore()
                                        End If
                                    End Sub
    End Sub

    Private Sub AudioUpdated(channels As List(Of Channel))
        audioChannels = channels
        SourcesChanged()
    End Sub

    Private Sub TabsUpdated(channels As List(Of Channel), connected As Boolean)
        tabChannels = channels
        BridgeStatus.Text = If(connected, "Verbunden", "Erweiterung")
        SourcesChanged()
    End Sub

    Private Sub SourcesChanged()
        If target <> Channel.Master AndAlso FindChannel(target) Is Nothing AndAlso FindBinding(target) Is Nothing Then
            SelectTarget(Channel.Master)
        ElseIf IsVisible Then
            RenderChannels()
        End If
    End Sub

    Private Function FindChannel(id As String) As Channel
        Return audioChannels.Concat(tabChannels).FirstOrDefault(Function(c) c.Id = id)
    End Function

    Private Function FindBinding(id As String) As Binding
        Return prefs.Bindings.FirstOrDefault(Function(b) b.Id = id)
    End Function

    Private Sub RenderChannels()
        Dim current = audioChannels.Where(Function(c) c.Id <> Channel.Master).
            OrderBy(Function(c) If(FindBinding(c.Id)?.KeyCode, 1000)).
            ThenBy(Function(c) c.Name, StringComparer.CurrentCultureIgnoreCase).ToList()
        Dim master = FindChannel(Channel.Master)
        Dim hel = current.FindIndex(Function(c) c.Id = "helium")
        current.InsertRange(If(hel >= 0, hel + 1, current.Count), tabChannels)
        If target <> Channel.Master AndAlso FindChannel(target) Is Nothing Then
            Dim mapping = FindBinding(target)
            If mapping IsNot Nothing Then
                current.Insert(0, New Channel(target, mapping.Name))
            Else
                SelectTarget(Channel.Master)
                Return
            End If
        End If
        current.Insert(0, If(master, New Channel(Channel.Master, "System")))
        For Each gone In rows.Keys.Except(current.Select(Function(c) c.Id)).ToList()
            AppHost.Children.Remove(rows(gone))
            rows.Remove(gone)
        Next
        For i = 0 To current.Count - 1
            Dim app = current(i)
            Dim row As MixRow = Nothing
            If Not rows.TryGetValue(app.Id, row) Then
                row = New MixRow()
                AddHandler row.Picked, AddressOf SelectTarget
                AddHandler row.LevelChanged, AddressOf ChangeVolume
                AddHandler row.MuteClicked, AddressOf ChangeMute
                rows.Add(app.Id, row)
            End If
            Dim parent = If(i = 0, MasterHost, AppHost)
            Dim position = Math.Max(0, i - 1)
            If parent.Children.IndexOf(row) <> position Then
                parent.Children.Remove(row)
                parent.Children.Insert(position, row)
            End If
            row.StepSize = prefs.StepSize
            row.Display(app, app.Id = target, FindBinding(app.Id), FindChannel(app.Id) IsNot Nothing)
        Next
        EmptyMessage.Text = If(master Is Nothing, "Kein Ausgabegerät", "Keine Wiedergabe")
        EmptyMessage.Visibility = If(current.Count = 1, Visibility.Visible, Visibility.Collapsed)
        If SettingsPage.Visibility = Visibility.Visible AndAlso capturing Is Nothing Then RenderSettings()
    End Sub

    Private Sub SelectTarget(id As String)
        If Not hotkeys.RouteVolume(id <> Channel.Master) Then
            ShowNotice("Lautstärketasten bereits belegt")
            Return
        End If
        target = id
        Dim title = If(FindChannel(id)?.Name, FindBinding(id)?.Name)
        Dim tip = If(id = Channel.Master, "Mixer", "Mixer · " & title)
        tray.Text = tip.Substring(0, Math.Min(63, tip.Length))
        If Not IsVisible Then Return
        RenderChannels()
        If rows.ContainsKey(id) Then rows(id).BringIntoView()
    End Sub

    Private Sub TurnKnob(direction As Integer)
        Dim app = FindChannel(target)
        If app Is Nothing Then Return
        If direction = 0 Then
            ChangeMute(target)
        Else
            ChangeVolume(target, Math.Clamp(app.Volume + direction * prefs.StepSize, 0, app.Maximum))
        End If
    End Sub

    Private Sub ChangeVolume(id As String, value As Integer)
        Dim app = FindChannel(id)
        If app Is Nothing Then Return
        WriteLevel(app, value, If(app.Muted AndAlso value > 0, CType(False, Boolean?), Nothing))
    End Sub

    Private Sub ChangeMute(id As String)
        Dim app = FindChannel(id)
        If app IsNot Nothing Then WriteLevel(app, Nothing, Not app.Muted)
    End Sub

    Private Sub WriteLevel(app As Channel, volume As Integer?, muted As Boolean?)
        Dim updated = app.WithVolume(If(volume, app.Volume), If(muted, app.Muted))
        Dim list = If(app.IsTab, tabChannels, audioChannels)
        list(list.IndexOf(app)) = updated
        If IsVisible AndAlso rows.ContainsKey(app.Id) Then
            rows(app.Id).Display(updated, target = app.Id, FindBinding(app.Id), True)
        End If
        If app.IsTab Then
            browser.Adjust(updated, volume, muted)
        Else
            engine.SetLevel(app.Id, volume, muted)
        End If
    End Sub

    Private Sub ShowNotice(message As String)
        Notice.Text = message
        Notice.Visibility = Visibility.Visible
        noticeTimer.Stop()
        noticeTimer.Start()
    End Sub

    Private Sub SaveSettings()
        If Not prefs.Save() Then ShowNotice("Speichern fehlgeschlagen")
    End Sub

    Private Sub MoveWindow(sender As Object, e As MouseButtonEventArgs)
        If e.LeftButton <> MouseButtonState.Pressed Then Return
        Dim start = New Point(Left, Top)
        DragMove()
        If start.X = Left AndAlso start.Y = Top Then Return
        prefs.WindowLeft = Left
        prefs.WindowTop = Top
        Reposition()
        SaveSettings()
    End Sub

    Private Sub WindowResized(sender As Object, e As SizeChangedEventArgs)
        Reposition()
    End Sub

    Private Sub Reposition()
        If handle = IntPtr.Zero Then Return
        Dim transform = HwndSource.FromHwnd(handle).CompositionTarget.TransformFromDevice
        Dim screen = Forms.Screen.FromHandle(handle)
        If prefs.WindowLeft.HasValue AndAlso prefs.WindowTop.HasValue Then
            Dim toPixels = HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice
            Dim saved = toPixels.Transform(New Point(prefs.WindowLeft.Value + Width / 2, prefs.WindowTop.Value + 40))
            screen = Forms.Screen.FromPoint(New System.Drawing.Point(CInt(saved.X), CInt(saved.Y)))
        End If
        Dim work = screen.WorkingArea
        Dim corner = transform.Transform(New Point(work.Left, work.Top))
        Dim bottom = transform.Transform(New Point(work.Right, work.Bottom))
        AppScroll.MaxHeight = Math.Clamp(bottom.Y - corner.Y - 200, 80, 392)
        SettingsPage.MaxHeight = Math.Clamp(bottom.Y - corner.Y - 126, 80, 540)
        Dim x = bottom.X - Width - 2
        Dim y = bottom.Y - ActualHeight - 2
        Left = Math.Clamp(If(prefs.WindowLeft, x), corner.X, Math.Max(corner.X, x))
        Top = Math.Clamp(If(prefs.WindowTop, y), corner.Y, Math.Max(corner.Y, y))
    End Sub

    Public Sub Restore()
        If WindowState = WindowState.Minimized Then WindowState = WindowState.Normal
        Show()
        Reposition()
        Activate()
    End Sub

    Private Sub HideMixer()
        ShowSettings(False)
        Hide()
    End Sub

    Private Sub WindowStateChanged(sender As Object, e As EventArgs)
        If WindowState = WindowState.Minimized Then HideMixer()
    End Sub

    Private Sub ClosingWindow(sender As Object, e As CancelEventArgs)
        If Not quitting AndAlso Not Dispatcher.HasShutdownStarted Then
            e.Cancel = True
            HideMixer()
            Return
        End If
        hotkeys?.Dispose()
        tray?.ContextMenuStrip?.Dispose()
        tray?.Icon?.Dispose()
        tray?.Dispose()
        browser.Dispose()
        engine.Dispose()
    End Sub
End Class
