using System;
using System.Linq;

namespace TSN.PowerGuard.Ipc
{
    internal static class EnumCode
    {
        internal static string ToCode<T>(T value) where T : struct, Enum
        {
            var name = (Enum.IsDefined(typeof(T), value) ? value : default(T)).ToString();
            return char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
        internal static T Parse<T>(string code) where T : struct, Enum => !string.IsNullOrEmpty(code) && char.IsLower(code[0]) && code.All(char.IsLetter) && Enum.TryParse<T>(char.ToUpperInvariant(code[0]) + code.Substring(1), false, out var value) && Enum.IsDefined(typeof(T), value) ? value : default(T);
    }
}