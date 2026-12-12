using System;
using System.Diagnostics.CodeAnalysis;
using System.Windows.Markup;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Supplies a text of the selected language to XAML: <c>{l:Text alert.title}</c>.
    /// </summary>
    [MarkupExtensionReturnType(typeof(string))]
    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by the XAML loader.")]
    internal sealed class TextExtension : MarkupExtension
    {
        public TextExtension(string key) => _key = key;



        private readonly string _key;



        public override object ProvideValue(IServiceProvider serviceProvider) => App.Texts[_key];
    }
}