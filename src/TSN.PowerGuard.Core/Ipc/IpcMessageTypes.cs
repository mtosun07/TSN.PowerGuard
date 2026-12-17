namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// The types of the messages exchanged between the service and the application.
    /// </summary>
    public static class IpcMessageTypes
    {
        /// <summary>Application to service: the application connected and asks for the settings and the status.</summary>
        public const string Hello = "hello";
        /// <summary>Application to service: pause the warning and the shutdown.</summary>
        public const string Pause = "pause";
        /// <summary>Application to service: end the pause.</summary>
        public const string Resume = "resume";
        /// <summary>Application to service: pause the internet watcher.</summary>
        public const string PauseInternet = "pauseInternet";
        /// <summary>Application to service: end the internet watcher pause.</summary>
        public const string ResumeInternet = "resumeInternet";
        /// <summary>Application to service: pause both watchers.</summary>
        public const string PauseBoth = "pauseBoth";
        /// <summary>Application to service: resume both watchers.</summary>
        public const string ResumeBoth = "resumeBoth";
        /// <summary>Application to service: the answer a user gave to a warning.</summary>
        public const string Answer = "answer";
        /// <summary>Application to service: a user closed the small warning window.</summary>
        public const string SmallWindowClosed = "smallWindowClosed";
        /// <summary>Application to service: whatever answers at the address of a device is that device.</summary>
        public const string TrustDevice = "trustDevice";
        /// <summary>Application to service: validate and save the settings.</summary>
        public const string SaveSettings = "saveSettings";
        /// <summary>Service to application: the status of the watcher.</summary>
        public const string Status = "status";
        /// <summary>Service to application: the settings in effect.</summary>
        public const string Settings = "settings";
        /// <summary>Service to application: the result of saving the settings.</summary>
        public const string SaveResult = "saveResult";
        /// <summary>Service to application: the application uses another version of the protocol.</summary>
        public const string Incompatible = "incompatible";
        /// <summary>Service to application, after <see cref="Hello"/>: whether the user of the application may change the settings and pause the watchers.</summary>
        public const string Access = "access";
    }
}