# KM Maestro

A Loupedeck plugin that runs [Keyboard Maestro](https://www.keyboardmaestro.com) macros from a Loupedeck CT, Live or Live S. Mac only.

*This is an independent project. It is not made by or affiliated with Stairways Software or Logitech.*

## What it does

KM Maestro adds four actions, under **Keyboard Maestro** in the Loupedeck action list. They work in every profile, whichever app is in front.

| Action | Goes on | What it does |
|---|---|---|
| **Run Macro** | Button | Runs one macro. Pick it from a dropdown, which you can narrow to a single macro group. An optional **Parameter** reaches the macro as `%TriggerValue%`. The button shows the macro's name (or your own label), flashes green when the macro has run, and turns red with the reason if it couldn't. |
| **Macro Browser** | Button (opens a folder) | Your whole library on the device. The first page shows your macro groups, and pressing a group shows its macros. Press a macro to run it. **Back** is top left and **More** pages through long lists. Switched-off groups and macros are dimmed (they can't run until you switch them on). |
| **Macro Dial** | Dial | Each turn runs a macro with the number of ticks as `%TriggerValue%`: `1`, `3` to the right, `-1`, `-2` to the left. The dial can also show a variable's value. The dial's press isn't used: put a **Run Macro** button next to it for a reset or similar. |
| **Variable Button** | Button | Shows a Keyboard Maestro global variable live, such as a counter, a mode or a status that a macro writes. It can also run a macro when pressed. |

The macro lists come straight from Keyboard Maestro's library file, so the editor doesn't need to be open. New and renamed macros appear the next time you open a dropdown or the browser.

## Requirements

- macOS, with **Keyboard Maestro 8 or later** (the Engine must be running)
- **Logi Plugin Service 6.4 or later** (Loupedeck or Logi Options+)
- A Loupedeck CT, Live or Live S

The first time a button runs a macro, macOS asks whether **Logi Plugin Service** may control **Keyboard Maestro Engine**. Click **Allow**. If you clicked Don't Allow, buttons show "Allow in Automation". Turn it on under System Settings › Privacy & Security › Automation › Logi Plugin Service.

## Writing macros for the dial

A dial macro gets the number of ticks in `%TriggerValue%`. For example, this macro moves a global variable `Level` between 0 and 100:

1. **Set Variable** `LevelTicks` to Text `%TriggerValue%`
2. **Set Variable** `Level` to Calculation `MIN(100, MAX(0, Level + LevelTicks))`

Set the dial's **Show variable** to `Level` to see the value as you turn. To reset it, make a second macro, **Level Reset**, with one action: **Set Variable** `Level` to Text `0`, and put it on a **Run Macro** button next to the dial. (Loupedeck doesn't let actions with a settings form go on a dial's press.)

When you turn the dial fast, ticks that arrive while the macro is still running are added together and sent in the next run, as `4` for example. So a slow macro never builds up a queue of runs.

## Tips

- **One macro, many buttons.** Give several Run Macro buttons the same macro with different parameters (`1`, `2`, `next`, `previous`), and branch on `%TriggerValue%` inside the macro.
- **Loupedeck-only macros** can live in their own group with no triggers. Keyboard Maestro only runs macros that are switched on, in groups that are switched on and active in the app in front, so keep that group on, and set it to be available in all applications.
- **Imported groups arrive switched off.** After importing a `.kmmacros` file, switch its group on before using it from the Loupedeck.
- Variables are read about once a second while they're on screen, and straight after any macro the plugin runs. The plugin never launches Keyboard Maestro itself.

## Install

Download the latest `KMMaestro_x_y.lplug4` from [Releases](../../releases) and double-click it.

## Building from source

Requires the .NET 10 SDK and the Logi Plugin Service 6.4 or later.

```
cd src
dotnet build -c Release
logiplugintool pack ../bin/Release/ ./KMMaestro_1_0.lplug4
logiplugintool verify ./KMMaestro_1_0.lplug4
```

A debug build links itself into the Logi Plugin Service and reloads the plugin, the same way as the other Maestro plugins.

## Troubleshooting

Failures go to `~/Library/Logs/KMMaestro.log` (newest at the end), with Keyboard Maestro's full error message. Please attach it when you report a problem. It can contain the names and parameters of your macros, and problem reports on GitHub are public, so look through it and remove anything private first.

| Button says | Meaning |
|---|---|
| Allow in Automation | macOS blocked the plugin: see Requirements above |
| KM not running | Start Keyboard Maestro (the Engine runs in the background once it's been started) |
| Macro is off / Group is off | Switch it on in the Keyboard Maestro editor |
| Off or not active | The macro is off, was deleted, or its group isn't available in the app in front |
| Macro missing | The macro was deleted, or moved out of the library |
| Timed out | The macro ran longer than a minute, or Keyboard Maestro is showing a dialog |

## License

MIT. See [LICENSE](LICENSE).
