using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed record MediaFailureReason
{
    public const int MaxLength = 500;

    private MediaFailureReason(string value) => Value = value;

    public string Value { get; }

    public static Result<MediaFailureReason, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.failure_reason.required", "Причина ошибки обязательна.", "failureReason");

        string normalized = value.Trim();

        if (normalized.Length > MaxLength)
            return Error.Validation("media.failure_reason.too_long", $"Причина ошибки должна содержать не более {MaxLength} символов.", "failureReason");

        return new MediaFailureReason(normalized);
    }
}
