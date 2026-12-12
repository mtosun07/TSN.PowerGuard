namespace TSN.PowerGuard.Localization
{
    /// <summary>A language for which a language file exists.</summary>
    public sealed class LanguageInfo
    {
        internal LanguageInfo(string code, string name)
        {
            _code = code;
            _name = name;
        }



        private readonly string _code;
        private readonly string _name;

        /// <summary>Gets the language code, which is the name of the language file without its extension.</summary>
        public string Code => _code;
        /// <summary>Gets the name of the language in the language itself.</summary>
        public string Name => _name;
    }
}