namespace TSN.PowerGuard
{
    /// <summary>An entry of a drop-down list. Screen readers read the text that <see cref="ToString"/> returns.</summary>
    /// <typeparam name="T">The type of the value that is saved.</typeparam>
    internal sealed class Choice<T>
    {
        public Choice(T key, string value)
        {
            _key = key;
            _value = value;
        }



        private readonly T _key;
        private readonly string _value;

        public T Key => _key;
        public string Value => _value;



        public override string ToString() => _value;
    }
}