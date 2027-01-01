Imports System.Runtime.InteropServices
Imports System.Windows.Interop

Friend NotInheritable Class Hotkeys
    Implements IDisposable

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function RegisterHotKey(hwnd As IntPtr, id As Integer, modifiers As UInteger,
                                         key As UInteger) As Boolean
    End Function

    <DllImport("user32.dll")>
    Private Shared Function UnregisterHotKey(hwnd As IntPtr, id As Integer) As Boolean
    End Function

    Private Const WmHotkey As Integer = &H312
    Private Const NoRepeat As UInteger = &H4000UI
    Private Const MuteKey As Integer = &HAD
    Private Const DownKey As Integer = &HAE
    Private Const UpKey As Integer = &HAF
    Private ReadOnly source As HwndSource
    Private ReadOnly active As New Dictionary(Of Integer, String)
    Private redirectsVolume As Boolean
    Public ReadOnly Conflicts As New HashSet(Of String)
    Public Event Selected(id As String)
    Public Event VolumeCommand(delta As Integer)

    Public Sub New(handle As IntPtr)
        source = HwndSource.FromHwnd(handle)
        source.AddHook(AddressOf HandleMessage)
    End Sub

    Public Sub Bind(mappings As IEnumerable(Of Binding))
        For Each hotkey In active.Keys
            UnregisterHotKey(source.Handle, hotkey)
        Next
        active.Clear()
        Conflicts.Clear()
        Dim number = 1000
        For Each mapping In mappings
            If RegisterHotKey(source.Handle, number, CUInt(mapping.Modifiers) Or NoRepeat, CUInt(mapping.KeyCode)) Then
                active.Add(number, mapping.Id)
            Else
                Conflicts.Add(mapping.Id)
            End If
            number += 1
        Next
    End Sub

    Public Function RouteVolume(enabled As Boolean) As Boolean
        If enabled = redirectsVolume Then Return True
        For code = MuteKey To UpKey
            If Not enabled Then
                UnregisterHotKey(source.Handle, code)
            ElseIf Not RegisterHotKey(source.Handle, code, If(code = MuteKey, NoRepeat, 0UI), CUInt(code)) Then
                For registered = MuteKey To code - 1
                    UnregisterHotKey(source.Handle, registered)
                Next
                Return False
            End If
        Next
        redirectsVolume = enabled
        Return True
    End Function

    Private Function HandleMessage(hwnd As IntPtr, msg As Integer, wParam As IntPtr,
                                   lParam As IntPtr, ByRef handled As Boolean) As IntPtr
        If msg <> WmHotkey Then Return IntPtr.Zero
        Dim id = CInt(wParam)
        If active.ContainsKey(id) Then
            handled = True
            RaiseEvent Selected(active(id))
        ElseIf redirectsVolume AndAlso id >= MuteKey AndAlso id <= UpKey Then
            handled = True
            RaiseEvent VolumeCommand(If(id = MuteKey, 0, If(id = UpKey, 1, -1)))
        End If
        Return IntPtr.Zero
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        Bind(Array.Empty(Of Binding)())
        RouteVolume(False)
        source.RemoveHook(AddressOf HandleMessage)
    End Sub
End Class
