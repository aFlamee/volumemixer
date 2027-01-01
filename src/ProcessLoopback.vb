Imports System.Runtime.InteropServices
Imports NAudio.CoreAudioApi
Imports NAudio.CoreAudioApi.Interfaces
Imports NAudio.Wasapi.CoreAudioApi.Interfaces

' Activate the Windows process loopback device for one process tree, never for the whole desktop.
<ComVisible(True), ClassInterface(ClassInterfaceType.None)>
Public NotInheritable Class ProcessLoopback
    Implements IActivateAudioInterfaceCompletionHandler

    <StructLayout(LayoutKind.Sequential)>
    Private Structure VariantBlob
        Public TypeAndReserved As Long
        Public Length As Integer
        Public Data As IntPtr
    End Structure

    <DllImport("Mmdevapi.dll", ExactSpelling:=True, CharSet:=CharSet.Unicode)>
    Private Shared Function ActivateAudioInterfaceAsync(path As String, ByRef iid As Guid,
        ByRef parameters As VariantBlob, handler As IActivateAudioInterfaceCompletionHandler,
        ByRef operation As IActivateAudioInterfaceAsyncOperation) As Integer
    End Function

    Private ReadOnly ready As New TaskCompletionSource(Of IAudioClient)(TaskCreationOptions.RunContinuationsAsynchronously)

    Public Sub Finished(operation As IActivateAudioInterfaceAsyncOperation) Implements IActivateAudioInterfaceCompletionHandler.ActivateCompleted
        Try
            Dim hr As Integer
            Dim result As Object = Nothing
            operation.GetActivateResult(hr, result)
            Marshal.ThrowExceptionForHR(hr)
            ready.TrySetResult(DirectCast(result, IAudioClient))
        Catch ex As Exception
            ready.TrySetException(ex)
        End Try
    End Sub

    Public Function Activate(pid As Integer) As AudioClient
        Dim iid = GetType(IAudioClient).GUID
        Dim memory = Marshal.AllocCoTaskMem(12)
        Dim operation As IActivateAudioInterfaceAsyncOperation = Nothing
        Try
            ' AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK, PID, INCLUDE_TARGET_PROCESS_TREE.
            Marshal.Copy({1, pid, 0}, 0, memory, 3)
            Dim parameters As New VariantBlob With {.TypeAndReserved = 65, .Length = 12, .Data = memory}
            Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync("VAD\Process_Loopback", iid, parameters, Me, operation))
            Return New AudioClient(ready.Task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult())
        Finally
            ' Windows retains the capture client until its private activation operation is released.
            If operation IsNot Nothing Then Marshal.FinalReleaseComObject(operation)
            Marshal.FreeCoTaskMem(memory)
        End Try
    End Function
End Class
