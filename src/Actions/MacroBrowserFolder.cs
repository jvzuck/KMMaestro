namespace Loupedeck.KMMaestroPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    // "Macro Browser": one button that opens your whole Keyboard Maestro library on the device.
    //
    //   First page:  one button per macro group (switched-off groups are dimmed).
    //   In a group:  one button per macro; press to run it.
    //   Top-left:    Exit on the first page, Back inside a group.
    //   Long lists:  10 per page plus a "More" button that pages through.
    //
    // It follows the library as you edit it in Keyboard Maestro.
    public class MacroBrowserFolder : PluginDynamicFolder
    {
        private const Int32 Slots = 12;
        private const String BackId = "__back";
        private const String MoreId = "__more";

        private String _group;
        private Int32 _page;
        private Boolean _subscribed;
        private List<String> _shown = new List<String>();

        public MacroBrowserFolder()
        {
            // The docs ask for parameters only in the constructor.
            this.DisplayName = "Macro Browser";
            this.GroupName = Groups.Macros;
        }

        public override PluginDynamicFolderNavigation GetNavigationArea(DeviceType _) => PluginDynamicFolderNavigation.None;

        public override BitmapImage GetButtonImage(PluginImageSize imageSize) => Icons.Tile(imageSize, "KM Macros", Icons.Folder);

        public override Boolean Activate()
        {
            if (!this._subscribed)
            {
                this._subscribed = true;
                Km.Instance.LibraryChanged += () => this.ButtonActionNamesChanged();
                Km.Instance.DisplayChanged += () =>
                {
                    foreach (var id in this._shown.ToList())
                    {
                        this.CommandImageChanged(id);
                    }
                };
            }

            this._group = null;
            this._page = 0;
            Km.Instance.ReloadIfChanged();
            return base.Activate();
        }

        private List<String> Items()
        {
            var groups = Km.Instance.Groups;
            if (this._group == null)
            {
                return groups.Select(g => "g:" + g.Uid).ToList();
            }

            var group = groups.FirstOrDefault(g => g.Uid == this._group);
            return group == null ? new List<String>() : group.Macros.Select(m => "m:" + m.Uid).ToList();
        }

        public override IEnumerable<String> GetButtonPressActionNames(DeviceType deviceType)
        {
            var items = this.Items();
            var names = new List<String>
            {
                this._group == null ? PluginDynamicFolder.NavigateUpActionName : this.CreateCommandName(BackId),
            };

            List<String> page;
            var room = Slots - 1;
            if (items.Count <= room)
            {
                page = items;
                names.AddRange(page.Select(id => this.CreateCommandName(id)));
            }
            else
            {
                var perPage = room - 1;
                var pages = (items.Count + perPage - 1) / perPage;
                this._page %= pages;
                page = items.Skip(this._page * perPage).Take(perPage).ToList();
                names.AddRange(page.Select(id => this.CreateCommandName(id)));
                names.Add(this.CreateCommandName(MoreId));
            }

            this._shown = page;
            return names;
        }

        public override void RunCommand(String actionParameter)
        {
            if (actionParameter == null)
            {
                return;
            }

            if (actionParameter == BackId)
            {
                this._group = null;
                this._page = 0;
                this.ButtonActionNamesChanged();
            }
            else if (actionParameter == MoreId)
            {
                this._page++;
                this.ButtonActionNamesChanged();
            }
            else if (actionParameter.StartsWith("g:"))
            {
                this._group = actionParameter.Substring(2);
                this._page = 0;
                this.ButtonActionNamesChanged();
            }
            else if (actionParameter.StartsWith("m:"))
            {
                Km.Instance.RunMacro(actionParameter.Substring(2), null);
            }
        }

        public override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            if (actionParameter == null)
            {
                return null;
            }

            if (actionParameter == BackId)
            {
                return Icons.Tile(imageSize, "◀ Back", Icons.Nav);
            }

            if (actionParameter == MoreId)
            {
                var items = this.Items().Count;
                var pages = Math.Max(1, (items + Slots - 3) / (Slots - 2));
                return Icons.Tile(imageSize, $"More ▶ {(this._page % pages) + 1}/{pages}", Icons.Nav);
            }

            if (actionParameter.StartsWith("g:"))
            {
                var g = Km.Instance.Groups.FirstOrDefault(x => x.Uid == actionParameter.Substring(2));
                return g == null ? null : Icons.Tile(imageSize, g.Name, g.Enabled ? Icons.Folder : Icons.Disabled, dim: !g.Enabled);
            }

            if (actionParameter.StartsWith("m:"))
            {
                var uid = actionParameter.Substring(2);
                var m = Km.Instance.Find(uid);
                if (m == null)
                {
                    return null;
                }

                var state = Km.Instance.StateOf(uid);
                if (state == RunState.Failed)
                {
                    return Icons.Tile(imageSize, Km.Instance.ErrorOf(uid) ?? "Failed", Icons.Failed);
                }

                var enabled = m.Enabled && m.GroupEnabled;
                return Icons.Tile(imageSize, m.Name, Icons.For(state, enabled), dim: !enabled && state == RunState.Idle);
            }

            return null;
        }

        // The name is drawn on the button itself, so no caption under it.
        public override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) => "";
    }
}
