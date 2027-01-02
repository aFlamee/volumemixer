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
    Private ui As UiText
    Private ReadOnly engine As New AudioEngine()
    Private ReadOnly browser As New Helium()
    Private ReadOnly rows As New Dictionary(Of String, MixRow)
    Private ReadOnly noticeTimer As New DispatcherTimer With {.Interval = TimeSpan.FromSeconds(4)}
    Private audioChannels As New List(Of Channel)
    Private tabChannels As New List(Of Channel)
    Private browserConnected As Boolean
    Private target As String = Channel.Master
    Private hotkeys As Hotkeys
    Private tray As Forms.NotifyIcon
    Private ReadOnly openItem As New Forms.ToolStripMenuItem()
    Private ReadOnly settingsItem As New Forms.ToolStripMenuItem()
    Private ReadOnly quitItem As New Forms.ToolStripMenuItem()
    Private handle As IntPtr
    Private quitting As Boolean
    Private logoPress As Point

    Public Sub New()
        InitializeComponent()
        ApplyLanguage()
        AddHandler IsVisibleChanged, Sub()
                                         If IsVisible Then RenderChannels()
                                     End Sub
        AddHandler noticeTimer.Tick, Sub()
                                         noticeTimer.Stop()
                                         Notice.Visibility = Visibility.Collapsed
                                     End Sub
    End Sub

    Private Sub ApplyLanguage()
        ui = New UiText(prefs.Language)
        DataContext = ui
        Language = Markup.XmlLanguage.GetLanguage(prefs.Language)
        English.IsChecked = prefs.Language = "en"
        German.IsChecked = prefs.Language = "de"
        Heading.Text = If(SettingsPage.Visibility = Visibility.Visible, ui.Settings, "Mixer")
        BridgeStatus.Text = If(browserConnected, ui.Connected, ui.Extension)
        openItem.Text = ui.OpenMixer
        settingsItem.Text = ui.Settings
        quitItem.Text = ui.Quit
        Notice.Visibility = Visibility.Collapsed
        lastCatalog = Nothing
    End Sub

    Private Sub Ready(sender As Object, e As EventArgs)
        handle = New WindowInteropHelper(Me).Handle
        hotkeys = New Hotkeys(handle)
        AddHandler hotkeys.Selected, AddressOf SelectTarget
        AddHandler hotkeys.VolumeCommand, AddressOf TurnKnob
        hotkeys.Bind(prefs.Bindings)
        If hotkeys.Conflicts.Any() Then ShowNotice(ui.HotkeyConflict)
        SetupTray()
        AddHandler engine.Changed, AddressOf AudioUpdated
        AddHandler engine.BoostUnavailable, Sub() ShowNotice(ui.BoostUnavailable)
        engine.Start()
        AddHandler browser.Changed, AddressOf TabsUpdated
        AddHandler browser.BoostUnavailable, Sub() ShowNotice(ui.TabBoostUnavailable)
        If Helium.Registered Then browser.Start()
        Reposition()
    End Sub

    Private Sub SetupTray()
        Dim menu As New Forms.ContextMenuStrip()
        menu.Items.AddRange(New Forms.ToolStripItem() {openItem, settingsItem, New Forms.ToolStripSeparator(), quitItem})
        AddHandler openItem.Click, Sub() Restore()
        AddHandler settingsItem.Click, Sub()
                                           Restore()
                                           ShowSettings(True)
                                       End Sub
        AddHandler quitItem.Click, Sub()
                                       quitting = True
                                       Close()
                                   End Sub
        Using iconStream = Application.GetResourceStream(New Uri("pack://application:,,,/assets/mixer.ico")).Stream
            tray = New Forms.NotifyIcon With {.Text = "Mixer", .Icon = New System.Drawing.Icon(iconStream, 32, 32),
                                             .ContextMenuStrip = menu, .Visible = True}
        End Using
        AddHandler tray.MouseClick, Sub(s, evt)
                                        If evt.Button <> Forms.MouseButtons.Left Then Return
                                        If FullPanel.IsVisible Then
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
        browserConnected = connected
        BridgeStatus.Text = If(connected, ui.Connected, ui.Extension)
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
        If target <> Channel.Master AndAlso FindChannel(target) Is Nothing Then
            Dim mapping = FindBinding(target)
            If mapping IsNot Nothing Then
                current.Insert(0, New Channel(target, mapping.Name))
            Else
                SelectTarget(Channel.Master)
                Return
            End If
        End If
        Dim order = If(previewOrder, prefs.AppOrder)
        If order.Count > 0 Then
            current = current.OrderBy(Function(app)
                                          Dim index = order.IndexOf(app.Id)
                                          Return If(index < 0, order.Count, index)
                                      End Function).ToList()
        End If
        Dim hel = current.FindIndex(Function(c) c.Id = "helium")
        current.InsertRange(If(hel >= 0, hel + 1, current.Count), tabChannels)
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
            row.Display(app, app.Id = target, FindBinding(app.Id), FindChannel(app.Id) IsNot Nothing, ui)
        Next
        EmptyMessage.Text = If(master Is Nothing, ui.NoDevice, ui.NoPlayback)
        EmptyMessage.Visibility = If(current.Count = 1, Visibility.Visible, Visibility.Collapsed)
        If SettingsPage.Visibility = Visibility.Visible AndAlso capturing Is Nothing Then RenderSettings()
    End Sub

    Private Sub SelectTarget(id As String)
        If Not hotkeys.RouteVolume(id <> Channel.Master) Then
            ShowNotice(ui.VolumeConflict)
            Return
        End If
        target = id
        UpdateTrayText()
        If Not IsVisible Then Return
        RenderChannels()
        If rows.ContainsKey(id) Then rows(id).BringIntoView()
    End Sub

    Private Sub UpdateTrayText()
        Dim title = ui.DisplayName(target, If(FindChannel(target)?.Name, FindBinding(target)?.Name))
        Dim tip = If(target = Channel.Master, "Mixer", "Mixer · " & title)
        tray.Text = tip.Substring(0, Math.Min(63, tip.Length))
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
            rows(app.Id).Display(updated, target = app.Id, FindBinding(app.Id), True, ui)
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
        If Not prefs.Save() Then ShowNotice(ui.SaveFailed)
    End Sub

    Private Sub CollapseMixer()
        FullPanel.Visibility = Visibility.Collapsed
        FloatingLogo.Visibility = Visibility.Visible
        FloatingLogo.Focus()
    End Sub

    Private Sub LogoPressed(sender As Object, e As MouseButtonEventArgs)
        logoPress = e.GetPosition(Me)
    End Sub

    Private Sub DragLogo(sender As Object, e As MouseEventArgs)
        Dim button = DirectCast(sender, Button)
        If Not button.IsMouseCaptured OrElse e.LeftButton <> MouseButtonState.Pressed Then Return
        Dim delta = e.GetPosition(Me) - logoPress
        If Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance AndAlso
           Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance Then Return

        ' Cancel the click and include the distance travelled before the drag started.
        button.ReleaseMouseCapture()
        DragWindow(delta)
    End Sub

    Private Sub MoveWindow(sender As Object, e As MouseButtonEventArgs)
        If e.LeftButton = MouseButtonState.Pressed Then DragWindow(New Vector())
    End Sub

    Private Sub DragWindow(offset As Vector)
        Dim start = New Point(Left, Top)
        Left += offset.X
        Top += offset.Y
        DragMove()
        If start.X = Left AndAlso start.Y = Top Then Return
        Reposition(moved:=True)
        prefs.WindowLeft = Left
        prefs.WindowTop = Top
        SaveSettings()
    End Sub

    Private Sub WindowResized(sender As Object, e As SizeChangedEventArgs)
        Reposition()
    End Sub

    Private Sub Reposition(Optional moved As Boolean = False)
        If handle = IntPtr.Zero OrElse ActualWidth = 0 Then Return
        Dim source = HwndSource.FromHwnd(handle).CompositionTarget
        Dim transform = source.TransformFromDevice
        Dim screen = Forms.Screen.FromHandle(handle)
        Dim anchor As Point? = Nothing
        If Not moved AndAlso prefs.WindowLeft.HasValue AndAlso prefs.WindowTop.HasValue Then
            anchor = New Point(prefs.WindowLeft.Value, prefs.WindowTop.Value)
            ' Use the logo to pick the monitor even when the wider panel would cross the edge.
            Dim saved = source.TransformToDevice.Transform(anchor.Value + New Vector(40, 40))
            screen = Forms.Screen.FromPoint(New System.Drawing.Point(CInt(saved.X), CInt(saved.Y)))
        ElseIf moved OrElse FloatingLogo.IsVisible Then
            anchor = New Point(Left, Top)
        End If
        Dim work = screen.WorkingArea
        Dim corner = transform.Transform(New Point(work.Left, work.Top))
        Dim bottom = transform.Transform(New Point(work.Right, work.Bottom))
        AppScroll.MaxHeight = Math.Clamp(bottom.Y - corner.Y - 200, 80, 392)
        SettingsPage.MaxHeight = Math.Clamp(bottom.Y - corner.Y - 126, 80, 540)
        Dim position = WindowPosition(New Rect(corner, bottom), RenderSize, anchor)
        Left = position.X
        Top = position.Y
    End Sub

    Friend Shared Function WindowPosition(work As Rect, size As Size, anchor As Point?) As Point
        Dim right = Math.Max(work.Left, work.Right - size.Width - 2)
        Dim bottom = Math.Max(work.Top, work.Bottom - size.Height - 2)
        Dim desired = If(anchor, New Point(right, bottom))
        Return New Point(Math.Clamp(desired.X, work.Left, right), Math.Clamp(desired.Y, work.Top, bottom))
    End Function

    Public Sub Restore()
        If FloatingLogo.Visibility = Visibility.Visible Then
            FloatingLogo.Visibility = Visibility.Collapsed
            FullPanel.Visibility = Visibility.Visible
            Brand.Focus()
        End If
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
