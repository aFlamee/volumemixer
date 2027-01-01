Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Shapes

Friend Module Artwork
    Private ReadOnly icons As New Dictionary(Of String, ImageSource)

    Public Function ColorBrush(key As String) As Brush
        Return DirectCast(Application.Current.FindResource(key), Brush)
    End Function

    Public Function Glyph(name As String, Optional size As Double = 0.8) As Shapes.Path
        Return New Shapes.Path With {
            .Style = DirectCast(Application.Current.FindResource("Glyph"), Style),
            .Data = DirectCast(Application.Current.FindResource(name), Geometry),
            .LayoutTransform = New ScaleTransform(size, size)}
    End Function

    Public Function ShortcutView(mapping As Binding, detailed As Boolean, controlKey As String) As FrameworkElement
        Dim row As New StackPanel With {.Orientation = Orientation.Horizontal}
        If mapping.Caption <> mapping.Shortcut Then
            Dim symbols = {"M11 6 A5 5 0 1 1 1 6 A5 5 0 1 1 11 6", "M6 1 L11.5 10.5 H.5 Z",
                           "M1.5 1.5 H10.5 V10.5 H1.5 Z", "M1.7 1.7 L10.3 10.3 M1.7 10.3 L10.3 1.7"}
            Dim shape = New Shapes.Path With {
                .Width = 12, .Height = 12, .VerticalAlignment = VerticalAlignment.Center,
                .Data = Geometry.Parse(symbols(mapping.KeyCode - &H7C)), .StrokeThickness = 1.45,
                .StrokeLineJoin = PenLineJoin.Round, .StrokeStartLineCap = PenLineCap.Round,
                .StrokeEndLineCap = PenLineCap.Round, .Margin = New Thickness(0, 0, If(detailed, 7, 0), 0)}
            shape.SetBinding(Shapes.Shape.StrokeProperty, New Data.Binding("Foreground") With {
                .RelativeSource = New Data.RelativeSource(Data.RelativeSourceMode.FindAncestor, GetType(Control), 1)})
            row.Children.Add(shape)
        End If
        If detailed OrElse row.Children.Count = 0 Then
            row.Children.Add(New TextBlock With {.Text = mapping.Shortcut(controlKey), .FontSize = If(detailed, 12.0, 10.5),
                                                 .VerticalAlignment = VerticalAlignment.Center})
        End If
        Return row
    End Function

    Public Function Logo(app As Channel) As ImageSource
        Dim key = If(app.IsTab, "tab", app.Id)
        If icons.ContainsKey(key) Then Return icons(key)
        Dim image As ImageSource = Nothing
        Dim group As New DrawingGroup()
        Using context = group.Open()
            context.DrawRectangle(Brushes.Transparent, Nothing, New Rect(0, 0, 32, 32))
            Select Case key
                Case Channel.Master
                    Draw(context, "#60B7F9", "M3 4.7 L14.5 3.2 V15 H3 Z M16.5 3 L29 1.3 V15 H16.5 Z M3 17 H14.5 V28.8 L3 27.3 Z M16.5 17 H29 V30.7 L16.5 29 Z")
                Case "spotify"
                    context.DrawEllipse(Solid("#1ED760"), Nothing, New Point(16, 16), 15, 15)
                    For i = 0 To 2
                        Dim pen As New Pen(Solid("#121713"), 2.8 - i * 0.35) With {
                            .StartLineCap = PenLineCap.Round, .EndLineCap = PenLineCap.Round}
                        Dim path = New PathGeometry()
                        Dim curve = New PathFigure With {.StartPoint = New Point(7 + i, 11.6 + i * 4.6)}
                        curve.Segments.Add(New QuadraticBezierSegment(New Point(16, 8.5 + i * 4.8),
                                                                      New Point(25 - i * 1.5, 13.5 + i * 4.4), True))
                        path.Figures.Add(curve)
                        context.DrawGeometry(Nothing, pen, path)
                    Next
                Case "discord"
                    context.DrawEllipse(Solid("#5865F2"), Nothing, New Point(16, 16), 15, 15)
                    Draw(context, "#FFFFFF", "M9 10 Q11 9 13.5 8.7 L14.2 10 Q16 9.7 17.8 10 L18.5 8.7 Q21 9 23 10 Q26 14 26 20 Q24 22 21 23 L19.7 21 Q21 20.6 21.8 19.8 Q16 22.2 10.2 19.8 Q11 20.6 12.3 21 L11 23 Q8 22 6 20 Q6 14 9 10")
                    For Each x In {12.5, 19.5}
                        context.DrawEllipse(Solid("#5865F2"), Nothing, New Point(x, 16.3), 1.85, 2.15)
                    Next
                Case "tab"
                    Draw(context, "#ACC0ED", "M3 8 Q3 5 6 5 H14 L17 9 H26 Q29 9 29 12 V24 Q29 27 26 27 H6 Q3 27 3 24 Z")
                    Draw(context, "#202735", "M13 13 L21 18 L13 23 Z")
                Case Else
                    Dim file = app.Path
                    If key = "helium" AndAlso Not IO.File.Exists(file) Then
                        file = IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                               "imput\Helium\Application\chrome.exe")
                    End If
                    If IO.File.Exists(file) Then
                        Try
                            Using icon = System.Drawing.Icon.ExtractAssociatedIcon(file)
                                If icon IsNot Nothing Then image = Imaging.CreateBitmapSourceFromHIcon(
                                    icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions())
                            End Using
                        Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is IO.IOException OrElse
                                                     TypeOf ex Is ComponentModel.Win32Exception OrElse TypeOf ex Is UnauthorizedAccessException
                        End Try
                    End If
                    If image Is Nothing Then
                        context.DrawRoundedRectangle(Solid("#434953"), Nothing, New Rect(1, 1, 30, 30), 8, 8)
                        Draw(context, "#E4E9F0", "M13 9 L23 7 V20 A4 3.3 0 1 1 20.8 17.2 V11 L15.2 12.2 V22 A4 3.3 0 1 1 13 19.2 Z")
                    End If
            End Select
        End Using
        If image Is Nothing Then image = New DrawingImage(group)
        image.Freeze()
        If icons.Count >= 128 Then icons.Clear()
        icons(key) = image
        Return image
    End Function

    Private Sub Draw(context As DrawingContext, hex As String, data As String)
        context.DrawGeometry(Solid(hex), Nothing, Geometry.Parse(data))
    End Sub

    Private Function Solid(hex As String) As SolidColorBrush
        Return New SolidColorBrush(DirectCast(ColorConverter.ConvertFromString(hex), Color))
    End Function
End Module
