Imports System.Windows
Imports System.Windows.Automation
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media

Partial Public Class MainWindow
    Private capturing As Button
    Private ReadOnly extraApps As New Dictionary(Of String, Channel)
    Private lastCatalog As String

    Private Sub ToggleSettings(sender As Object, e As RoutedEventArgs)
        ShowSettings(SettingsPage.Visibility <> Visibility.Visible)
    End Sub

    Private Sub ShowSettings(show As Boolean)
        CancelCapture()
        Notice.Visibility = Visibility.Collapsed
        Heading.Text = If(show, ui.Settings, "Mixer")
        SettingsPage.Visibility = If(show, Visibility.Visible, Visibility.Collapsed)
        MixerPage.Visibility = If(show, Visibility.Collapsed, Visibility.Visible)
        BackButton.Visibility = SettingsPage.Visibility
        SettingsButton.Visibility = MixerPage.Visibility
        Brand.Visibility = MixerPage.Visibility
        If show Then
            AutoStart.IsChecked = Preferences.StartWithWindows
            RenderSettings(True)
        Else
            extraApps.Clear()
            RenderChannels()
        End If
    End Sub

    Private Sub ChangeLanguage(sender As Object, e As RoutedEventArgs)
        CancelCapture()
        Dim selected = If(sender Is German, "de", "en")
        If prefs.Language = selected Then Return
        prefs.Language = selected
        ApplyLanguage()
        UpdateTrayText()
        RenderChannels()
        SaveSettings()
    End Sub

    Private Function Catalog() As List(Of Channel)
        Dim defaults = {New Channel(Channel.Master, "System"), New Channel("spotify", "Spotify"),
                        New Channel("discord", "Discord"), New Channel("helium", "Helium")}
        Dim known = audioChannels.Concat(extraApps.Values).Concat(defaults).
            Concat(prefs.Bindings.Select(Function(b) New Channel(b.Id, b.Name))).
            DistinctBy(Function(c) c.Id)
        Return known.OrderBy(Function(c) If(c.Id = Channel.Master, -1, If(FindBinding(c.Id)?.KeyCode, 1000))).
                     ThenBy(Function(c) c.Name).ToList()
    End Function

    Private Sub RenderSettings(Optional force As Boolean = False)
        StepLabel.Text = ui.Percent(prefs.StepSize)
        Lower.IsEnabled = prefs.StepSize > 1
        Higher.IsEnabled = prefs.StepSize < 10
        Dim apps = Catalog()
        Dim names = String.Join("|", apps.Select(Function(c) c.Id & c.Name))
        If Not force AndAlso lastCatalog = names Then Return
        lastCatalog = names
        MappingList.Children.Clear()
        For Each app In apps
            Dim label = ui.DisplayName(app.Id, app.Name)
            Dim mapping = FindBinding(app.Id)
            Dim row As New DockPanel With {.Height = 46}
            Dim image As New Image With {.Width = 23, .Height = 23, .Source = Logo(app), .Margin = New Thickness(0, 0, 12, 0)}
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality)
            row.Children.Add(image)
            Dim clear As New Button With {.Style = DirectCast(FindResource("ToolButton"), Style), .Content = Glyph("Close", 0.6),
                                          .ToolTip = ui.ClearHotkey, .Visibility = If(mapping Is Nothing, Visibility.Hidden, Visibility.Visible)}
            DockPanel.SetDock(clear, Dock.Right)
            AutomationProperties.SetName(clear, label & " " & ui.ClearHotkey)
            AddHandler clear.Click, Sub() RemoveMapping(app.Id)
            row.Children.Add(clear)
            Dim assign As New Button With {.Tag = app, .Background = ColorBrush("Quiet"), .MinWidth = 80, .Height = 30,
                                           .MaxWidth = 167, .FontSize = 12, .Padding = New Thickness(10, 0, 10, 0),
                                           .Margin = New Thickness(6, 0, 3, 0), .Foreground = ColorBrush("Ink")}
            DockPanel.SetDock(assign, Dock.Right)
            If mapping IsNot Nothing Then
                assign.Content = ShortcutView(mapping, True, ui.ControlKey)
                If hotkeys.Conflicts.Contains(app.Id) Then
                    assign.Foreground = ColorBrush("Warning")
                    assign.ToolTip = ui.InUse
                End If
            Else
                assign.Content = Glyph("Add", 0.7)
            End If
            AutomationProperties.SetName(assign, label & " " & If(mapping?.Shortcut(ui.ControlKey), "Hotkey"))
            AutomationProperties.SetAutomationId(assign, "key-" & app.Id)
            AddHandler assign.Click, AddressOf Learn
            row.Children.Add(assign)
            row.Children.Add(New TextBlock With {.Text = label, .VerticalAlignment = VerticalAlignment.Center,
                                                  .TextTrimming = TextTrimming.CharacterEllipsis, .ToolTip = label})
            MappingList.Children.Add(row)
        Next
    End Sub

    Private Sub Learn(sender As Object, e As RoutedEventArgs)
        Dim button = DirectCast(sender, Button)
        If capturing Is button Then
            CancelCapture()
            Return
        End If
        If capturing IsNot Nothing Then
            Dim app = DirectCast(button.Tag, Channel)
            CancelCapture()
            button = MappingList.Children.OfType(Of DockPanel)().SelectMany(Function(row) row.Children.OfType(Of Button)()).
                First(Function(b) TryCast(b.Tag, Channel)?.Id = app.Id)
        End If
        capturing = button
        capturing.Focus()
        capturing.Content = ui.PressKey
        capturing.BorderBrush = ColorBrush("Accent")
        capturing.Foreground = ColorBrush("Accent")
        hotkeys.Bind(Array.Empty(Of Binding)())
    End Sub

    Private Sub CancelCapture()
        If capturing Is Nothing Then Return
        capturing = Nothing
        hotkeys.Bind(prefs.Bindings)
        RenderSettings(True)
    End Sub

    Private Sub KeyPressed(sender As Object, e As KeyEventArgs)
        Dim pressed = If(e.Key = Key.System, e.SystemKey, e.Key)
        If pressed = Key.Escape Then
            If movingRow IsNot Nothing Then
                AppScroll.ReleaseMouseCapture()
            ElseIf capturing IsNot Nothing Then
                CancelCapture()
            ElseIf SettingsPage.IsVisible Then
                ShowSettings(False)
            Else
                HideMixer()
            End If
            e.Handled = True
            Return
        End If
        If capturing Is Nothing Then Return
        e.Handled = True
        Dim app = DirectCast(capturing.Tag, Channel)
        If pressed = Key.Delete OrElse pressed = Key.Back Then
            RemoveMapping(app.Id)
            Return
        End If
        Dim code = KeyInterop.VirtualKeyFromKey(pressed)
        If e.IsRepeat OrElse (code >= 160 AndAlso code <= 165) OrElse code = 91 OrElse code = 92 Then Return
        Dim modifiers = Keyboard.Modifiers
        If Not Binding.CanAssign(code, modifiers) Then
            capturing.Content = ui.TryAnotherKey
            Return
        End If
        Dim replacement As New Binding With {.Id = app.Id, .Name = app.Name, .KeyCode = code, .Modifiers = modifiers}
        Dim updated = prefs.Bindings.Where(Function(b) b.Id <> app.Id).ToList()
        If updated.Any(Function(b) b.KeyCode = code AndAlso b.Modifiers = modifiers) Then
            capturing.Content = ui.InUse
            Return
        End If
        updated.Add(replacement)
        hotkeys.Bind(updated)
        If hotkeys.Conflicts.Contains(app.Id) Then
            hotkeys.Bind(Array.Empty(Of Binding)())
            capturing.Content = ui.InUse
            Return
        End If
        prefs.Bindings = updated
        ApplyMappings()
    End Sub

    Private Sub RemoveMapping(id As String)
        prefs.Bindings.RemoveAll(Function(b) b.Id = id)
        hotkeys.Bind(prefs.Bindings)
        ApplyMappings()
    End Sub

    Private Sub ApplyMappings()
        capturing = Nothing
        SaveSettings()
        RenderSettings(True)
        RenderChannels()
    End Sub

    Private Sub AddProgram(sender As Object, e As RoutedEventArgs)
        CancelCapture()
        Dim picker As New Microsoft.Win32.OpenFileDialog With {
            .Title = ui.AddApp, .Filter = ui.AppFilter, .CheckFileExists = True}
        If picker.ShowDialog(Me) <> True Then Return
        Dim id = IO.Path.GetFileNameWithoutExtension(picker.FileName).ToLowerInvariant()
        Dim label = IO.Path.GetFileNameWithoutExtension(picker.FileName)
        If id = "chrome" AndAlso picker.FileName.Contains("\Helium\", StringComparison.OrdinalIgnoreCase) Then
            id = "helium"
            label = "Helium"
        End If
        extraApps(id) = New Channel(id, label, picker.FileName)
        RenderSettings(True)
        SettingsPage.UpdateLayout()
        SettingsPage.ScrollToBottom()
    End Sub

    Private Sub ChangeStep(sender As Object, e As RoutedEventArgs)
        CancelCapture()
        prefs.StepSize = Math.Clamp(prefs.StepSize + If(sender Is Higher, 1, -1), 1, 10)
        SaveSettings()
        RenderChannels()
    End Sub

    Private Sub ChangeAutostart(sender As Object, e As RoutedEventArgs)
        CancelCapture()
        Try
            Preferences.StartWithWindows = AutoStart.IsChecked.GetValueOrDefault()
        Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse
                                    TypeOf ex Is Security.SecurityException OrElse TypeOf ex Is IO.IOException
            AutoStart.IsChecked = False
            ShowNotice(ui.StartupUnavailable)
        End Try
    End Sub

    Private Sub OpenExtension(sender As Object, e As RoutedEventArgs)
        CancelCapture()
        Try
            Dim folder = Helium.Install()
            browser.Start()
            Process.Start(New ProcessStartInfo(folder) With {.UseShellExecute = True})
        Catch ex As Exception When TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is IO.IOException OrElse
                                    TypeOf ex Is Security.SecurityException OrElse TypeOf ex Is ComponentModel.Win32Exception
            ShowNotice(ui.ExtensionUnavailable)
        End Try
    End Sub
End Class
