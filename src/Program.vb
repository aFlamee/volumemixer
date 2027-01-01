Imports System.Threading
Imports System.Windows

Friend Module Program
    <STAThread>
    Public Sub Main(args As String())
        If args.FirstOrDefault() = Helium.Origin Then
            Helium.ForwardAsync().GetAwaiter().GetResult()
            Return
        End If
        Dim first As Boolean
        Using openRequest As New EventWaitHandle(False, EventResetMode.AutoReset, "Local\Volumemixer.Show", first)
            If Not first Then
                If Not args.Contains("--tray") Then openRequest.Set()
                Return
            End If

            ' A small always-on-top panel does not need its own Direct3D device.
            Media.RenderOptions.ProcessRenderMode = Interop.RenderMode.SoftwareOnly
            Dim app As New Application With {.ShutdownMode = ShutdownMode.OnMainWindowClose}
            app.Resources = New ResourceDictionary With {.Source = New Uri("src/Theme.xaml", UriKind.Relative)}
            Dim window As New MainWindow()
            app.MainWindow = window
            Dim registration = ThreadPool.RegisterWaitForSingleObject(openRequest,
                Sub(state, timedOut) app.Dispatcher.BeginInvoke(Sub() window.Restore()),
                Nothing, Timeout.Infinite, False)
            If args.Contains("--tray") Then
                Dim handle = New Interop.WindowInteropHelper(window).EnsureHandle()
            Else
                window.Show()
            End If
            app.Run()
            registration.Unregister(Nothing)
        End Using
    End Sub
End Module
