using System.Globalization;
using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.Storage;

public static partial class StorageKeyFactory
{
    private const string RootPrefix = "media";

    public static Result<StorageKey, Error> Create(MediaAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        return Create(asset.Purpose, asset.Id, asset.OriginalFileName, asset.CreatedAt);
    }

    public static Result<StorageKey, Error> Create(
        MediaPurpose purpose,
        MediaAssetId assetId,
        FileName originalFileName,
        DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(assetId);
        ArgumentNullException.ThrowIfNull(originalFileName);

        if (assetId.Value == Guid.Empty)
        {
            return FileErrors.InvalidAssetId();
        }

        if (!Enum.IsDefined(purpose))
        {
            return FileErrors.InvalidPurpose();
        }

        string extension = GetSafeExtension(originalFileName.Value);
        DateTime utc = createdAtUtc.Kind == DateTimeKind.Utc ? createdAtUtc : createdAtUtc.ToUniversalTime();
        string datePath = utc.ToString("yyyy/MM", CultureInfo.InvariantCulture);
        string purposeSegment = purpose.ToString().ToLowerInvariant();

        string key = FormattableString.Invariant(
            $"{RootPrefix}/{purposeSegment}/{datePath}/{assetId.Value:N}{extension}");

        return StorageKey.Create(key);
    }

    private static string GetSafeExtension(string fileName)
    {
        string extension = Path.GetExtension(fileName);

        return SafeExtensionRegex().IsMatch(extension)
            ? extension.ToLowerInvariant()
            : string.Empty;
    }

    [GeneratedRegex(@"^\.[A-Za-z0-9]{1,10}$", RegexOptions.Compiled, 1000)]
    private static partial Regex SafeExtensionRegex();
}
