# Chaos Gate Area Notebook
A plugin for the Chaos Gate launcher for .Hack Epitaph.

Allows the user to save areas they have previously went to, add comments to the areas they have been to and have a list of reminders.

## Install

1. Close Epitaph.
2. Download `ChaosGateAreaNotebook-0.7.4.zip` from Releases, not the "Source code" download.
3. Extract it into the `plugins-available` folder inside your ChaosGate folder. You should have `plugins-available\ChaosGateAreaNotebook\ChaosGateAreaNotebook.dll`.
4. Start the game through ChaosGate and press Insert.
5. In Settings > General > Sources, turn on Local plugins.
6. In All plugins, install and enable Chaos Gate Area Notebook.

Press F7 for the plugin's settings.

## Building from Source

You need the .NET 8 SDK and a copy of ChaosGate.

Run this in the folder that contains `ChaosGateAreaNotebook.csproj`:

```powershell
dotnet build -c Release -p:ChaosGateDir="C:\Path\To\ChaosGate"
```

`ChaosGateDir` is your main ChaosGate folder, the one with `framework` inside.

`ChaosGateAreaNotebook.dll` and `plugin.json` are created in `bin\Release\net8.0-windows`. To install your build, close Epitaph and copy both files into `plugins-available\ChaosGateAreaNotebook`.
