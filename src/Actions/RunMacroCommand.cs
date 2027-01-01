namespace Loupedeck.KMMaestroPlugin
{
    using System;

    // "Run Macro": a button that runs one Keyboard Maestro macro.
    //
    // Pick the macro from the dropdown (optionally narrowed by group). The optional parameter is
    // passed to the macro as %TriggerValue%, so one macro can serve several buttons. The button
    // shows the macro's name (or your label), flashes green when the macro has run and red with a
    // reason if it couldn't.
    public class RunMacroCommand : ActionEditorCommand
    {
        private const String ParameterControl = "parameter";
        private const String LabelControl = "label";

        public RunMacroCommand()
        {
            this.Name = "RunMacro";
            this.DisplayName = "Run Macro";
            this.GroupName = Groups.Macros;
            this.Description = "Run a Keyboard Maestro macro, optionally with a parameter (%TriggerValue%)";

            this.ActionEditor.AddControlEx(new ActionEditorListbox(MacroPicker.GroupControl, "Group"));
            this.ActionEditor.AddControlEx(new ActionEditorListbox(MacroPicker.MacroControl, "Macro").SetRequired());
            this.ActionEditor.AddControlEx(new ActionEditorTextbox(ParameterControl, "Parameter", "Optional. The macro gets it as %TriggerValue%")
                .SetPlaceholder("Optional"));
            this.ActionEditor.AddControlEx(new ActionEditorTextbox(LabelControl, "Button label", "Optional. Shown instead of the macro's name")
                .SetPlaceholder("Macro name"));

            this.ActionEditor.ListboxItemsRequested += this.OnListboxItemsRequested;
            this.ActionEditor.ControlValueChanged += this.OnControlValueChanged;
        }

        protected override Boolean OnLoad()
        {
            Km.Instance.DisplayChanged += this.Redraw;
            Km.Instance.LibraryChanged += this.Redraw;
            return base.OnLoad();
        }

        protected override Boolean OnUnload()
        {
            Km.Instance.DisplayChanged -= this.Redraw;
            Km.Instance.LibraryChanged -= this.Redraw;
            return base.OnUnload();
        }

        private void Redraw() => this.ActionImageChanged();

        private void OnListboxItemsRequested(Object sender, ActionEditorListboxItemsRequestedEventArgs e) =>
            MacroPicker.FillListbox(e, macroOptional: false);

        private void OnControlValueChanged(Object sender, ActionEditorControlValueChangedEventArgs e)
        {
            if (e.ControlName.EqualsNoCase(MacroPicker.GroupControl))
            {
                this.ActionEditor.ListboxItemsChanged(MacroPicker.MacroControl);
            }

            if (e.ControlName.EqualsNoCase(MacroPicker.MacroControl) || e.ControlName.EqualsNoCase(LabelControl))
            {
                var label = MacroPicker.Label(e.ActionEditorState.GetControlValue(LabelControl),
                    e.ActionEditorState.GetControlValue(MacroPicker.MacroControl), "Run Macro");
                e.ActionEditorState.SetDisplayName(label);
            }
        }

        protected override Boolean RunCommand(ActionEditorActionParameters actionParameters)
        {
            if (!actionParameters.TryGetString(MacroPicker.MacroControl, out var uid) || String.IsNullOrEmpty(uid))
            {
                return false;
            }

            actionParameters.TryGetString(ParameterControl, out var parameter);
            Km.Instance.RunMacro(uid, String.IsNullOrEmpty(parameter) ? null : parameter);
            return true;
        }

        protected override BitmapImage GetCommandImage(ActionEditorActionParameters actionParameters, Int32 imageWidth, Int32 imageHeight)
        {
            actionParameters.TryGetString(MacroPicker.MacroControl, out var uid);
            actionParameters.TryGetString(ParameterControl, out var parameter);
            parameter = String.IsNullOrEmpty(parameter) ? null : parameter;
            actionParameters.TryGetString(LabelControl, out var typed);
            var label = MacroPicker.Label(typed, uid, "Run Macro");

            var state = Km.Instance.StateOf(uid, parameter);
            if (state == RunState.Failed)
            {
                return Icons.Tile(imageWidth, imageHeight, Km.Instance.ErrorOf(uid, parameter) ?? "Failed", Icons.Failed);
            }

            var macro = Km.Instance.Find(uid);
            var enabled = macro == null || (macro.Enabled && macro.GroupEnabled);
            return Icons.Tile(imageWidth, imageHeight, label, Icons.For(state, enabled), dim: !enabled && state == RunState.Idle);
        }
    }
}
