namespace Loupedeck.KMMaestroPlugin
{
    using System;

    // KM Maestro: run Keyboard Maestro macros from a Loupedeck CT, Live or Live S. Mac only.
    //
    // A universal plugin (not tied to one app), so its buttons and dials can go on any profile,
    // and they work whichever app is in front. Everything that talks to Keyboard Maestro is in
    // KeyboardMaestro/Km.cs.
    public class KMMaestroPlugin : Plugin
    {
        public override Boolean UsesApplicationApiOnly => true;

        public override Boolean HasNoApplication => true;

        public KMMaestroPlugin()
        {
            PluginLog.Init(this.Log);
            PluginResources.Init(this.Assembly);
        }

        public override void Load() => Km.Instance.Start();

        public override void Unload() => Km.Instance.Stop();
    }
}
