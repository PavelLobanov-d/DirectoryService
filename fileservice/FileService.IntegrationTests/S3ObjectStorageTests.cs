using System.Net.Http.Headers;
using System.Text;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using FileService.IntegrationTests.Infrastructure;
using Xunit;

namespace FileService.IntegrationTests;

[Collection(FileServiceTestCollection.Name)]
public sealed class S3ObjectStorageTests : IAsyncLifetime
{
    private readonly FileServiceTestFixture _fixture;
    private readonly HttpClient _httpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    private readonly IObjectStorage _storage;
    private readonly BucketName _bucket;

    public S3ObjectStorageTests(FileServiceTestFixture fixture)
    {
        _fixture = fixture;
        _storage = fixture.ObjectStorage;
        _bucket = fixture.DocumentsBucketName;
    }

    public Task InitializeAsync() => _fixture.ResetAsync();

    public Task DisposeAsync()
    {
        _httpClient.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task EnsureBucket_IsIdempotent()
    {
        var first = await _storage.EnsureBucketAsync(_bucket);
        var second = await _storage.EnsureBucketAsync(_bucket);

        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Message : null);
        Assert.True(second.IsSuccess);
    }

    [Fact]
    public async Task FullFlow_UploadMetadataDownloadDelete()
    {
        Assert.True((await _storage.EnsureBucketAsync(_bucket)).IsSuccess);

        byte[] payload = Encoding.UTF8.GetBytes("File Service integration test payload.");
        MediaAsset asset = CreateAsset(payload.Length);
        StorageKey key = StorageKeyFactory.Create(asset).Value;

        var uploadUrl = await _storage.GenerateUploadUrlAsync(_bucket, key, asset.ContentType);

        Assert.True(uploadUrl.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(uploadUrl.Value.Url));

        using (var content = new ByteArrayContent(payload))
        {
            content.Headers.ContentType = new MediaTypeHeaderValue(asset.ContentType.Value);

            using HttpResponseMessage response = await _httpClient.PutAsync(uploadUrl.Value.Url, content);
            string body = await response.Content.ReadAsStringAsync();

            Assert.True(response.IsSuccessStatusCode, body);
        }

        var metadata = await _storage.GetObjectMetadataAsync(_bucket, key);

        Assert.True(metadata.IsSuccess);
        Assert.Equal(payload.Length, metadata.Value.SizeBytes);
        Assert.Equal(asset.ContentType.Value, metadata.Value.ContentType.Value);
        Assert.False(string.IsNullOrWhiteSpace(metadata.Value.ETag));

        var downloadUrl = await _storage.GenerateDownloadUrlAsync(_bucket, key);

        Assert.True(downloadUrl.IsSuccess);

        byte[] downloaded = await _httpClient.GetByteArrayAsync(downloadUrl.Value.Url);

        Assert.Equal(payload, downloaded);

        Assert.True((await _storage.DeleteObjectAsync(_bucket, key)).IsSuccess);
        Assert.True((await _storage.DeleteObjectAsync(_bucket, key)).IsSuccess);

        var afterDelete = await _storage.GetObjectMetadataAsync(_bucket, key);

        Assert.True(afterDelete.IsFailure);
        Assert.Equal("storage.object.not_found", afterDelete.Error.Code);
    }

    [Fact]
    public async Task UploadUrl_RejectsDifferentContentType()
    {
        Assert.True((await _storage.EnsureBucketAsync(_bucket)).IsSuccess);

        byte[] payload = new byte[32];
        MediaAsset asset = CreateAsset(payload.Length);
        StorageKey key = StorageKeyFactory.Create(asset).Value;

        var uploadUrl = await _storage.GenerateUploadUrlAsync(_bucket, key, asset.ContentType);

        Assert.True(uploadUrl.IsSuccess);

        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

        using HttpResponseMessage response = await _httpClient.PutAsync(uploadUrl.Value.Url, content);

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task PresignedUrl_UsesPublicEndpointAndRemainsValid()
    {
        Assert.True((await _storage.EnsureBucketAsync(_bucket)).IsSuccess);

        byte[] payload = Encoding.UTF8.GetBytes("public endpoint payload");
        MediaAsset asset = CreateAsset(payload.Length);
        StorageKey key = StorageKeyFactory.Create(asset).Value;

        var uploadUrl = await _storage.GenerateUploadUrlAsync(_bucket, key, asset.ContentType);

        Assert.True(uploadUrl.IsSuccess);
        Assert.StartsWith(_fixture.PublicEndpoint, uploadUrl.Value.Url, StringComparison.Ordinal);

        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue(asset.ContentType.Value);

        using HttpResponseMessage response = await _httpClient.PutAsync(uploadUrl.Value.Url, content);
        string body = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode, body);
    }

    private static MediaAsset CreateAsset(int sizeBytes) =>
        MediaAsset.Create(
            MediaPurpose.Attachment,
            FileName.Create("integration-test.txt").Value,
            MimeType.Create("text/plain").Value,
            MediaSize.Create(sizeBytes).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            target: null,
            isTemporary: true,
            TimeSpan.FromHours(1),
            DateTime.UtcNow).Value;
}
