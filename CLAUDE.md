# KM Maestro — notes for Claude Code

Loupedeck plugin (Logi Actions SDK, C#, .NET 10) that runs Keyboard Maestro macros from a Loupedeck CT / Live / Live S. **Mac only** (the package has only `pluginFolderMac`). Sibling of the other "Maestro" plugins (SplitCamMaestro, PowerPointMaestro, KeynoteMaestro): same project layout, helpers and build steps.

## Layout

- `src/KeyboardMaestro/Km.cs` — everything that talks to KM: library reading, running macros, polling variables, logging.
- `src/Actions/` — the four actions: `RunMacroCommand`, `MacroBrowserFolder`, `MacroDial`, `VariableButton`, plus `MacroPicker` (the shared Group/Macro dropdowns).
- `src/Helpers/Icons.cs` — all button images are drawn in code (no icon files); `Groups.Macros` is the action-list group.
- `src/package/metadata/` — `LoupedeckPackage.yaml`, `Icon256x256.png`.

## How it talks to Keyboard Maestro

- **Macro list:** `~/Library/Application Support/Keyboard Maestro/Keyboard Maestro Macros.plist`, converted with `plutil -convert xml1 -o -` and parsed as a plist (MacroGroups → Macros; Name, UID, and `IsActive` = false on switched-off groups and macros; the key is absent when they are on). Re-read when the file's mtime changes (checked every second, and whenever a dropdown opens). Works with the editor closed.
- **Running:** `osascript` with the script in `-e` and the UID/parameter as argv: `tell application id "com.stairways.keyboardmaestro.engine" to do script (item 1 of argv) with parameter (item 2 of argv)`. The parameter arrives as `%TriggerValue%`. Negative values like `-1` and `-1000` pass through argv fine (tested).
- **Variables:** `getvariable` for all watched names in one osascript call, once a second, only while the Engine process is running (the plugin never launches KM).
- **Log:** failures and traces go to `~/Library/Logs/KMMaestro.log`; `Km.Trace()` writes a diagnostic line.

## Learned the hard way (all tested on the Mac)

- `do script` **only runs macros that are enabled, in groups that are enabled and active in the front app.** It fails with "found no macros with a matching name". Switched-off macros do NOT run. The plugin now short-circuits known switched-off macros with "Macro is off" / "Group is off".
- **KM imports `.kmmacros` groups switched off.** Test macros fail until the group is switched on.
- **Dial press doesn't work:** `ActionEditorAdjustment(hasReset: true)` — Loupedeck never called `RunCommand` on press (confirmed with a trace). Loupedeck also refuses to drop an `ActionEditorCommand` (Run Macro) onto a dial's press slot. Decision: **no dial press features.** Macro Dial only turns; users put a Run Macro button next to it.
- A plain `PluginDynamicCommand` with one parameter per macro ("Press Macro") did fit on dial presses but was removed: too cluttered (one action-list folder per KM group), and parameters added after load don't show until the plugin reloads.
- Run state (amber/green/red flash) is keyed by **macro UID + parameter**, so two buttons running the same macro with different parameters flash on their own. Dials use the tag `__dial`.
- Dial turns are **coalesced**: one run in flight per macro; ticks that arrive meanwhile are summed and sent as the next `%TriggerValue%`. The busy flag must always be cleared (wrapped in try/catch), or the dial goes dead.
- **Variable polling:** a variable is polled while a button drew it within the last 30 s, and `Km` raises `DisplayChanged` every 4 s so visible buttons redraw and renew that. (Before this, a variable that sat still for 10 s stopped being polled and its button "fell asleep".)
- **Any AppleScript sent to the Engine launches it.** So `EngineRunning()` is checked before every run, poll and variable write; without it, a button press started Keyboard Maestro.
- Every event listener is called through `Raise()` so one failing redraw can't break a run or a poll.
- **Placing one saved action on two buttons shares its settings.** Changing the parameter on one changes both. This is how Loupedeck stores them (one `profileActions` entry in the profile's `ProfileInfo.json`, seen 1 Jan 2027), not a plugin bug. For different parameters, drag a fresh **Run Macro** from the action list each time.
- macOS asks once whether Logi Plugin Service may control Keyboard Maestro Engine (Privacy & Security › Automation).

## Status

Tested working: Run Macro (with and without parameter, labels, group filter, flashes), two buttons running the same macro with different parameters flashing separately, Macro Browser, Variable Button (including after sitting idle for a minute), Macro Dial turns in both directions with the variable display, "Group is off" on a button, switched-off groups dimmed in the Macro Browser, Macro Browser paging (More) with 12 groups, and "Macro missing" on a Run Macro button after its macro is deleted (in the Macro Browser a deleted macro just disappears).

All of this was tested on the device by 1 Jan 2027, including "KM not running" after quitting the Engine.

## Build

```
cd src
dotnet build -c Release
logiplugintool pack ../bin/Release/ ./KMMaestro_1_0.lplug4
logiplugintool verify ./KMMaestro_1_0.lplug4
```

To install a new version (no service restart needed): build Release, pack, verify, then `logiplugintool install ./KMMaestro_1_0.lplug4`. Only Debug builds write the `.link` file, so a Release build doesn't touch Loupedeck. Before a Debug build, move the installed `Plugins/KMMaestro` folder away. If the project is in Documents, macOS may ask whether LogiPluginService may read it, and every plugin waits until that is answered.

Check `~/Library/Application Support/Logi/LogiPluginService/Logs/plugin_logs/`: `enabled 'True'` is good. `enabled 'False'` (written to `Disabled.log`) means it loaded but is switched off. This happens right after `logiplugintool install`: run `open "loupedeck:plugin/KMMaestro/reload"`, which logs `False` once more and then `True` about 5 seconds later. "Plugin package verification failed" is normal for a locally built plugin; it still works.

A debug build links itself into the Logi Plugin Service and reloads it. Reload a running plugin with `open "loupedeck:plugin/KMMaestro/reload"` (Mac).
