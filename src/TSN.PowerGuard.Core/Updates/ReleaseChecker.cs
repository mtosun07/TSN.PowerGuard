using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Updates
{
    /// <summary>
    /// Parses GitHub Releases metadata and verifies SHA-256 checksums of downloaded installer executables before
    /// execution.
    /// </summary>
    public static class ReleaseChecker
    {
        private const string _tagNameKey = "tag_name";
        private const string _htmlUrlKey = "html_url";
        private const string _bodyKey = "body";
        private const string _assetsKey = "assets";
        private const string _nameKey = "name";
        private const string _downloadUrlKey = "browser_download_url";
        private const string _digestKey = "digest";
        private const string _sha256Prefix = "sha256:";
        private const string _setupSuffix = "-Setup.exe";
        private const int _sha256HexLength = 64;
        private const string _versionTermsFormat = "https://github.com/mtosun07/TSN.PowerGuard/blob/v{0}/installer/{1}";
        private const string _englishTermsFile = "VersionTerms.txt";
        private const string _turkishTermsFile = "VersionTerms.tr.txt";



        private static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text))
                return false;
            var trimmed = text.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(1);
            if (!Version.TryParse(trimmed, out var raw))
                return false;
            version = new Version(Math.Max(0, raw.Major), Math.Max(0, raw.Minor), Math.Max(0, raw.Build));
            return true;
        }
        private static Version NormalizeVersion(Version version) => new Version(Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));
        private static bool IsHexDigit(char ch) => (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f') || (ch >= 'A' && ch <= 'F');
        private static string TryExtractSha256Hex(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return null;
            var trimmed = token.Trim();
            if (trimmed.StartsWith(_sha256Prefix, StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(_sha256Prefix.Length).Trim();
            if (trimmed.Length != _sha256HexLength)
                return null;
            for (var i = 0; i < trimmed.Length; i++)
                if (!IsHexDigit(trimmed[i]))
                    return null;
            return trimmed.ToUpperInvariant();
        }
        private static string FindSha256InBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;
            var runStart = -1;
            for (var i = 0; i <= body.Length; i++)
            {
                var isHex = i < body.Length && IsHexDigit(body[i]);
                if (isHex && runStart < 0)
                    runStart = i;
                else if (!isHex && runStart >= 0)
                {
                    if (i - runStart == _sha256HexLength)
                        return body.Substring(runStart, _sha256HexLength).ToUpperInvariant();
                    runStart = -1;
                }
            }
            return null;
        }
        private static bool TryCreateHttpsUri(string text, out Uri uri) => Uri.TryCreate(text, UriKind.Absolute, out uri) && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

        /// <summary>Parses a GitHub <c>/releases/latest</c> JSON payload and determines whether a verifiable update is available.</summary>
        /// <param name="jsonText">The JSON text returned by GitHub Releases API.</param>
        /// <param name="currentVersion">The currently running application version.</param>
        /// <param name="update">When an update is available and verified with a SHA-256 digest, the release metadata; otherwise <see langword="null"/>.</param>
        /// <param name="isUpToDate">When parsing succeeds, <see langword="true"/> if the current version is up to date or newer than the latest release; otherwise <see langword="false"/>.</param>
        /// <returns><see langword="true"/> if the payload was understood (and any newer release included a valid HTTPS installer and SHA-256 digest); otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="currentVersion"/> is <see langword="null"/>.</exception>
        public static bool TryParseLatestRelease(string jsonText, Version currentVersion, out ReleaseAssetInfo update, out bool isUpToDate)
        {
            if (currentVersion == null)
                throw new ArgumentNullException(nameof(currentVersion));
            update = null;
            isUpToDate = false;
            if (string.IsNullOrWhiteSpace(jsonText) || !JsonValue.TryParse(jsonText, out var json) || !json.IsObject)
                return false;
            var tagName = json[_tagNameKey]?.ToText();
            if (!TryParseVersion(tagName, out var remoteVersion))
                return false;
            if (remoteVersion <= NormalizeVersion(currentVersion))
            {
                isUpToDate = true;
                return true;
            }
            var assets = json[_assetsKey];
            if (assets == null || !assets.IsArray)
                return false;
            var bodyDigest = FindSha256InBody(json[_bodyKey]?.ToText());
            TryCreateHttpsUri(json[_htmlUrlKey]?.ToText(), out var releaseUri);
            foreach (var asset in assets.Items)
            {
                if (!asset.IsObject)
                    continue;
                var assetName = asset[_nameKey]?.ToText();
                var downloadText = asset[_downloadUrlKey]?.ToText();
                if (string.IsNullOrWhiteSpace(assetName) || !assetName.EndsWith(_setupSuffix, StringComparison.OrdinalIgnoreCase) || !TryCreateHttpsUri(downloadText, out var downloadUri))
                    continue;
                var digest = TryExtractSha256Hex(asset[_digestKey]?.ToText()) ?? bodyDigest;
                if (digest == null)
                    return false;
                update = new ReleaseAssetInfo(remoteVersion, tagName.Trim(), assetName.Trim(), downloadUri, releaseUri, digest);
                return true;
            }
            return false;
        }
        /// <summary>Computes the SHA-256 digest of a file and checks whether it matches the expected hexadecimal digest.</summary>
        /// <param name="filePath">The path of the downloaded file.</param>
        /// <param name="expectedSha256">The expected 64-character hexadecimal SHA-256 digest.</param>
        /// <returns><see langword="true"/> if the file exists and its SHA-256 digest matches <paramref name="expectedSha256"/>; otherwise <see langword="false"/>.</returns>
        public static bool VerifyFileSha256(string filePath, string expectedSha256)
        {
            var normalized = TryExtractSha256Hex(expectedSha256);
            if (normalized == null || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return false;
            using (var stream = File.OpenRead(filePath))
                return VerifySha256(stream, normalized);
        }
        /// <summary>Computes the SHA-256 digest of a stream, from its current position to its end, and checks whether it matches the expected hexadecimal digest. The stream stays open, so that a file can be kept locked after it was verified.</summary>
        /// <param name="stream">The stream to read.</param>
        /// <param name="expectedSha256">The expected 64-character hexadecimal SHA-256 digest.</param>
        /// <returns><see langword="true"/> if the digest of the stream matches <paramref name="expectedSha256"/>; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
        public static bool VerifySha256(Stream stream, string expectedSha256)
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));
            var normalized = TryExtractSha256Hex(expectedSha256);
            if (normalized == null)
                return false;
            using (var sha = SHA256.Create())
                return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty), normalized, StringComparison.OrdinalIgnoreCase);
        }
        /// <summary>Formats a <see cref="Version"/> into three dot-separated components.</summary>
        /// <param name="version">The version.</param>
        /// <returns>The <c>Major.Minor.Build</c> text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="version"/> is <see langword="null"/>.</exception>
        public static string FormatVersion(Version version) => version == null ? throw new ArgumentNullException(nameof(version)) : string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));
        /// <summary>
        /// Gets the address of the terms of use of a version, as they were published with its release tag, so that the
        /// text cannot change after the user has read it.
        /// </summary>
        /// <param name="version">The version whose terms are shown.</param>
        /// <param name="isTurkish"><see langword="true"/> for the Turkish text; otherwise the English text.</param>
        /// <returns>The address of the text in the repository.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="version"/> is <see langword="null"/>.</exception>
        public static Uri GetVersionTermsUri(Version version, bool isTurkish) => new Uri(string.Format(CultureInfo.InvariantCulture, _versionTermsFormat, FormatVersion(version), isTurkish ? _turkishTermsFile : _englishTermsFile));
    }
}