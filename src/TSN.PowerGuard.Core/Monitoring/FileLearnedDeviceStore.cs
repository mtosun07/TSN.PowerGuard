using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>File-backed <see cref="ILearnedDeviceStore"/>. A file that cannot be read or written only means that the identities are learned again.</summary>
    public sealed class FileLearnedDeviceStore : ILearnedDeviceStore
    {
        /// <summary>Initializes a store.</summary>
        /// <param name="path">The path of <c>devices.json</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public FileLearnedDeviceStore(string path) => _path = Path.GetFullPath(path ?? throw new ArgumentNullException(nameof(path)));



        private const string _devicesKey = "Devices";

        private readonly string _path;



        /// <inheritdoc/>
        public IReadOnlyList<LearnedDevice> LoadLearnedDevices()
        {
            try
            {
                if (File.Exists(_path) && DataFolder.IsFileTrusted(_path) && JsonValue.TryParse(File.ReadAllText(_path, Encoding.UTF8), out var json) && json.IsObject && json[_devicesKey] != null)
                    return json[_devicesKey].Items.Where(x => x.IsObject).Select(LearnedDevice.FromJson).Where(x => x.DeviceId.Length > 0).ToArray();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return Array.Empty<LearnedDevice>();
        }
        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="devices"/> is <see langword="null"/>.</exception>
        public void SaveLearnedDevices(IReadOnlyList<LearnedDevice> devices)
        {
            if (devices == null)
                throw new ArgumentNullException(nameof(devices));
            try
            {
                DurableFile.Write(_path, JsonValue.FromObject(new[] { new KeyValuePair<string, JsonValue>(_devicesKey, JsonValue.FromArray(devices.Select(x => x.ToJson()))) }).ToString(true), new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
    }
}