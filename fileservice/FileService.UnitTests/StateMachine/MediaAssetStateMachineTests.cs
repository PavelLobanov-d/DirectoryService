using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.StateMachine;

public sealed class MediaAssetStateMachineTests
{
    [Fact]
    public void NewAsset_IsPendingUpload()
    {
        MediaAsset asset = CreateAsset(temporary: true);

        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
        Assert.NotEqual(Guid.Empty, asset.Id.Value);
        Assert.Equal(7, asset.Id.Value.Version);
    }

    [Fact]
    public void PendingAsset_CanBeginUpload()
    {
        MediaAsset asset = CreateAsset(temporary: true);

        var result = asset.BeginUpload(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Uploading, asset.Status);
    }

    [Fact]
    public void UploadingAsset_CanBecomeReady()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);

        var result = asset.MarkReady(CreateStorage(asset), Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Ready, asset.Status);
        Assert.NotNull(asset.Storage);
    }

    [Fact]
    public void PendingAsset_CannotBecomeReady()
    {
        MediaAsset asset = CreateAsset(temporary: true);

        var result = asset.MarkReady(CreateStorage(asset), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.status.upload_required", result.Error.Code);
    }

    [Fact]
    public void ReadyAsset_CannotBeginUploadAgain()
    {
        MediaAsset asset = CreateReadyAsset();

        var result = asset.BeginUpload(Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.status.invalid_transition", result.Error.Code);
        Assert.Equal(MediaStatus.Ready, asset.Status);
    }

    [Fact]
    public void DeletedAsset_CannotBecomeReady()
    {
        MediaAsset asset = CreateReadyAsset();
        asset.Delete(Now);

        var result = asset.MarkReady(CreateStorage(asset), Now);

        Assert.True(result.IsFailure);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
    }

    [Fact]
    public void DeletedAsset_IsTerminal()
    {
        MediaAsset asset = CreateReadyAsset();
        asset.Delete(Now);

        Assert.True(asset.BeginUpload(Now).IsFailure);
        Assert.True(asset.Delete(Now).IsFailure);
        Assert.True(asset.RetryUpload(Now).IsFailure);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
    }

    [Fact]
    public void FailedAsset_CanBeRetried()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkFailed(MediaFailureReason.Create("S3 timeout").Value, Now);

        Assert.Equal(MediaStatus.Failed, asset.Status);
        Assert.NotNull(asset.FailureReason);

        var result = asset.RetryUpload(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
        Assert.Null(asset.FailureReason);
    }

    [Fact]
    public void FailedAsset_CannotBecomeReadyWithoutRetry()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkFailed(MediaFailureReason.Create("S3 timeout").Value, Now);

        var result = asset.MarkReady(CreateStorage(asset), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.status.upload_required", result.Error.Code);
    }

    [Fact]
    public void ReadyAsset_CanBeDeleted()
    {
        MediaAsset asset = CreateReadyAsset();

        var result = asset.Delete(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.NotNull(asset.DeletedAt);
    }

    [Fact]
    public void TemporaryAsset_CanExpireAfterLifetime()
    {
        MediaAsset asset = CreateAsset(temporary: true);

        var result = asset.Expire(Now.AddHours(25));

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Expired, asset.Status);
    }

    [Fact]
    public void TemporaryAsset_CannotExpireBeforeLifetime()
    {
        MediaAsset asset = CreateAsset(temporary: true);

        var result = asset.Expire(Now.AddHours(1));

        Assert.True(result.IsFailure);
        Assert.Equal("media.expire.not_due", result.Error.Code);
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
    }

    [Fact]
    public void NonTemporaryAsset_CannotExpire()
    {
        MediaAsset asset = CreateAsset();

        var result = asset.Expire(Now.AddDays(30));

        Assert.True(result.IsFailure);
        Assert.Equal("media.expire.not_temporary", result.Error.Code);
    }

    [Fact]
    public void TemporaryReadyAsset_CanBeAttached()
    {
        MediaAsset asset = CreateReadyAsset(temporary: true);
        EntityReference target = Target();

        var result = asset.AttachTo(target, Now);

        Assert.True(result.IsSuccess);
        Assert.False(asset.IsTemporary);
        Assert.Null(asset.ExpiresAt);
        Assert.Equal(target.Id, asset.TargetEntityId);
        Assert.Equal(target.Type.Value, asset.TargetEntityType);
        Assert.Equal(MediaStatus.Ready, asset.Status);
    }

    [Fact]
    public void AttachedAsset_CannotBeAttachedAgain()
    {
        MediaAsset asset = CreateReadyAsset(temporary: true);
        asset.AttachTo(Target(), Now);

        var result = asset.AttachTo(Target(), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.attach.not_temporary", result.Error.Code);
    }

    [Fact]
    public void TemporaryPendingAsset_CannotBeAttached()
    {
        MediaAsset asset = CreateAsset(temporary: true);

        var result = asset.AttachTo(Target(), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.attach.not_ready", result.Error.Code);
        Assert.True(asset.IsTemporary);
    }

    [Fact]
    public void ReadyAsset_RejectsStorageFromAnotherAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        MediaAsset other = CreateAsset(temporary: true);
        asset.BeginUpload(Now);

        var result = asset.MarkReady(CreateStorage(other), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage.asset_mismatch", result.Error.Code);
        Assert.Equal(MediaStatus.Uploading, asset.Status);
    }

    [Fact]
    public void ReadyAsset_RejectsStorageWithDifferentContentType()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);

        var result = asset.MarkReady(CreateStorage(asset, contentType: "image/webp"), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage.content_type_mismatch", result.Error.Code);
    }

    [Fact]
    public void ReadyAsset_RejectsStorageWithDifferentSize()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);

        var result = asset.MarkReady(CreateStorage(asset, size: 2048), Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage.size_mismatch", result.Error.Code);
    }

    private static MediaAsset CreateReadyAsset(bool temporary = false)
    {
        MediaAsset asset = CreateAsset(temporary: temporary);
        asset.BeginUpload(Now);
        Assert.True(asset.MarkReady(CreateStorage(asset), Now).IsSuccess);
        return asset;
    }
}
