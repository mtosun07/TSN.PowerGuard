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
        /// <summary>Hides the controls that save, for a user who may not change the settings.</summary>
        /// <param name="readOnly"><see langword="true"/> to hide them; <see langword="false"/> to show them.</param>
        void SetReadOnly(bool readOnly);
    }
}