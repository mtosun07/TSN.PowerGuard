using System.Collections.Generic;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>The result of checking settings before they are saved.</summary>
    public sealed class SettingsValidation
    {
        internal SettingsValidation(IReadOnlyList<LocalizedText> errors, IReadOnlyList<LocalizedText> notes)
        {
            _errors = errors;
            _notes = notes;
        }



        private readonly IReadOnlyList<LocalizedText> _errors;
        private readonly IReadOnlyList<LocalizedText> _notes;

        /// <summary>Gets the problems that prevent the settings from being saved.</summary>
        public IReadOnlyList<LocalizedText> Errors => _errors;
        /// <summary>Gets the remarks that are shown to the user but do not prevent the settings from being saved.</summary>
        public IReadOnlyList<LocalizedText> Notes => _notes;
        /// <summary>Gets a value indicating whether the settings can be saved.</summary>
        public bool IsValid => _errors.Count == 0;
    }
}