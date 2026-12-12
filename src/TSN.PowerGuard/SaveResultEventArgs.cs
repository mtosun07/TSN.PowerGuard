using System;
using System.Collections.Generic;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard
{
    internal sealed class SaveResultEventArgs : EventArgs
    {
        public SaveResultEventArgs(bool isSaved, IReadOnlyList<LocalizedText> errors, IReadOnlyList<LocalizedText> notes)
        {
            _isSaved = isSaved;
            _errors = errors;
            _notes = notes;
        }



        private readonly bool _isSaved;
        private readonly IReadOnlyList<LocalizedText> _errors;
        private readonly IReadOnlyList<LocalizedText> _notes;

        public bool IsSaved => _isSaved;
        public IReadOnlyList<LocalizedText> Errors => _errors;
        public IReadOnlyList<LocalizedText> Notes => _notes;
    }
}