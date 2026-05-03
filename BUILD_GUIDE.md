# CustomRolesMod - Bau- und Installationsanleitung

Diese Anleitung erklärt dir Schritt für Schritt, wie du die Mod kompilierst und auf deinem Impostor-Server installierst.

## 1. Kompilieren (DLL erstellen)

Um aus dem C# Code eine funktionsfähige `.dll` Datei zu machen, benötigst du das **.NET SDK** (Version 8.0 oder höher).

1. Öffne ein Terminal (Eingabeaufforderung oder PowerShell) im Hauptordner des Projekts.
2. Führe den folgenden Befehl aus:
   ```bash
   dotnet build -c Release
   ```
3. Nach Abschluss des Vorgangs findest du die fertige Datei hier:
   `bin/Release/net8.0/CustomRolesMod.dll`

## 2. Installation auf dem Server

1. Navigiere in das Hauptverzeichnis deines **Impostor Servers**.
2. Suche dort nach dem Ordner `plugins`. Falls dieser nicht existiert, erstelle ihn einfach.
3. Kopiere die Datei `CustomRolesMod.dll` (aus Schritt 1) direkt in diesen `plugins` Ordner.

## 3. Server-Konfiguration anpassen

Damit der Server die Mod auch wirklich lädt, musst du sicherstellen, dass der Plugin-Pfad in der `config.json` korrekt hinterlegt ist.

1. Öffne die Datei `config.json` in deinem Impostor-Server-Ordner.
2. Suche nach dem Abschnitt `"PluginLoader"`. Er sollte wie folgt aussehen (bzw. angepasst werden):

   ```json
   {
     "Server": { ... },
     "PluginLoader": {
       "Paths": [
         "plugins"
       ],
       "LibraryPaths": []
     }
   }
   ```
   *Hinweis: Wenn du die DLL direkt in den `plugins` Ordner gelegt hast, reicht der Eintrag `"plugins"` unter `"Paths"` aus.*

## 4. Neustart und Test

1. Starte deinen Impostor Server neu.
2. Achte auf die Konsolenausgabe. Dort sollte eine Meldung wie `[INFO] CustomRolesMod is being enabled.` erscheinen.
3. Starte Among Us und teste die Rollen!

### Rollen-Befehle:
- **Schildwächter:** Tippe `/s` im Chat und bleibe für 0,5 Sekunden komplett stehen. Der Schild hält nun für 5 Sekunden oder bis zum ersten Angriff.
- **Illusionist:** Nutze die Sabotage der Kommunikation, um dich für 10 Sekunden in ein zufälliges Crewmitglied zu verwandeln.
