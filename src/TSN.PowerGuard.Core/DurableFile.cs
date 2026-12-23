using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Text;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Replaces files so that a reader never sees a partly written file, also after a power failure: the new content is on the
    /// disk before it takes the place of the old one.
    /// </summary>
    internal static class DurableFile
    {
        private const string _temporarySuffix = ".tmp";
        private const int _bufferSize = 4096;



        /// <summary>Writes a file. Its folder is created when it does not exist.</summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="text">The text.</param>
        /// <param name="encoding">The encoding; its byte order mark is written if it has one.</param>
        /// <param name="security">The access rights of a new file, or <see langword="null"/> for those of the folder.</param>
        internal static void Write(string path, string text, Encoding encoding, FileSecurity security = null)
        {
            var fullPath = Path.GetFullPath(path);
            var temporaryPath = fullPath + _temporarySuffix;
            var bytes = encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();
            DataFolder.Prepare(Path.GetDirectoryName(fullPath));
            File.Delete(temporaryPath);
            using (var stream = security == null ? new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None) : new FileStream(temporaryPath, FileMode.CreateNew, FileSystemRights.Write, FileShare.None, _bufferSize, FileOptions.None, security))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(fullPath))
                File.Replace(temporaryPath, fullPath, null);
            else
                File.Move(temporaryPath, fullPath);
        }
    }
}