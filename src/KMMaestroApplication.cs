namespace Loupedeck.KMMaestroPlugin
{
    using System;

    // Not linked to any one application: the actions work in every profile.
    public class KMMaestroApplication : ClientApplication
    {
        public KMMaestroApplication()
        {
        }

        protected override String GetProcessName() => "";

        protected override String GetBundleName() => "";

        public override ClientApplicationStatus GetApplicationStatus() => ClientApplicationStatus.Unknown;
    }
}
