using System;

namespace TSN.PowerGuard.Updates
{
    /// <summary>
    /// Metadata for a verifiable setup release published on GitHub Releases.
    /// </summary>
    public sealed class ReleaseAssetInfo
    {
        /// <summary>Initializes release asset metadata.</summary>
        /// <param name="version">The parsed release version.</param>
        /// <param name="tagName">The tag name on GitHub.</param>
        /// <param name="assetName">The installer asset file name.</param>
        /// <param name="downloadUri">The HTTPS URI to download the installer asset.</param>
        /// <param name="releasePageUri">The HTTPS URI of the release page, if available.</param>
        /// <param name="expectedSha256">The expected 64-character hexadecimal SHA-256 digest of the installer asset.</param>
        /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
        public ReleaseAssetInfo(Version version, string tagName, string assetName, Uri downloadUri, Uri releasePageUri, string expectedSha256)
        {
            _version = version ?? throw new ArgumentNullException(nameof(version));
            _tagName = tagName ?? throw new ArgumentNullException(nameof(tagName));
            _assetName = assetName ?? throw new ArgumentNullException(nameof(assetName));
            _downloadUri = downloadUri ?? throw new ArgumentNullException(nameof(downloadUri));
            _releasePageUri = releasePageUri;
            _expectedSha256 = expectedSha256 ?? throw new ArgumentNullException(nameof(expectedSha256));
        }



        private readonly Version _version;
        private readonly string _tagName;
        private readonly string _assetName;
        private readonly Uri _downloadUri;
        private readonly Uri _releasePageUri;
        private readonly string _expectedSha256;

        /// <summary>Gets the release version.</summary>
        public Version Version => _version;
        /// <summary>Gets the GitHub tag name.</summary>
        public string TagName => _tagName;
        /// <summary>Gets the installer file name.</summary>
        public string AssetName => _assetName;
        /// <summary>Gets the HTTPS download URI for the installer.</summary>
        public Uri DownloadUri => _downloadUri;
        /// <summary>Gets the HTTPS release page URI, or <see langword="null"/>.</summary>
        public Uri ReleasePageUri => _releasePageUri;
        /// <summary>Gets the expected uppercase SHA-256 hex digest of the installer.</summary>
        public string ExpectedSha256 => _expectedSha256;
    }
}