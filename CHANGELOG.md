# Changelog

## 1.0 (unreleased)

- First version: Run Macro, Macro Browser, Macro Dial and Variable Button.
- Switched-off macros show "Macro is off" instead of failing with "Macro failed".
- Buttons that run the same macro with different parameters flash on their own.
- A dial can no longer get stuck ignoring turns after a failed redraw; slow runs are logged.
- Macro Dial only turns: dial presses aren't supported (Loupedeck doesn't pass them to actions with a settings form).
- Variable Buttons and dials no longer stop updating after a variable sits unchanged for 10 seconds.
