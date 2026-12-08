using FileService.Core.MediaAssets;
using FileService.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FileService.UnitTests.MediaAssets;

internal static class HandlerTestContext
{
    public static IStorageBucketResolver CreateBucketResolver() =>
        new StorageBucketResolver(Options.Create(new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        }));

    public static IMediaStorageLocationFactory CreateLocationFactory() =>
        new MediaStorageLocationFactory(CreateBucketResolver());

    public static MediaStorageCleanupService CreateCleanupService(IObjectStorage storage) =>
        new(
            CreateLocationFactory(),
            CreateBucketResolver(),
            storage,
            NullLogger<MediaStorageCleanupService>.Instance);

    public static MediaStorageObjectFactory CreateStorageObjectFactory(IObjectStorage storage) =>
        new(storage);

    public static MediaCompletionService CreateCompletionService(
        IMediaAssetsRepository repository,
        IObjectStorage storage) =>
        new(repository, CreateStorageObjectFactory(storage));
}
