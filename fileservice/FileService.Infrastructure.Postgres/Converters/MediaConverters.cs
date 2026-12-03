using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Shared.Kernel.ErrorsShared;

namespace FileService.Infrastructure.Postgres.Converters;

internal static class MediaConverters
{
    internal static T Unwrap<T>(Result<T, Error> result) =>
        result.IsSuccess ? result.Value : throw new InvalidOperationException(result.Error.Message);

    internal sealed class MediaAssetIdConverter : ValueConverter<MediaAssetId, Guid>
    {
        public MediaAssetIdConverter()
            : base(id => id.Value, value => new MediaAssetId(value))
        {
        }
    }

    internal sealed class MediaStorageObjectIdConverter : ValueConverter<MediaStorageObjectId, Guid>
    {
        public MediaStorageObjectIdConverter()
            : base(id => id.Value, value => new MediaStorageObjectId(value))
        {
        }
    }

    internal sealed class FileNameConverter : ValueConverter<FileName, string>
    {
        public FileNameConverter()
            : base(name => name.Value, value => Unwrap(FileName.Create(value)))
        {
        }
    }

    internal sealed class MimeTypeConverter : ValueConverter<MimeType, string>
    {
        public MimeTypeConverter()
            : base(contentType => contentType.Value, value => Unwrap(MimeType.Create(value)))
        {
        }
    }

    internal sealed class MediaSizeConverter : ValueConverter<MediaSize, long>
    {
        public MediaSizeConverter()
            : base(size => size.Value, value => Unwrap(MediaSize.Create(value)))
        {
        }
    }

    internal sealed class UploaderIdConverter : ValueConverter<UploaderId, Guid>
    {
        public UploaderIdConverter()
            : base(uploader => uploader.Value, value => Unwrap(UploaderId.Create(value)))
        {
        }
    }

    internal sealed class MediaFailureReasonConverter : ValueConverter<MediaFailureReason, string>
    {
        public MediaFailureReasonConverter()
            : base(reason => reason.Value, value => Unwrap(MediaFailureReason.Create(value)))
        {
        }
    }

    internal sealed class StorageKeyConverter : ValueConverter<StorageKey, string>
    {
        public StorageKeyConverter()
            : base(key => key.Value, value => Unwrap(StorageKey.Create(value)))
        {
        }
    }

    internal sealed class ContentChecksumConverter : ValueConverter<ContentChecksum, string>
    {
        public ContentChecksumConverter()
            : base(checksum => checksum.Value, value => Unwrap(ContentChecksum.Create(value)))
        {
        }
    }

    internal sealed class StorageETagConverter : ValueConverter<StorageETag, string>
    {
        public StorageETagConverter()
            : base(etag => etag.Value, value => Unwrap(StorageETag.Create(value)))
        {
        }
    }
}
