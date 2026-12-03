using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed record UploaderId
{
    private UploaderId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<UploaderId, Error> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Error.Validation("media.uploader.required", "Идентификатор автора загрузки обязателен.", "uploadedBy");

        return new UploaderId(value);
    }
}
