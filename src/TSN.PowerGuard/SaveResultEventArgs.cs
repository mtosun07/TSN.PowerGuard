using System;
using System.Collections.Generic;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard
{
    internal sealed class SaveResultEventArgs : EventArgs
    {
        public SaveResultEventArgs(object requester, bool isSaved, IReadOnlyList<LocalizedText> errors, IReadOnlyList<LocalizedText> notes)
        {
            _requester = requester;
            _isSaved = isSaved;
            _errors = errors;
            _notes = notes;
        }



        private readonly object _requester;
        private readonly bool _isSaved;
        private readonly IReadOnlyList<LocalizedText> _errors;
        private readonly IReadOnlyList<LocalizedText> _notes;

        /// <summary>Gets the object that asked for the settings to be saved. Every other receiver ignores the result.</summary>
        public object Requester => _requester;
        public bool IsSaved => _isSaved;
        public IReadOnlyList<LocalizedText> Errors => _errors;
        public IReadOnlyList<LocalizedText> Notes => _notes;
    }
}