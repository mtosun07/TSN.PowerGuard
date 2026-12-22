using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Updates
{
    /// <summary>
    /// Verifies the signature file published next to a setup file. The private key is kept outside GitHub, so that an
    /// update is accepted only from the developer, even if someone else is able to publish a release.
    /// </summary>
    /// <remarks>
    /// The signature file names its algorithm and its key, so that both can be replaced by a later version. The signed
    /// text contains the version and the file name; the setup file of one version cannot be published as another one.
    /// </remarks>
    public static class ReleaseSignature
    {
        private const string _algorithmKey = "algorithm";
        private const string _keyKey = "key";
        private const string _versionKey = "version";
        private const string _fileKey = "file";
        private const string _sha256Key = "sha256";
        private const string _signatureKey = "signature";
        private const string _algorithm = "RSA-PKCS1-SHA256";
        private const string _keyId = "1";
        private const string _modulus = "0K24pVuE0CpdwJ5tEk7zMr7idh4nrOeTIGHacb6E675ESru45zwLNKY4tPM7N5f0mXqN75qc3DimCq40aGm0YqkcvLEdwoy7qd76a8mInpz+TzAzrsNxx7AIOKvTA/yCL2t3OE4+nrDxkxRs8EJacNfZRFXKiOS7BB8HS7WIfCc14ougFb7gRNn3jTkqMUbnMwHPzGh2QYIdxJqQ7xzyVzEj3r0H/4fDLB4AxeYRulHtQAmTdSzcmU/3IzxaCRTZX/nyeFckMOuCY7IDw/DL6z/BJVVFJMQYbSw5emBHI8TP6WAaeb288SXjlry/tVfgmUmeDLfgKCv1UDI+EODdupJ8d+bSyJowKmGACy8e51QC88RxKP/tmdZa4kDNthmvSV1vv84ynCxPte9WPUgrTeijvBPZkeXSOP/IvFTrUQFJXDR4Y4I8A43/VqOgPYoGwPnQuDVS2zdjr8pkjEYE+I6MyOC70CxWIekMirUywrUR3DUDmqZaIZKMo1MPGTmp";
        private const string _signedTextFormat = "TSN.PowerGuard release\n{0}\n{1}\n{2}\n{3}\n{4}";

        private static readonly byte[] _exponent = { 1, 0, 1 };

        /// <summary>The ending that is added to the name of a setup file to get the name of its signature file.</summary>
        public const string FileSuffix = ".sig";

        internal static int KeyBits => Convert.FromBase64String(_modulus).Length * 8;



        private static bool TryReadSignature(string text, out byte[] signature)
        {
            signature = null;
            try
            {
                signature = Convert.FromBase64String(text ?? string.Empty);
            }
            catch (FormatException)
            {
            }
            return signature != null && signature.Length > 0;
        }

        /// <summary>Verifies the content of a signature file with the public key of the developer.</summary>
        /// <param name="text">The content of the signature file.</param>
        /// <param name="version">The version that is to be installed.</param>
        /// <param name="assetName">The name of the setup file.</param>
        /// <param name="sha256">When the method returns <see langword="true"/>, the signed SHA-256 digest of the setup file; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the signature is valid and was made for this version and this file; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="version"/> or <paramref name="assetName"/> is <see langword="null"/>.</exception>
        public static bool TryVerify(string text, Version version, string assetName, out string sha256) => TryVerify(text, version, assetName, Convert.FromBase64String(_modulus), out sha256);
        /// <summary>Verifies the content of a signature file with a given RSA public key.</summary>
        /// <param name="text">The content of the signature file.</param>
        /// <param name="version">The version that is to be installed.</param>
        /// <param name="assetName">The name of the setup file.</param>
        /// <param name="modulus">The modulus of the public key, most significant byte first. The public exponent is 65537.</param>
        /// <param name="sha256">When the method returns <see langword="true"/>, the signed SHA-256 digest of the setup file; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the signature is valid and was made for this version and this file; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="version"/>, <paramref name="assetName"/> or <paramref name="modulus"/> is <see langword="null"/>.</exception>
        public static bool TryVerify(string text, Version version, string assetName, byte[] modulus, out string sha256)
        {
            if (assetName == null)
                throw new ArgumentNullException(nameof(assetName));
            if (modulus == null)
                throw new ArgumentNullException(nameof(modulus));
            var versionText = ReleaseChecker.FormatVersion(version);
            sha256 = null;
            if (modulus.Length == 0 || !JsonValue.TryParse(text ?? string.Empty, out var json) || !json.IsObject)
                return false;
            var digest = json[_sha256Key]?.ToText();
            if (!string.Equals(json[_algorithmKey]?.ToText(), _algorithm, StringComparison.Ordinal) || !string.Equals(json[_keyKey]?.ToText(), _keyId, StringComparison.Ordinal) || !string.Equals(json[_versionKey]?.ToText(), versionText, StringComparison.Ordinal) || !string.Equals(json[_fileKey]?.ToText(), assetName, StringComparison.Ordinal) || string.IsNullOrEmpty(digest) || !TryReadSignature(json[_signatureKey]?.ToText(), out var signature))
                return false;
            var signedText = Encoding.UTF8.GetBytes(string.Format(CultureInfo.InvariantCulture, _signedTextFormat, _algorithm, _keyId, versionText, assetName, digest));
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = _exponent });
                if (!rsa.VerifyData(signedText, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    return false;
            }
            sha256 = digest;
            return true;
        }
    }
}