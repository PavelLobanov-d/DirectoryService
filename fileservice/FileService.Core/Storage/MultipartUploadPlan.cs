namespace FileService.Core.Storage;

public sealed record MultipartUploadPlan(long ChunkSizeBytes, int PartCount);
