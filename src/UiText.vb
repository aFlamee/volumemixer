Friend Class UiText
    Public ReadOnly Property Back As String
    Public ReadOnly Property Settings As String
    Public ReadOnly Property Hide As String
    Public ReadOnly Property CollapseMixer As String
    Public ReadOnly Property MoveLogo As String
    Public ReadOnly Property OpenMixer As String
    Public ReadOnly Property Quit As String
    Public ReadOnly Property NoDevice As String
    Public ReadOnly Property NoPlayback As String
    Public ReadOnly Property Inactive As String
    Public ReadOnly Property Mute As String
    Public ReadOnly Property Unmute As String
    Public ReadOnly Property Language As String
    Public ReadOnly Property AddApp As String
    Public ReadOnly Property AppFilter As String
    Public ReadOnly Property ClearHotkey As String
    Public ReadOnly Property PressKey As String
    Public ReadOnly Property TryAnotherKey As String
    Public ReadOnly Property InUse As String
    Public ReadOnly Property ControlKey As String
    Public ReadOnly Property StepSize As String
    Public ReadOnly Property SmallerSteps As String
    Public ReadOnly Property LargerSteps As String
    Public ReadOnly Property StartWithWindows As String
    Public ReadOnly Property HeliumTabs As String
    Public ReadOnly Property OpenExtension As String
    Public ReadOnly Property Extension As String
    Public ReadOnly Property Connected As String
    Public ReadOnly Property HotkeyConflict As String
    Public ReadOnly Property VolumeConflict As String
    Public ReadOnly Property BoostUnavailable As String
    Public ReadOnly Property TabBoostUnavailable As String
    Public ReadOnly Property SaveFailed As String
    Public ReadOnly Property StartupUnavailable As String
    Public ReadOnly Property ExtensionUnavailable As String
    Private ReadOnly systemSounds As String
    Private ReadOnly percentSign As String

    Public Sub New(language As String)
        Dim de = language = "de"
        Back = If(de, "Zurück", "Back")
        Settings = If(de, "Einstellungen", "Settings")
        Hide = If(de, "In den Infobereich", "Hide in system tray")
        CollapseMixer = If(de, "Mixer einklappen", "Collapse Mixer")
        MoveLogo = If(de, "Klicken zum Öffnen, ziehen zum Verschieben", "Click to open Mixer, drag to move")
        OpenMixer = If(de, "Mixer öffnen", "Open Mixer")
        Quit = If(de, "Beenden", "Quit")
        NoDevice = If(de, "Kein Ausgabegerät", "No output device")
        NoPlayback = If(de, "Keine Wiedergabe", "Nothing playing")
        Inactive = If(de, "Inaktiv", "Inactive")
        Mute = If(de, "Stumm", "Mute")
        Unmute = If(de, "Ton an", "Unmute")
        systemSounds = If(de, "Systemtöne", "System sounds")
        percentSign = If(de, " %", "%")

        Me.Language = If(de, "Sprache", "Language")
        AddApp = If(de, "App hinzufügen", "Add app")
        AppFilter = If(de, "Anwendungen (*.exe)", "Applications (*.exe)") & "|*.exe"
        ClearHotkey = If(de, "Belegung löschen", "Clear hotkey")
        PressKey = If(de, "Taste drücken", "Press a key")
        TryAnotherKey = If(de, "Andere Taste", "Try another key")
        InUse = If(de, "Bereits belegt", "Already in use")
        ControlKey = If(de, "Strg", "Ctrl")
        StepSize = If(de, "Schrittweite", "Step size")
        SmallerSteps = If(de, "Kleinere Schritte", "Decrease step size")
        LargerSteps = If(de, "Größere Schritte", "Increase step size")
        StartWithWindows = If(de, "Mit Windows starten", "Start with Windows")
        HeliumTabs = If(de, "Helium-Tabs", "Helium tabs")
        OpenExtension = If(de, "Helium-Erweiterung öffnen", "Open Helium extension")
        Extension = If(de, "Erweiterung", "Extension")
        Connected = If(de, "Verbunden", "Connected")

        HotkeyConflict = If(de, "Hotkey bereits belegt", "Hotkey already in use")
        VolumeConflict = If(de, "Lautstärketasten bereits belegt", "Volume keys already in use")
        BoostUnavailable = If(de, "Verstärkung nicht verfügbar", "Volume boost unavailable")
        TabBoostUnavailable = If(de, "Dieser Tab unterstützt keine Verstärkung", "This tab doesn't support volume boost")
        SaveFailed = If(de, "Speichern fehlgeschlagen", "Couldn't save settings")
        StartupUnavailable = If(de, "Autostart nicht verfügbar", "Couldn't change the startup setting")
        ExtensionUnavailable = If(de, "Erweiterung nicht verfügbar", "Couldn't open the Helium extension")
    End Sub

    Public Function DisplayName(id As String, name As String) As String
        Return If(id = Channel.Sounds, systemSounds, name)
    End Function

    Public Function Percent(value As Integer) As String
        Return value.ToString() & percentSign
    End Function
End Class
