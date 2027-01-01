Imports System.Runtime.InteropServices
Imports Microsoft.Win32.SafeHandles

' Process loopback always includes descendants. Pick each tree once and reject unrelated audio.
Friend NotInheritable Class ProcessTree
    <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
    Private Structure ProcessEntry
        Public Size As Integer
        Public Usage As Integer
        Public Id As Integer
        Public Heap As IntPtr
        Public ModuleId As Integer
        Public Threads As Integer
        Public Parent As Integer
        Public Priority As Integer
        Public Flags As Integer
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=260)>
        Public Name As String
    End Structure

    <DllImport("kernel32.dll")>
    Private Shared Function CreateToolhelp32Snapshot(flags As Integer, pid As Integer) As SafeFileHandle
    End Function

    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode)>
    Private Shared Function Process32First(snapshot As SafeFileHandle, ByRef entry As ProcessEntry) As Boolean
    End Function

    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode, SetLastError:=True)>
    Private Shared Function Process32Next(snapshot As SafeFileHandle, ByRef entry As ProcessEntry) As Boolean
    End Function

    Private ReadOnly parents As New Dictionary(Of Integer, Integer)

    Public Sub New()
        Const processes As Integer = 2
        Const noMoreFiles As Integer = 18
        Using snapshot = CreateToolhelp32Snapshot(processes, 0)
            Dim entry As New ProcessEntry With {.Size = Marshal.SizeOf(Of ProcessEntry)()}
            If snapshot.IsInvalid OrElse Not Process32First(snapshot, entry) Then Throw New InvalidOperationException()
            Do
                parents(entry.Id) = entry.Parent
            Loop While Process32Next(snapshot, entry)
            If Marshal.GetLastWin32Error() <> noMoreFiles Then Throw New InvalidOperationException()
        End Using
    End Sub

    Public Function Root(pid As Integer, targets As HashSet(Of Integer)) As Integer
        Dim selected = 0
        ' Windows may reuse the ID of an exited parent. Bound the walk even for a cycle.
        For depth = 0 To parents.Count
            Dim parent As Integer
            If pid <= 0 OrElse Not parents.TryGetValue(pid, parent) Then Return selected
            If targets.Contains(pid) Then selected = pid
            pid = parent
        Next
        Return -1
    End Function

    Public Function Outputs(selected As Session(), sessions As IEnumerable(Of Session)) As Dictionary(Of Integer, String)
        Dim targets = selected.Select(Function(item) item.Pid).ToHashSet()
        If Root(Environment.ProcessId, targets) <> 0 Then Return Nothing
        Dim result As New Dictionary(Of Integer, String)
        For Each item In selected
            Dim pid = Root(item.Pid, targets)
            If pid <= 0 Then Return Nothing
            If Not result.TryAdd(pid, item.Output) AndAlso result(pid) <> item.Output Then Return Nothing
        Next
        For Each item In sessions
            If item.App.Id <> selected(0).App.Id AndAlso item.Active AndAlso Root(item.Pid, targets) <> 0 Then Return Nothing
        Next
        Return result
    End Function
End Class
