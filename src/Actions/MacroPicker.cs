namespace Loupedeck.KMMaestroPlugin
{
    using System;
    using System.Linq;

    // The "Group" and "Macro" dropdowns shared by every action that runs a macro.
    // Picking a group narrows the Macro list to that group, which keeps big libraries usable.
    // The list is re-read from Keyboard Maestro's library each time the dropdown opens, so new
    // macros show up without restarting anything.
    internal static class MacroPicker
    {
        public const String GroupControl = "group";
        public const String MacroControl = "macro";
        public const String AllGroups = "__all";

        // Fills the Group and Macro dropdowns. Returns true if the request was for one of them.
        public static Boolean FillListbox(ActionEditorListboxItemsRequestedEventArgs e, Boolean macroOptional)
        {
            if (e.ControlName.EqualsNoCase(GroupControl))
            {
                Km.Instance.ReloadIfChanged();
                e.AddItem(AllGroups, "All groups", "Show every macro");
                foreach (var g in Km.Instance.Groups)
                {
                    e.AddItem(g.Uid, g.Enabled ? g.Name : g.Name + " (off)", $"{g.Macros.Count} macros");
                }

                var current = e.ActionEditorState.GetControlValue(GroupControl);
                e.SetSelectedItemName(String.IsNullOrEmpty(current) ? AllGroups : current);
                return true;
            }

            if (e.ControlName.EqualsNoCase(MacroControl))
            {
                Km.Instance.ReloadIfChanged();
                var group = e.ActionEditorState.GetControlValue(GroupControl);
                var all = String.IsNullOrEmpty(group) || group == AllGroups;
                if (macroOptional)
                {
                    e.AddItem("", "(none)", "Don't run a macro");
                }

                foreach (var g in Km.Instance.Groups.Where(g => all || g.Uid == group))
                {
                    foreach (var m in g.Macros)
                    {
                        var name = all ? $"{g.Name} ▸ {m.Name}" : m.Name;
                        e.AddItem(m.Uid, m.Enabled ? name : name + " (off)", m.Group);
                    }
                }

                var current = e.ActionEditorState.GetControlValue(MacroControl);
                if (!String.IsNullOrEmpty(current))
                {
                    e.SetSelectedItemName(current);
                }

                return true;
            }

            return false;
        }

        // The label a button gets: what you typed, else the macro's name.
        public static String Label(String typed, String uid, String fallback)
        {
            if (!String.IsNullOrWhiteSpace(typed))
            {
                return typed.Trim();
            }

            var m = Km.Instance.Find(uid);
            return m?.Name ?? (String.IsNullOrEmpty(uid) ? fallback : "Macro missing");
        }
    }
}
