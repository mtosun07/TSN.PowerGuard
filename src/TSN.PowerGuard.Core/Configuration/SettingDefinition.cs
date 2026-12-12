using System;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// Describes one scalar setting: its key in the settings file, its kind, its default value and, for a number, its range.
    /// </summary>
    public sealed class SettingDefinition
    {
        internal SettingDefinition(string key, SettingKind kind, int minimum, int maximum, int defaultNumber, bool defaultToggle)
        {
            _key = key;
            _kind = kind;
            _minimum = minimum;
            _maximum = maximum;
            _defaultNumber = defaultNumber;
            _defaultToggle = defaultToggle;
        }



        private readonly string _key;
        private readonly SettingKind _kind;
        private readonly int _minimum;
        private readonly int _maximum;
        private readonly int _defaultNumber;
        private readonly bool _defaultToggle;

        /// <summary>Gets the key of the setting in the settings file. Localized texts are stored under <c>setting.&lt;key&gt;.label</c> and <c>setting.&lt;key&gt;.help</c>.</summary>
        public string Key => _key;
        /// <summary>Gets the kind of value the setting holds.</summary>
        public SettingKind Kind => _kind;
        /// <summary>Gets the smallest value of a number setting.</summary>
        public int Minimum => _minimum;
        /// <summary>Gets the largest value of a number setting.</summary>
        public int Maximum => _maximum;
        /// <summary>Gets the default value of a number setting.</summary>
        public int DefaultNumber => _defaultNumber;
        /// <summary>Gets the default value of a toggle setting.</summary>
        public bool DefaultToggle => _defaultToggle;



        /// <summary>Limits a number to the range of the setting.</summary>
        /// <param name="value">The number.</param>
        /// <returns><paramref name="value"/>, or the nearest end of the range when it lies outside.</returns>
        public int Clamp(int value) => Math.Min(_maximum, Math.Max(_minimum, value));
    }
}