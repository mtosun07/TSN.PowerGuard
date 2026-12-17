namespace TSN.PowerGuard.Configuration
{
    /// <summary>Specifies when the application looks for a new version on its own and shows a notice when one is published.</summary>
    public enum UpdateCheck
    {
        /// <summary>Only when the user asks for it in the About tab.</summary>
        Off = 0,
        /// <summary>Every time the application starts, for example at sign-in.</summary>
        EveryStart = 1,
        /// <summary>At most once a week.</summary>
        Weekly = 2
    }
}