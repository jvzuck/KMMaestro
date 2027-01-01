namespace Loupedeck.KMMaestroPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    // "Macro Dial": turn a dial to run a Keyboard Maestro macro with %TriggerValue% set to the
    // number of ticks, signed: "1", "3" when turned right, "-1", "-2" when turned left.
    //
    // There is no press action: an adjustment's built-in Reset never reached the plugin when
    // tested, and Loupedeck won't put actions with a settings form on a dial's press. Use a Run
    // Macro button next to the dial instead.
    //
    // Fast turns are added together while the
    // macro is still running, so the dial never queues up dozens of runs.
    //
    // Optionally, the dial shows a global variable's value (e.g. the one the macro changes).
    public class MacroDial : ActionEditorAdjustment
    {
        private const String VariableControl = "variable";
        private const String LabelControl = "label";
        private const String Tag = "__dial";

        private readonly Object _gate = new Object();
        private readonly Dictionary<String, Int32> _pending = new Dictionary<String, Int32>();
        private readonly HashSet<String> _busy = new HashSet<String>();

        public MacroDial()
            : base(hasReset: false)
        {
            this.Name = "MacroDial";
            this.DisplayName = "Macro Dial";
            this.GroupName = Groups.Macros;
            this.Description = "Turn to run a macro with the tick count as %TriggerValue% (1, -1, 3...)";

            this.ActionEditor.AddControlEx(new ActionEditorListbox(MacroPicker.GroupControl, "Group"));
            this.ActionEditor.AddControlEx(new ActionEditorListbox(MacroPicker.MacroControl, "Macro").SetRequired());
            this.ActionEditor.AddControlEx(new ActionEditorTextbox(VariableControl, "Show variable", "Optional. A global Keyboard Maestro variable to show on the dial")
                .SetPlaceholder("Variable name"));
            this.ActionEditor.AddControlEx(new ActionEditorTextbox(LabelControl, "Label", "Optional. Shown instead of the macro's name")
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

        private void Redraw() => this.AdjustmentValueChanged();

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
                e.ActionEditorState.SetDisplayName(MacroPicker.Label(e.ActionEditorState.GetControlValue(LabelControl),
                    e.ActionEditorState.GetControlValue(MacroPicker.MacroControl), "Macro Dial"));
            }
        }

        protected override Boolean ApplyAdjustment(ActionEditorActionParameters actionParameters, Int32 diff)
        {
            if (!actionParameters.TryGetString(MacroPicker.MacroControl, out var uid) || String.IsNullOrEmpty(uid) || diff == 0)
            {
                return false;
            }

            lock (this._gate)
            {
                this._pending[uid] = (this._pending.TryGetValue(uid, out var p) ? p : 0) + diff;
                if (!this._busy.Add(uid))
                {
                    return true; // a run is in flight; it picks these ticks up when it finishes
                }
            }

            Task.Run(() => this.Drain(uid));
            return true;
        }

        // Runs the macro until no ticks are left, one run at a time.
        private void Drain(String uid)
        {
            try
            {
                this.DrainLoop(uid);
            }
            catch (Exception ex)
            {
                // Never leave the dial marked busy, or it would ignore every turn from now on.
                Km.Trace($"Dial run failed: {ex}");
                lock (this._gate)
                {
                    this._busy.Remove(uid);
                    this._pending.Remove(uid);
                }
            }
        }

        private void DrainLoop(String uid)
        {
            while (true)
            {
                Int32 ticks;
                lock (this._gate)
                {
                    ticks = this._pending.TryGetValue(uid, out var p) ? p : 0;
                    this._pending.Remove(uid);
                    if (ticks == 0)
                    {
                        this._busy.Remove(uid);
                        return;
                    }
                }

                Km.Instance.RunMacroAndWait(uid, ticks.ToString(), flash: false, tag: Tag);
            }
        }

        protected override String GetAdjustmentDisplayName(ActionEditorActionParameters actionParameters) => this.LabelFor(actionParameters);

        protected override BitmapImage GetAdjustmentImage(ActionEditorActionParameters actionParameters, Int32 imageWidth, Int32 imageHeight) =>
            this.Image(actionParameters, imageWidth, imageHeight);

        private String LabelFor(ActionEditorActionParameters actionParameters)
        {
            actionParameters.TryGetString(MacroPicker.MacroControl, out var uid);
            actionParameters.TryGetString(LabelControl, out var typed);
            return MacroPicker.Label(typed, uid, "Macro Dial");
        }

        private BitmapImage Image(ActionEditorActionParameters actionParameters, Int32 width, Int32 height)
        {
            actionParameters.TryGetString(MacroPicker.MacroControl, out var uid);
            actionParameters.TryGetString(VariableControl, out var variable);
            var label = this.LabelFor(actionParameters);
            var state = Km.Instance.StateOf(uid, Tag);
            if (state == RunState.Failed)
            {
                return Icons.Tile(width, height, Km.Instance.ErrorOf(uid, Tag) ?? "Failed", Icons.Failed);
            }

            return String.IsNullOrWhiteSpace(variable)
                ? Icons.Tile(width, height, label, Icons.For(state))
                : Icons.Value(width, height, label, Km.Instance.ValueOf(variable), Icons.For(state));
        }
    }
}
