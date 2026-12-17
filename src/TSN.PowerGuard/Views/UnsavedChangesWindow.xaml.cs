using System.Windows;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// Asks what to do with the changes of a tab that is being left.
    /// </summary>
    internal sealed partial class UnsavedChangesWindow : Window
    {
        private UnsavedChangesWindow(Window owner, Translator translator, string tabName)
        {
            InitializeComponent();
            Owner = owner;
            _question.Text = translator.Format("unsaved.question", tabName);
        }



        private UnsavedChoice _choice;



        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            _choice = UnsavedChoice.Save;
            Close();
        }
        private void OnDiscardClick(object sender, RoutedEventArgs e)
        {
            _choice = UnsavedChoice.Discard;
            Close();
        }

        public static UnsavedChoice Ask(Window owner, Translator translator, string tabName)
        {
            var window = new UnsavedChangesWindow(owner, translator, tabName);
            window.ShowDialog();
            return window._choice;
        }
    }
}