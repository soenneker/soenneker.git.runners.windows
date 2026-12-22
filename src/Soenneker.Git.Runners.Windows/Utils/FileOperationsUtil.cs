using Soenneker.Compression.SevenZip.Abstract;
using Soenneker.Git.Runners.Windows.Utils.Abstract;
using Soenneker.GitHub.Repositories.Releases.Abstract;
using Soenneker.Utils.Directory.Abstract;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Git.Runners.Windows.Utils;

public sealed partial class FileOperationsUtil : IFileOperationsUtil
{
    public string? Version { get; private set; }


    private readonly IDirectoryUtil _directoryUtil;
    private readonly IGitHubRepositoriesReleasesUtil _releasesUtil;
    private readonly ISevenZipCompressionUtil _sevenZipCompressionUtil;

    public FileOperationsUtil(IDirectoryUtil directoryUtil, IGitHubRepositoriesReleasesUtil releasesUtil,
        ISevenZipCompressionUtil sevenZipCompressionUtil)
    {
        _directoryUtil = directoryUtil;
        _releasesUtil = releasesUtil;
        _sevenZipCompressionUtil = sevenZipCompressionUtil;
    }

    public async ValueTask<string> Process(CancellationToken cancellationToken)
    {
        string downloadDir = await _directoryUtil.CreateTempDirectory(cancellationToken);

        string? asset = await _releasesUtil.DownloadReleaseAssetByNamePattern("git-for-windows", "git", downloadDir, ["MinGit", "64-bit"], cancellationToken);

        if (asset == null)
            throw new FileNotFoundException("Could not find the required Git for Windows Portable asset.");

        string? extractionDirectory = await _sevenZipCompressionUtil.Extract(asset, cancellationToken);

        if (string.IsNullOrWhiteSpace(extractionDirectory))
            throw new InvalidDataException("The Git for Windows asset did not produce an extraction directory.");

        Version = ReadVersion(asset);
        return extractionDirectory;
    }

    private static string ReadVersion(string asset)
    {
        ReadOnlySpan<char> name = Path.GetFileName(asset.AsSpan());
        foreach (ValueMatch match in VersionPattern().EnumerateMatches(name))
            return name.Slice(match.Index, match.Length).ToString();

        return string.Empty;
    }

    [GeneratedRegex(@"\d+\.\d+\.\d+(?:\.\d+)?")]
    private static partial Regex VersionPattern();
}
