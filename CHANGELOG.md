# Changelog

## 1.0 (unreleased)

- First version: Run Macro, Macro Browser, Macro Dial and Variable Button.
- Switched-off macros and groups are recognized: buttons show "Macro is off" or "Group is off", the Macro Browser dims them, and the dropdowns mark them "(off)".
- Pressing a button while the Keyboard Maestro Engine isn't running shows "KM not running" instead of launching it.
- Buttons that run the same macro with different parameters flash on their own.
- A dial can no longer get stuck ignoring turns after a failed redraw; slow runs are logged.
- Macro Dial only turns: dial presses aren't supported (Loupedeck doesn't pass them to actions with a settings form).
- Variable Buttons and dials no longer stop updating after a variable sits unchanged for 10 seconds.
