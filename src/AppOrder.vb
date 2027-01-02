Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input

Partial Public Class MainWindow
    Private movingRow As MixRow
    Private previewOrder As List(Of String)

    Private Sub PressAppLogo(sender As Object, e As MouseButtonEventArgs)
        If Not TypeOf e.OriginalSource Is Image Then Return
        Dim row = AppHost.Children.OfType(Of MixRow)().FirstOrDefault(Function(r) r.AppImage Is e.OriginalSource)
        If row Is Nothing OrElse row.App.IsTab OrElse Not AppScroll.CaptureMouse() Then Return
        movingRow = row
        logoPress = e.GetPosition(Me)
        e.Handled = True
    End Sub

    Private Sub MoveAppLogo(sender As Object, e As MouseEventArgs)
        If movingRow Is Nothing OrElse e.LeftButton <> MouseButtonState.Pressed Then Return
        If previewOrder Is Nothing Then
            If Math.Abs(e.GetPosition(Me).Y - logoPress.Y) < SystemParameters.MinimumVerticalDragDistance Then Return
            previewOrder = prefs.AppOrder
            movingRow.Opacity = 0.7
        End If

        Dim y = e.GetPosition(AppScroll).Y
        If y < 16 Then AppScroll.LineUp()
        If y > AppScroll.ActualHeight - 16 Then AppScroll.LineDown()

        Dim apps = AppHost.Children.OfType(Of MixRow)().Where(Function(row) Not row.App.IsTab).ToList()
        Dim original = apps.IndexOf(movingRow)
        If original < 0 Then Return
        Dim destination = original
        For i = 0 To apps.Count - 1
            Dim middle = apps(i).TranslatePoint(New Point(0, apps(i).ActualHeight / 2), AppScroll).Y
            If i < original AndAlso y <= middle Then
                destination = i
                Exit For
            End If
            If i > original AndAlso y >= middle Then destination = i
        Next
        If destination = original Then Return

        previewOrder = MoveApp(previewOrder, apps.Select(Function(row) row.App.Id).ToList(), original, destination)
        RenderChannels()
    End Sub

    Friend Shared Function MoveApp(saved As List(Of String), visible As List(Of String),
                                   original As Integer, destination As Integer) As List(Of String)
        ' Leave absent apps in the saved order so they keep their place when they return.
        Dim order = saved.Union(visible).ToList()
        order.Remove(visible(original))
        Dim index = order.IndexOf(visible(destination))
        order.Insert(If(original < destination, index + 1, index), visible(original))
        Return order
    End Function

    Private Sub DropApp(sender As Object, e As MouseButtonEventArgs)
        If movingRow Is Nothing Then Return
        If movingRow.Parent Is AppHost Then
            If previewOrder Is Nothing Then
                If movingRow.App.Id <> target Then SelectTarget(movingRow.App.Id)
            ElseIf Not previewOrder.SequenceEqual(prefs.AppOrder) Then
                prefs.AppOrder = previewOrder
                SaveSettings()
            End If
        End If
        AppScroll.ReleaseMouseCapture()
        e.Handled = True
    End Sub

    Private Sub EndAppDrag(sender As Object, e As MouseEventArgs)
        If movingRow Is Nothing Then Return
        movingRow.Opacity = 1
        movingRow = Nothing
        Dim cancelled = previewOrder IsNot Nothing AndAlso previewOrder IsNot prefs.AppOrder
        previewOrder = Nothing
        If cancelled Then RenderChannels()
    End Sub
End Class
