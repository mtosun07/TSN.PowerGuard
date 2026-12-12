using System;
using System.Collections.Generic;

namespace TSN.PowerGuard.Localization
{
    /// <summary>A text that is identified by its key in the language files, together with the values that are inserted into it.</summary>
    public sealed class LocalizedText
    {
        /// <summary>Initializes a localized text.</summary>
        /// <param name="key">The key of the text in the language files.</param>
        /// <param name="arguments">The values inserted into the placeholders (<c>{0}</c>, <c>{1}</c>, ...) of the text.</param>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
        public LocalizedText(string key, params object[] arguments)
        {
            _key = key ?? throw new ArgumentNullException(nameof(key));
            _arguments = arguments == null ? Array.Empty<object>() : (object[])arguments.Clone();
        }



        private readonly string _key;
        private readonly object[] _arguments;

        /// <summary>Gets the key of the text in the language files.</summary>
        public string Key => _key;
        /// <summary>Gets the values inserted into the placeholders of the text.</summary>
        public IReadOnlyList<object> Arguments => _arguments;
    }
}