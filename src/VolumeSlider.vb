Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Public Class VolumeSlider
    Inherits Slider

    Private Const Edge As Double = 6
    Private ReadOnly baseRail As Brush = ColorBrush("Rail")
    Private ReadOnly boostRail As Brush = ColorBrush("BoostRail")
    Private ReadOnly amber As Brush = ColorBrush("Boost")
    Private ReadOnly ordinaryTick As Brush = ColorBrush("Tick")
    Private ReadOnly warmTick As Brush = ColorBrush("BoostTick")

    Public Shared Function Snap(position As Double, maximum As Integer, Optional dragStart As Integer? = Nothing) As Integer
        Dim raw = Math.Clamp(position, 0, 1) * maximum
        Dim mark = CInt(Math.Round(raw / 10)) * 10
        ' Pull a drag onto a mark, but let a fresh drag starting there move one point at a time.
        Const pull As Double = 2
        If dragStart.HasValue AndAlso Math.Abs(dragStart.Value - mark) > pull AndAlso
           Math.Abs(mark - raw) <= pull Then Return mark

        Return CInt(Math.Round(raw, MidpointRounding.AwayFromZero))
    End Function

    Public Function ReadPointer(x As Double, Optional dragStart As Integer? = Nothing) As Integer
        Dim span = Math.Max(1, ActualWidth - Edge * 2)
        Return Snap((x - Edge) / span, CInt(Maximum), dragStart)
    End Function

    Protected Overrides Sub OnValueChanged(oldValue As Double, newValue As Double)
        MyBase.OnValueChanged(oldValue, newValue)
        InvalidateVisual()
    End Sub

    Protected Overrides Sub OnRender(dc As DrawingContext)
        MyBase.OnRender(dc)
        Dim span = ActualWidth - 2 * Edge
        If span <= 0 OrElse Maximum <= 0 Then Return
        Dim x = Edge + span * Value / Maximum
        Dim middle = Edge + span * 100 / Maximum
        Dim boosted = Value > 100
        Dim center = 8.5
        Dim finish = ActualWidth - Edge
        Dim knob = If(boosted, amber, Foreground)
        dc.DrawRoundedRectangle(baseRail, Nothing, New Rect(Edge - 2.5, center - 2.5, span + 5, 5), 2.5, 2.5)
        If Maximum > 100 Then
            dc.DrawRoundedRectangle(boostRail, Nothing, New Rect(middle, center - 2.5, finish - middle + 2.5, 5), 2.5, 2.5)
        End If
        dc.DrawRoundedRectangle(Foreground, Nothing, New Rect(Edge - 2.5, center - 2.5, Math.Min(middle, x) - Edge + 5, 5), 2.5, 2.5)
        If boosted Then
            dc.DrawRoundedRectangle(amber, Nothing, New Rect(middle, center - 2.5, x - middle + 2.5, 5), 2.5, 2.5)
        End If

        For tick = 0 To CInt(Maximum) Step 10
            Dim at = Math.Round(Edge + span * tick / Maximum)
            If Value = tick Then
                dc.DrawRoundedRectangle(knob, Nothing, New Rect(at - 1.5, 15, 3, 6), 1.5, 1.5)
                Continue For
            End If
            Dim major = tick Mod 50 = 0
            Dim transition = tick = 100 AndAlso Maximum > 100
            Dim color = If(transition, amber, If(tick > 100, warmTick, ordinaryTick))
            dc.DrawRectangle(color, Nothing, New Rect(at, 15, If(transition, 2, 1), If(major, 5, 3)))
        Next
        dc.DrawEllipse(knob, Nothing, New Point(x, center), 5.5, 5.5)
    End Sub
End Class
