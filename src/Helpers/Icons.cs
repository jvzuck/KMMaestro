namespace Loupedeck.KMMaestroPlugin
{
    using System;

    // The groups actions are listed under in Loupedeck's action panel.
    internal static class Groups
    {
        public const String Macros = "Keyboard Maestro";
    }

    // Every button is drawn in code: Keyboard Maestro macros have no icons the plugin can read,
    // so a button shows the macro's name (or the label you typed) on a colored tile.
    internal static class Icons
    {
        public static readonly BitmapColor Idle = new BitmapColor(32, 36, 48);
        public static readonly BitmapColor Disabled = new BitmapColor(45, 45, 45);
        public static readonly BitmapColor Running = new BitmapColor(200, 130, 20);
        public static readonly BitmapColor Succeeded = new BitmapColor(30, 150, 70);
        public static readonly BitmapColor Failed = new BitmapColor(190, 35, 45);
        public static readonly BitmapColor Folder = new BitmapColor(28, 70, 120);
        public static readonly BitmapColor Nav = new BitmapColor(70, 70, 70);
        public static readonly BitmapColor Accent = new BitmapColor(90, 160, 255);
        public static readonly BitmapColor Dim = new BitmapColor(150, 150, 150);

        public static BitmapImage Read(String fileName) => PluginResources.ReadImage(fileName);

        public static BitmapColor For(RunState state, Boolean enabled = true) => state switch
        {
            RunState.Running => Running,
            RunState.Succeeded => Succeeded,
            RunState.Failed => Failed,
            _ => enabled ? Idle : Disabled,
        };

        // A tile with one line of text (wrapped by Loupedeck) and a thin accent bar on top.
        public static BitmapImage Tile(Int32 width, Int32 height, String text, BitmapColor background, Boolean dim = false)
        {
            using (var builder = new BitmapBuilder(width, height))
            {
                Draw(builder, text, background, dim ? Dim : BitmapColor.White);
                return builder.ToImage();
            }
        }

        public static BitmapImage Tile(PluginImageSize size, String text, BitmapColor background, Boolean dim = false)
        {
            using (var builder = new BitmapBuilder(size))
            {
                Draw(builder, text, background, dim ? Dim : BitmapColor.White);
                return builder.ToImage();
            }
        }

        private static void Draw(BitmapBuilder builder, String text, BitmapColor background, BitmapColor textColor)
        {
            builder.Clear(background);
            var w = builder.Width;
            var h = builder.Height;
            builder.FillRectangle(0, 0, w, Math.Max(3, h / 20), Accent);
            var size = FontSizeFor(text, h);
            builder.DrawText(Shorten(text, 40), x: 2, y: h / 20, width: w - 4, height: h - (h / 20), color: textColor, fontSize: size);
        }

        // A tile that shows a value big, with a small label above it (variable buttons, dials).
        public static BitmapImage Value(Int32 width, Int32 height, String label, String value, BitmapColor background)
        {
            using (var builder = new BitmapBuilder(width, height))
            {
                builder.Clear(background);
                var w = builder.Width;
                var h = builder.Height;
                builder.FillRectangle(0, 0, w, Math.Max(3, h / 20), Accent);
                var labelHeight = h * 3 / 10;
                if (!String.IsNullOrEmpty(label))
                {
                    builder.DrawText(Shorten(label, 14), x: 2, y: h / 20, width: w - 4, height: labelHeight, color: Dim, fontSize: Math.Max(9, h / 7));
                }

                var shown = String.IsNullOrEmpty(value) ? "–" : value.Replace("\n", " ");
                builder.DrawText(Shorten(shown, 24), x: 2, y: labelHeight, width: w - 4, height: h - labelHeight,
                    color: BitmapColor.White, fontSize: FontSizeFor(shown, h, big: true));
                return builder.ToImage();
            }
        }

        private static Int32 FontSizeFor(String text, Int32 height, Boolean big = false)
        {
            var n = text?.Length ?? 0;
            var scale = n <= 4 ? (big ? 0.38 : 0.3) : n <= 10 ? (big ? 0.26 : 0.2) : n <= 20 ? 0.16 : 0.13;
            return Math.Max(9, (Int32)(height * scale));
        }

        public static String Shorten(String text, Int32 max) =>
            String.IsNullOrEmpty(text) || text.Length <= max ? text ?? "" : text.Substring(0, max - 1) + "…";
    }
}
