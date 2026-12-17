namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// A tab whose changes take effect only when they are saved.
    /// </summary>
    internal interface IEditorView
    {
        bool HasUnsavedChanges { get; }



        /// <summary>Sends the changes to the service. The result arrives through the session.</summary>
        /// <returns><see langword="true"/> if the changes were sent.</returns>
        bool Save();
        /// <summary>Shows the saved values again.</summary>
        void Discard();
    }
}