using FileService.Core.Storage;
using Microsoft.Extensions.Options;

namespace FileService.UnitTests.MediaAssets;

internal static class HandlerTestContext
{
    public static IMediaStorageLocationFactory CreateLocationFactory()
    {
        var options = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        };

        return new MediaStorageLocationFactory(
            new StorageBucketResolver(Options.Create(options)));
    }
}
