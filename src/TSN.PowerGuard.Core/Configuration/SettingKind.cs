namespace TSN.PowerGuard.Configuration
{
    /// <summary>Specifies what kind of value a setting holds.</summary>
    public enum SettingKind
    {
        /// <summary>No kind is specified.</summary>
        None = 0,
        /// <summary>The setting is turned on or off.</summary>
        Toggle = 1,
        /// <summary>The setting is a whole number within a fixed range.</summary>
        Number = 2,
        /// <summary>The setting is a language code, or the code for automatic selection.</summary>
        Language = 3
    }
}