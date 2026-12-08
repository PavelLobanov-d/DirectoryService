using CSharpFunctionalExtensions;
using FileService.Core.Options;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Options;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Upload;

public sealed class InitiateUploadHandler : ICommandHandler<InitiateUploadResponse, InitiateUploadCommand>
{
    private const string UploadMethod = "PUT";
    private const string ContentTypeHeader = "Content-Type";

    private readonly IMediaAssetsRepository _repository;
    private readonly IOptions<MediaOptions> _mediaOptions;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IObjectStorage _objectStorage;

    public InitiateUploadHandler(
        IMediaAssetsRepository repository,
        IOptions<MediaOptions> mediaOptions,
        IMediaStorageLocationFactory locationFactory,
        IObjectStorage objectStorage)
    {
        _repository = repository;
        _mediaOptions = mediaOptions;
        _locationFactory = locationFactory;
        _objectStorage = objectStorage;
    }

    public async Task<Result<InitiateUploadResponse, Errors>> ExecuteAsync(
        InitiateUploadCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<MediaAsset, Error> assetResult = MediaAssetFactory.Create(
            command.Purpose,
            command.OriginalFileName,
            command.ContentType,
            command.SizeBytes,
            command.UploadedBy,
            command.TargetEntityType,
            command.TargetEntityId,
            command.IsTemporary,
            _mediaOptions.Value.TemporaryLifetime,
            DateTime.UtcNow);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset asset = assetResult.Value;

        Result<MediaStorageLocation, Error> locationResult = _locationFactory.Create(asset);
        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        MediaStorageLocation location = locationResult.Value;

        Result<PresignedUrl, Error> uploadUrlResult = await _objectStorage
            .GenerateUploadUrlAsync(location.Bucket, location.Key, asset.ContentType, null, cancellationToken)
            .ConfigureAwait(false);

        if (uploadUrlResult.IsFailure)
            return uploadUrlResult.Error.ToErrors();

        UnitResult<Error> addResult = await _repository
            .AddAsync(asset, cancellationToken)
            .ConfigureAwait(false);

        if (addResult.IsFailure)
            return addResult.Error.ToErrors();

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [ContentTypeHeader] = asset.ContentType.Value,
        };

        PresignedUrl uploadUrl = uploadUrlResult.Value;

        return new InitiateUploadResponse(
            asset.Id.Value,
            uploadUrl.Url,
            UploadMethod,
            uploadUrl.ExpiresAtUtc,
            headers);
    }
}
