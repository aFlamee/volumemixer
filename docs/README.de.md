# <img src="../assets/icon.svg" width="38" height="38" alt=""> Volume Mixer

[Download für Windows x64](https://github.com/aFlamee/volumemixer/releases/latest/download/Mixer-Portable.zip) · [English](../README.md)

Ich habe Mixer für meine Keychron V6 Max und meinen Helium-Browser gebaut. Beim Spielen wollte ich Discord leiser drehen, ohne die Lautstärke des Spiels zu ändern. Dafür nutze ich die vier Tasten neben dem Drehknopf. Die Regler funktionieren auch mit der Maus oder den normalen Windows-Lautstärketasten.

Entpacke die ZIP-Datei und starte **Mixer.exe**. Die portable Ausgabe enthält die .NET-Laufzeit.

Mixer startet auf Englisch. Klicke auf das Zahnrad und wähle unter **Language** die Option **Deutsch**. Die Sprache wechselt sofort. Mixer merkt sich deine Auswahl für den nächsten Start.

Mixer regelt die Lautstärke einzelner Apps unter Windows 10 und 11. Das Fenster bleibt über normalen Desktopfenstern. Windows kann exklusiven Vollbildspielen und geschützten Systemdialogen Vorrang geben.

## Lautstärke einstellen

Ziehe den Regler oder drehe das Mausrad darüber. Die kleinen Striche markieren jeweils 10 Prozentpunkte. Der Regler rastet erst weniger als 0,72 Prozentpunkte vor oder hinter einem Strich ein. Mit **Umschalt + Mausrad** oder den **Pfeiltasten** änderst du den Wert um einen Punkt.

Der orangegelbe Bereich reicht von 100 bis 200 %. Bei 200 % verdoppelt Mixer die Signalamplitude leiser Passagen. Das entspricht etwa 6 dB mehr Pegel. Mixer begrenzt laute Spitzen. **System** und **Systemtöne** enden bei 100 %.

Für die Verstärkung muss die App gerade Ton ausgeben. Mixer verarbeitet den Ton der ausgewählten App lokal und gibt ihn über dasselbe Gerät aus. Dadurch kann eine kurze Verzögerung entstehen. Wenn Windows die App nicht getrennt erfassen kann, bleibt die Verstärkung aus.

Während der Verstärkung zeigt der Windows-Lautstärkemixer für die App einen Wert nahe null an. Änderst du ihn dort, endet die Verstärkung. Beim Beenden stellt Mixer den vorherigen Pegel wieder her. Nach einem Absturz liest er ihn beim nächsten Start aus `%LOCALAPPDATA%\Volumemixer\audio-restore.json`.

## Drehknopf der Keychron V6 Max

| Taste | Windows | Voreinstellung |
|---|---|---|
| ○ Kreis | F13 | Spotify |
| △ Dreieck | F14 | Discord |
| □ Quadrat | F15 | Helium |
| × Kreuz | F16 | System |

Drücke eine Taste oder klicke im Mixer auf einen App-Namen. Die grüne Zeile zeigt, welche Lautstärke der Drehknopf regelt. Drücke den Knopf zum Stummschalten. Ein zweiter Druck auf die gewählte Symboltaste schaltet zurück auf **System**. Die Tabelle zeigt die Belegung vor eigenen Änderungen.

Während eine App ausgewählt ist, steuern auch andere Windows-Lautstärketasten diese App. Hat sie noch keine Audiositzung, bleibt die Gesamtlautstärke beim Drehen unverändert. Mixer startet die App nicht selbst.

## Tasten ändern

1. Öffne das Zahnrad.
2. Klicke neben der App auf die Tastenbelegung und drücke die gewünschte Taste oder Kombination. Mit **Esc** brichst du ab.
3. Lösche eine Belegung über das kleine **×** rechts daneben. Über **+** kannst du auch eine EXE ohne laufende Wiedergabe auswählen.

Die Schrittweite liegt zwischen 1 und 10 Prozentpunkten. Einzeltasten zum Schreiben bleiben frei. Die Symboltasten verwenden die auf dieser V6 Max ausgelesenen Tastencodes. Mixer ändert die Tastaturfirmware nicht.

## Helium-Tabs getrennt regeln

Ohne Erweiterung steuert der Helium-Regler den gesamten Browser. Für einzelne Tabs lädst du einmal die mitgelieferte Erweiterung.

1. Klicke in **Einstellungen** neben **Helium-Tabs** auf **Erweiterung**. Mixer öffnet den Ordner im Explorer.
2. Öffne in Helium `chrome://extensions` und aktiviere den **Entwicklermodus**.
3. Wähle **Entpackte Erweiterung laden** und öffne den Ordner `%LOCALAPPDATA%\Volumemixer\Helium`.
4. Lade bereits offene Medienseiten neu. Starte die Wiedergabe und wähle den Tab unter Helium im Mixer.

Die Erweiterung verwendet die Sprache von Helium. Bei anderen Sprachen als Deutsch und Englisch erscheint sie auf Englisch. Um eine vorhandene Installation zu aktualisieren, wiederhole Schritt 1 und lade die Erweiterung in Helium neu.

Tab-Regler ändern die Lautstärke der Audio- und Videoelemente auf der Seite. Der gemeinsame Helium-Regler wirkt zusätzlich auf alle Tabs. Reine Web-Audio-Quellen, geschützte Browserseiten und private Fenster haben keinen eigenen Regler. Nach einem Neustart des Mixers kannst du über das Erweiterungssymbol die Verbindung erneuern.

Für Werte über 100 % nutzt die Erweiterung Web Audio. Kopiergeschützte Medien, Live-Streams über `srcObject` und externe Medien ohne passende Freigabe lassen sich im Tab nur bis 100 % regeln.

Die Erweiterung erkennt Wiedergabe auf HTTP- und HTTPS-Seiten. Sie übergibt Tab-ID, Titel, Lautstärke, Stummstatus, Befehlsnummer und den Status der Verstärkung lokal an Mixer. Mixer speichert keine Tab-Titel. Er nutzt Native Messaging und eine Windows-Pipe im aktuellen Benutzerkonto.

## Fenster und Start

Ziehe die Titelleiste, um das Fenster zu verschieben. **×** legt Mixer in den Infobereich. Ein Klick auf das Symbol öffnet das Fenster. Zum vollständigen Beenden öffne das Kontextmenü des Symbols und wähle **Beenden**.

**Mit Windows starten** startet Mixer nach der Anmeldung im Infobereich. Die Option ist anfangs aus. Mixer speichert Sprache, Fensterposition, Tasten und Schrittweite in `%LOCALAPPDATA%\Volumemixer\settings.json`.

## Bauen und testen

Du brauchst Windows x64 und das .NET 8 SDK. Im Projektordner baut der erste Befehl die kleine EXE für Rechner mit .NET 8 Desktop Runtime. Der zweite erstellt die eigenständige Ausgabe mit Laufzeit.

```powershell
dotnet publish Mixer.vbproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
dotnet publish Mixer.vbproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:RuntimeFrameworkVersion=8.0.34 -o dist\Portable
```

Der Audiotest benötigt ein aktives Standardausgabegerät. Ein eigener Prozess spielt ein 20-Hz-Signal bei −114 dBFS ab. Der Test misst die Ausgabe bei 101, 150 und 200 %. Er prüft außerdem alle Reglerwerte, Stummschaltung, externe Pegeländerungen, die Wiederherstellung und die unveränderte Systemlautstärke.

```powershell
dotnet run --project tests\Mixer.Checks.vbproj -c Release
```

Mixer und die Erweiterung stehen unter der [MIT-Lizenz](../LICENSE). Die Audioanbindung verwendet [NAudio.Wasapi](../assets/NAudio-Lizenz.txt). Die eingebetteten Schriften basieren auf [Manrope](../assets/Manrope-Lizenz.txt).
