using System.Net;
using System.Net.Http.Json;
using DirectoryService.Contracts.Locations;
using DirectoryService.IntegrationTests.Infrastructure;
using Xunit;

namespace DirectoryService.IntegrationTests;

public sealed class LocationAttachmentsTests : IntegrationTestBase
{
    public LocationAttachmentsTests(IntegrationTestFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task AttachReadyOfficePhoto_PersistsAndReturnsContentUrl()
    {
        Guid locationId = await CreateLocationAsync("Attachment Office", "Attachment street 1");
        Guid assetId = Guid.CreateVersion7();
        Fixture.FileServiceClient.SetReady(assetId);

        Guid attachmentId = await AttachAsync(locationId, assetId);

        Assert.Equal(1, await CountRowsAsync("location_attachments"));

        ApiEnvelope<GetLocationResponse> envelope = await GetLocationAsync(locationId);

        Assert.NotNull(envelope.Result);
        LocationAttachmentResponse attachment = Assert.Single(envelope.Result.Attachments);

        Assert.Equal(attachmentId, attachment.Id);
        Assert.Equal(assetId, attachment.MediaAssetId);
        Assert.Equal("OfficePhoto", attachment.Kind);
        Assert.Equal("office-photo.png", attachment.FileName);
        Assert.Equal("image/png", attachment.ContentType);
        Assert.Equal(LocationFileAvailability.Available, attachment.Availability);
        Assert.False(attachment.IsMetadataStale);
        Assert.False(string.IsNullOrWhiteSpace(attachment.ContentUrl));
    }

    [Fact]
    public async Task AttachNotReadyAsset_ReturnsConflict()
    {
        Guid locationId = await CreateLocationAsync("Pending Office", "Pending street 1");
        Guid assetId = Guid.CreateVersion7();
        Fixture.FileServiceClient.SetStatus(assetId, "PendingUpload");

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/locations/{locationId}/attachments",
            new { mediaAssetId = assetId, kind = "OfficePhoto" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        ApiEnvelope<Guid?> envelope = await ReadEnvelopeAsync<Guid?>(response);
        Assert.True(envelope.IsError);
        Assert.Contains(envelope.Errors!, error => error.Code == "location.attachment.asset_not_ready");
        Assert.Equal(0, await CountRowsAsync("location_attachments"));
    }

    [Theory]
    [InlineData("CourseCover", "image/png", "location.attachment.invalid_purpose")]
    [InlineData("OfficePhoto", "application/pdf", "location.attachment.invalid_content_type")]
    public async Task AttachUnsuitableAsset_ReturnsValidation(
        string purpose,
        string contentType,
        string expectedCode)
    {
        Guid locationId = await CreateLocationAsync("Invalid Office", "Invalid street 1");
        Guid assetId = Guid.CreateVersion7();
        Fixture.FileServiceClient.SetReady(assetId, purpose: purpose, contentType: contentType);

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/locations/{locationId}/attachments",
            new { mediaAssetId = assetId, kind = "OfficePhoto" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        ApiEnvelope<Guid?> envelope = await ReadEnvelopeAsync<Guid?>(response);
        Assert.True(envelope.IsError);
        Assert.Contains(envelope.Errors!, error => error.Code == expectedCode);
        Assert.Equal(0, await CountRowsAsync("location_attachments"));
    }

    [Fact]
    public async Task AttachMissingAsset_ReturnsNotFound()
    {
        Guid locationId = await CreateLocationAsync("Missing Office", "Missing street 1");

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/locations/{locationId}/attachments",
            new { mediaAssetId = Guid.CreateVersion7(), kind = "OfficePhoto" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        ApiEnvelope<Guid?> envelope = await ReadEnvelopeAsync<Guid?>(response);
        Assert.True(envelope.IsError);
        Assert.Contains(envelope.Errors!, error => error.Code == "location.attachment.asset_not_found");
    }

    [Fact]
    public async Task AttachWhenFileServiceUnavailable_DoesNotCreateLink()
    {
        Guid locationId = await CreateLocationAsync("Unavailable Office", "Unavailable street 1");
        Fixture.FileServiceClient.SetUnavailable();

        HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/locations/{locationId}/attachments",
            new { mediaAssetId = Guid.CreateVersion7(), kind = "OfficePhoto" });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        ApiEnvelope<Guid?> envelope = await ReadEnvelopeAsync<Guid?>(response);
        Assert.True(envelope.IsError);
        Assert.Contains(envelope.Errors!, error => error.Code == "location.attachment.file_service_unavailable");
        Assert.Equal(0, await CountRowsAsync("location_attachments"));
    }

    [Fact]
    public async Task ReplaceAttachment_ChangesAssetExplicitly()
    {
        Guid locationId = await CreateLocationAsync("Replace Office", "Replace street 1");
        Guid firstAssetId = Guid.CreateVersion7();
        Guid secondAssetId = Guid.CreateVersion7();

        Fixture.FileServiceClient.SetReady(firstAssetId);
        Guid attachmentId = await AttachAsync(locationId, firstAssetId);

        Fixture.FileServiceClient.SetReady(
            secondAssetId,
            fileName: "new-office-photo.webp",
            contentType: "image/webp",
            sizeBytes: 2048);

        HttpResponseMessage response = await Client.PutAsJsonAsync(
            $"/locations/{locationId}/attachments/{attachmentId}",
            new { mediaAssetId = secondAssetId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        ApiEnvelope<GetLocationResponse> envelope = await GetLocationAsync(locationId);
        LocationAttachmentResponse attachment = Assert.Single(envelope.Result!.Attachments);

        Assert.Equal(attachmentId, attachment.Id);
        Assert.Equal(secondAssetId, attachment.MediaAssetId);
        Assert.Equal("new-office-photo.webp", attachment.FileName);
        Assert.Equal(1, await CountRowsAsync("location_attachments"));
    }

    [Fact]
    public async Task DeleteAttachment_RemovesLinkOnly()
    {
        Guid locationId = await CreateLocationAsync("Delete Office", "Delete street 1");
        Guid assetId = Guid.CreateVersion7();
        Fixture.FileServiceClient.SetReady(assetId);
        Guid attachmentId = await AttachAsync(locationId, assetId);

        HttpResponseMessage response = await Client.DeleteAsync(
            $"/locations/{locationId}/attachments/{attachmentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        ApiEnvelope<GetLocationResponse> envelope = await GetLocationAsync(locationId);
        Assert.Empty(envelope.Result!.Attachments);
        Assert.Equal(0, await CountRowsAsync("location_attachments"));

        HttpResponseMessage repeated = await Client.DeleteAsync(
            $"/locations/{locationId}/attachments/{attachmentId}");

        Assert.Equal(HttpStatusCode.NotFound, repeated.StatusCode);
    }

    [Fact]
    public async Task GetLocation_WhenFileServiceUnavailable_ReturnsLocalMetadata()
    {
        Guid locationId = await CreateLocationAsync("Degraded Office", "Degraded street 1");
        Guid assetId = Guid.CreateVersion7();
        Fixture.FileServiceClient.SetReady(assetId);
        await AttachAsync(locationId, assetId);

        Fixture.FileServiceClient.SetUnavailable();

        ApiEnvelope<GetLocationResponse> envelope = await GetLocationAsync(locationId);

        Assert.NotNull(envelope.Result);
        LocationAttachmentResponse attachment = Assert.Single(envelope.Result.Attachments);

        Assert.Equal(LocationFileAvailability.Unavailable, attachment.Availability);
        Assert.Null(attachment.ContentUrl);
        Assert.Equal("office-photo.png", attachment.FileName);
    }

    [Fact]
    public async Task GetLocation_WhenFileMetadataChanged_MarksItStale()
    {
        Guid locationId = await CreateLocationAsync("Stale Office", "Stale street 1");
        Guid assetId = Guid.CreateVersion7();
        Fixture.FileServiceClient.SetReady(assetId);
        await AttachAsync(locationId, assetId);

        Fixture.FileServiceClient.SetReady(assetId, fileName: "renamed-office-photo.png");

        ApiEnvelope<GetLocationResponse> envelope = await GetLocationAsync(locationId);
        LocationAttachmentResponse attachment = Assert.Single(envelope.Result!.Attachments);

        Assert.True(attachment.IsMetadataStale);
        Assert.Equal("renamed-office-photo.png", attachment.FileName);
        Assert.Equal(LocationFileAvailability.Available, attachment.Availability);
    }

    private async Task<Guid> AttachAsync(Guid locationId, Guid assetId)
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            $"/locations/{locationId}/attachments",
            new { mediaAssetId = assetId, kind = "OfficePhoto" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        ApiEnvelope<Guid?> envelope = await ReadEnvelopeAsync<Guid?>(response);
        Assert.False(envelope.IsError);
        Assert.NotNull(envelope.Result);

        return envelope.Result.Value;
    }

    private async Task<ApiEnvelope<GetLocationResponse>> GetLocationAsync(Guid locationId)
    {
        HttpResponseMessage response = await Client.GetAsync($"/locations/{locationId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ReadEnvelopeAsync<GetLocationResponse>(response);
    }
}
