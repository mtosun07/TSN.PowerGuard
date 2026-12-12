using System;
using System.IO;

namespace TSN.PowerGuard.Tests
{
    internal sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            _path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TSN.PowerGuard.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_path);
        }



        private readonly string _path;

        public string Path => _path;



        public string Combine(string name) => System.IO.Path.Combine(_path, name);
        public void Dispose()
        {
            try
            {
                Directory.Delete(_path, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}