namespace Loupedeck.KMMaestroPlugin
{
    using System;

    // "Variable Button": a button that shows a Keyboard Maestro global variable live, and can run
    // a macro when pressed. Useful for counters, a current mode ("Edit" / "Review"), a timer, or a
    // status that a macro writes.
    //
    // The value is read about once a second while the button is on screen, and right after any
    // macro the plugin runs. The plugin never launches Keyboard Maestro to read it.
    public class VariableButton : ActionEditorCommand
    {
        private const String VariableControl = "variable";
        private const String ParameterControl = "parameter";
        private const String LabelControl = "label";

        public VariableButton()
        {
            this.Name = "VariableButton";
            this.DisplayName = "Variable Button";
            this.GroupName = Groups.Macros;
            this.Description = "Show a Keyboard Maestro variable on a button, and optionally run a macro when pressed";

            this.ActionEditor.AddControlEx(new ActionEditorTextbox(VariableControl, "Variable", "The global variable to show").SetRequired()
                .SetPlaceholder("Variable name"));
            this.ActionEditor.AddControlEx(new ActionEditorTextbox(LabelControl, "Label", "Optional. Shown above the value")
                .SetPlaceholder("Variable name"));
            this.ActionEditor.AddControlEx(new ActionEditorListbox(MacroPicker.GroupControl, "Group"));
            this.ActionEditor.AddControlEx(new ActionEditorListbox(MacroPicker.MacroControl, "Macro on press"));
            this.ActionEditor.AddControlEx(new ActionEditorTextbox(ParameterControl, "Parameter", "Optional. The macro gets it as %TriggerValue%")
                .SetPlaceholder("Optional"));

            this.ActionEditor.ListboxItemsRequested += this.OnListboxItemsRequested;
            this.ActionEditor.ControlValueChanged += this.OnControlValueChanged;
        }

        protected override Boolean OnLoad()
        {
            Km.Instance.DisplayChanged += this.Redraw;
            return base.OnLoad();
        }

        protected override Boolean OnUnload()
        {
            Km.Instance.DisplayChanged -= this.Redraw;
            return base.OnUnload();
        }

        private void Redraw() => this.ActionImageChanged();

        private void OnListboxItemsRequested(Object sender, ActionEditorListboxItemsRequestedEventArgs e) =>
            MacroPicker.FillListbox(e, macroOptional: true);

        private void OnControlValueChanged(Object sender, ActionEditorControlValueChangedEventArgs e)
        {
            if (e.ControlName.EqualsNoCase(MacroPicker.GroupControl))
            {
                this.ActionEditor.ListboxItemsChanged(MacroPicker.MacroControl);
            }

            if (e.ControlName.EqualsNoCase(VariableControl) || e.ControlName.EqualsNoCase(LabelControl))
            {
                var label = e.ActionEditorState.GetControlValue(LabelControl);
                var variable = e.ActionEditorState.GetControlValue(VariableControl);
                e.ActionEditorState.SetDisplayName(!String.IsNullOrWhiteSpace(label) ? label.Trim()
                    : !String.IsNullOrWhiteSpace(variable) ? variable.Trim() : "Variable Button");
            }
        }

        protected override Boolean RunCommand(ActionEditorActionParameters actionParameters)
        {
            if (!actionParameters.TryGetString(MacroPicker.MacroControl, out var uid) || String.IsNullOrEmpty(uid))
            {
                return true; // display only
            }

            actionParameters.TryGetString(ParameterControl, out var parameter);
            Km.Instance.RunMacro(uid, String.IsNullOrEmpty(parameter) ? null : parameter);
            return true;
        }

        protected override BitmapImage GetCommandImage(ActionEditorActionParameters actionParameters, Int32 imageWidth, Int32 imageHeight)
        {
            actionParameters.TryGetString(VariableControl, out var variable);
            actionParameters.TryGetString(LabelControl, out var label);
            actionParameters.TryGetString(MacroPicker.MacroControl, out var uid);
            actionParameters.TryGetString(ParameterControl, out var parameter);
            parameter = String.IsNullOrEmpty(parameter) ? null : parameter;

            var state = String.IsNullOrEmpty(uid) ? RunState.Idle : Km.Instance.StateOf(uid, parameter);
            if (state == RunState.Failed)
            {
                return Icons.Tile(imageWidth, imageHeight, Km.Instance.ErrorOf(uid, parameter) ?? "Failed", Icons.Failed);
            }

            var shownLabel = String.IsNullOrWhiteSpace(label) ? variable : label;
            return Icons.Value(imageWidth, imageHeight, shownLabel, Km.Instance.ValueOf(variable), Icons.For(state));
        }
    }
}
