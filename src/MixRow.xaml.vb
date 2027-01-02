Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Automation

Partial Public Class MixRow
    Inherits UserControl

    Public Event Picked(id As String)
    Public Event LevelChanged(id As String, value As Integer)
    Public Event MuteClicked(id As String)
    Public Property StepSize As Integer
    Private source As Channel
    Private ui As UiText
    Private syncing As Boolean
    Private dragStart As Integer?
    Private shortcut As Binding
    Private active As Boolean

    Friend ReadOnly Property App As Channel
        Get
            Return source
        End Get
    End Property

    Public Sub New()
        InitializeComponent()
    End Sub

    Friend Sub Display(app As Channel, selected As Boolean, mapping As Binding, available As Boolean, labels As UiText)
        If ui IsNot labels Then
            ui = labels
            source = Nothing
        End If
        If source IsNot Nothing AndAlso source.Name = app.Name AndAlso source.Path = app.Path AndAlso
            source.Volume = app.Volume AndAlso source.Muted = app.Muted AndAlso
            active = selected AndAlso shortcut Is mapping AndAlso Level.IsEnabled = available Then Return
        syncing = True
        If source Is Nothing OrElse source.Name <> app.Name OrElse source.Path <> app.Path Then
            AppImage.Source = Logo(app)
            AppName.Text = ui.DisplayName(app.Id, app.Name)
            AppName.ToolTip = AppName.Text
            AutomationProperties.SetName(Level, AppName.Text)
            AutomationProperties.SetAutomationId(Level, "volume-" & app.Id)
            AutomationProperties.SetAutomationId(Mute, "mute-" & app.Id)
            If app.IsTab Then
                Height = 54
                Margin = New Thickness(20, 0, 0, 0)
                AppImage.Width = 22
            End If
        End If
        If source Is Nothing OrElse shortcut IsNot mapping Then
            shortcut = mapping
            Badge.Visibility = If(mapping Is Nothing, Visibility.Collapsed, Visibility.Visible)
            Badge.Content = If(mapping Is Nothing, Nothing, ShortcutView(mapping, False, ui.ControlKey))
            Badge.ToolTip = mapping?.Shortcut(ui.ControlKey)
        End If
        source = app
        active = selected
        Level.IsEnabled = available
        Level.Maximum = app.Maximum
        Mute.IsEnabled = available
        AppImage.Opacity = If(available AndAlso Not app.Muted, 1, 0.55)
        If Not dragStart.HasValue Then Level.Value = app.Volume
        Surface.Background = If(selected, ColorBrush("Active"), Media.Brushes.Transparent)
        Badge.Background = ColorBrush(If(selected, "ActiveKey", "Line"))
        Badge.Foreground = ColorBrush(If(selected, "Accent", "Subtle"))
        Percent.Foreground = ColorBrush(If(app.Volume > 100, "Boost", If(selected, "Accent", "Subtle")))
        AppName.Foreground = ColorBrush(If(available AndAlso Not app.Muted, "Ink", "Subtle"))
        Level.Foreground = ColorBrush(If(app.Muted, "Subtle", If(selected, "Accent", "Ink")))
        Level.Opacity = If(app.Muted, 0.48, 1.0)
        Mute.Foreground = ColorBrush(If(app.Muted, "Warning", If(selected, "Accent", "Subtle")))
        Mute.ToolTip = If(app.Muted, ui.Unmute, ui.Mute)
        AutomationProperties.SetName(Mute, AppName.Text & " " & CStr(Mute.ToolTip))
        Percent.Text = If(available, ui.Percent(CInt(Level.Value)), ui.Inactive)
        SpeakerIcon.Data = DirectCast(FindResource(If(app.Muted OrElse app.Volume = 0, "Muted",
                                                      If(app.Volume < 45, "SpeakerLow", "Speaker"))), Media.Geometry)
        syncing = False
    End Sub

    Private Sub Pick(sender As Object, e As MouseButtonEventArgs)
        If Not active Then RaiseEvent Picked(source.Id)
        e.Handled = True
    End Sub

    Private Sub ValueChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
        If syncing OrElse source Is Nothing Then Return
        Percent.Text = ui.Percent(CInt(e.NewValue))
        RaiseEvent LevelChanged(source.Id, CInt(e.NewValue))
    End Sub

    Private Sub StartAdjusting(sender As Object, e As MouseButtonEventArgs)
        e.Handled = True
        Level.Focus()
        If Not Level.CaptureMouse() Then Return
        Dim initial = Level.ReadPointer(e.GetPosition(Level).X)
        dragStart = initial
        If Not active Then RaiseEvent Picked(source.Id)
        Level.Value = initial
    End Sub

    Private Sub MoveThumb(sender As Object, e As MouseEventArgs)
        If Not dragStart.HasValue Then Return
        Dim fine = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
        Level.Value = Level.ReadPointer(e.GetPosition(Level).X, If(fine, Nothing, dragStart))
    End Sub

    Private Sub EndAdjusting(sender As Object, e As MouseButtonEventArgs)
        If dragStart.HasValue Then
            MoveThumb(sender, e)
            Level.ReleaseMouseCapture()
            e.Handled = True
        End If
    End Sub

    Private Sub ReleaseThumb(sender As Object, e As MouseEventArgs)
        dragStart = Nothing
        If source Is Nothing OrElse Level.Value = source.Volume Then Return
        ' A device or tab can reject a request while the mouse is still captured.
        syncing = True
        Level.Value = source.Volume
        Percent.Text = ui.Percent(source.Volume)
        syncing = False
    End Sub

    Private Sub AdjustWithWheel(sender As Object, e As MouseWheelEventArgs)
        If Not Level.IsEnabled OrElse (Keyboard.Modifiers And Not ModifierKeys.Shift) <> ModifierKeys.None Then Return
        If Not Level.IsMouseOver AndAlso TryCast(Window.GetWindow(Me), MainWindow)?.AppScroll.ScrollableHeight > 0 Then Return
        Dim amount = If(Keyboard.Modifiers = ModifierKeys.Shift, 1, StepSize)
        Level.Value = Math.Clamp(Level.Value + Math.Sign(e.Delta) * amount, 0.0, Level.Maximum)
        e.Handled = True
    End Sub

    Private Sub ToggleMute(sender As Object, e As RoutedEventArgs)
        RaiseEvent MuteClicked(source.Id)
    End Sub
End Class
