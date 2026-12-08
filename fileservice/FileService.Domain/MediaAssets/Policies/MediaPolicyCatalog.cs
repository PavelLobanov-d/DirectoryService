using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.Policies;

public static class MediaPolicyCatalog
{
    private const long Megabyte = 1024L * 1024L;
    private const long Gigabyte = 1024L * Megabyte;

    private static readonly IReadOnlyDictionary<MediaPurpose, MediaPolicy> Policies =
        new Dictionary<MediaPurpose, MediaPolicy>
        {
            [MediaPurpose.UserAvatar] = new(
                MediaPurpose.UserAvatar,
                MediaKind.Image,
                5 * Megabyte,
                ["image/jpeg", "image/png", "image/webp"]),

            [MediaPurpose.CourseCover] = new(
                MediaPurpose.CourseCover,
                MediaKind.Image,
                10 * Megabyte,
                ["image/jpeg", "image/png", "image/webp"]),

            [MediaPurpose.MarkdownImage] = new(
                MediaPurpose.MarkdownImage,
                MediaKind.Image,
                10 * Megabyte,
                ["image/jpeg", "image/png", "image/webp", "image/gif"]),

            [MediaPurpose.OfficePhoto] = new(
                MediaPurpose.OfficePhoto,
                MediaKind.Image,
                10 * Megabyte,
                ["image/jpeg", "image/png", "image/webp"]),

            [MediaPurpose.Attachment] = new(
                MediaPurpose.Attachment,
                MediaKind.Document,
                50 * Megabyte,
                [
                    "application/pdf",
                    "application/zip",
                    "text/plain",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ]),

            [MediaPurpose.VideoLesson] = new(
                MediaPurpose.VideoLesson,
                MediaKind.Video,
                2 * Gigabyte,
                ["video/mp4", "video/webm"]),
        };

    public static IReadOnlyCollection<MediaPolicy> GetAll() => Policies.Values.ToArray();

    public static Result<MediaPolicy, Error> Get(MediaPurpose purpose)
    {
        if (!Policies.TryGetValue(purpose, out MediaPolicy? policy))
        {
            return Error.Validation(
                "media.policy.unknown",
                $"Политика для назначения {purpose} не настроена.",
                "purpose");
        }

        return policy;
    }
}
