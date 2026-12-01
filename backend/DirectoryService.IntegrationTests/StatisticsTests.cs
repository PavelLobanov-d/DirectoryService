using System.Net;
using System.Net.Http.Json;
using DirectoryService.Contracts.Statistics;
using DirectoryService.IntegrationTests.Infrastructure;
using Shared.Kernel.Statistics;
using Xunit;

namespace DirectoryService.IntegrationTests;

public sealed class StatisticsTests : IntegrationTestBase
{
    public StatisticsTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task GetByObjectId_ReturnsRecordsAndFiltersByLevel()
    {
        Guid locationId = await CreateLocationAsync("Statistics Office", "Statistics street 1");

        HttpResponseMessage response = await Client.GetAsync(
            $"/statistics/by-object/{locationId}");
        ApiEnvelope<List<StatisticaResponse>> envelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        StatisticaResponse record = Assert.Single(
            envelope.Result,
            item => item.ObjectId == locationId);
        Assert.Equal((int)Statistica.Level.INFO, record.Level);
        Assert.Equal((int)Statistica.Action.CREATE, record.Action);

        HttpResponseMessage matchingLevelResponse = await Client.GetAsync(
            $"/statistics/by-object/{locationId}?level=10");
        ApiEnvelope<List<StatisticaResponse>> matchingLevelEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(matchingLevelResponse);

        Assert.Equal(HttpStatusCode.OK, matchingLevelResponse.StatusCode);
        Assert.NotNull(matchingLevelEnvelope.Result);
        Assert.NotEmpty(matchingLevelEnvelope.Result);

        HttpResponseMessage otherLevelResponse = await Client.GetAsync(
            $"/statistics/by-object/{locationId}?level=20");
        ApiEnvelope<List<StatisticaResponse>> otherLevelEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(otherLevelResponse);

        Assert.Equal(HttpStatusCode.OK, otherLevelResponse.StatusCode);
        Assert.NotNull(otherLevelEnvelope.Result);
        Assert.Empty(otherLevelEnvelope.Result);
    }

    [Fact]
    public async Task GetByParentId_ReturnsChildObjectRecords()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid childChiefId = await CreatePositionAsync("Manager", "manager", chiefId);
        Guid locationId = await CreateLocationAsync("Parent Office", "Parent street 1");

        Guid rootId = await CreateDepartmentAsync(
            "Statistics Root",
            "statisticsroot",
            chiefId,
            locationsId: locationId);
        Guid childId = await CreateDepartmentAsync(
            "Statistics Child",
            "statisticschild",
            childChiefId,
            rootId,
            locationId);

        HttpResponseMessage response = await Client.GetAsync(
            $"/statistics/by-parent/{rootId}");
        ApiEnvelope<List<StatisticaResponse>> envelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Contains(
            envelope.Result,
            item => item.ObjectId == childId
                && item.ParentId == rootId
                && item.Action == (int)Statistica.Action.ATTACH);
        Assert.All(envelope.Result, item => Assert.Equal(rootId, item.ParentId));

        HttpResponseMessage rootObjectResponse = await Client.GetAsync(
            $"/statistics/by-object/{rootId}");
        ApiEnvelope<List<StatisticaResponse>> rootObjectEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(rootObjectResponse);

        Assert.NotNull(rootObjectEnvelope.Result);
        Assert.Contains(
            rootObjectEnvelope.Result,
            item => item.ObjectId == rootId
                && item.ParentId == childId
                && item.Action == (int)Statistica.Action.ATTACH);

        HttpResponseMessage missingResponse = await Client.GetAsync(
            $"/statistics/by-parent/{Guid.NewGuid()}");
        ApiEnvelope<List<StatisticaResponse>> missingEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(missingResponse);

        Assert.Equal(HttpStatusCode.OK, missingResponse.StatusCode);
        Assert.NotNull(missingEnvelope.Result);
        Assert.Empty(missingEnvelope.Result);
    }

    [Fact]
    public async Task ChangeDepartmentParent_WritesDetachAndAttachStatistics()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid childChiefId = await CreatePositionAsync("Manager", "manager", chiefId);
        Guid locationId = await CreateLocationAsync("Move Office", "Move street 1");

        Guid firstRootId = await CreateDepartmentAsync(
            "First Move Root",
            "firstmoveroot",
            chiefId,
            locationsId: locationId);
        Guid secondRootId = await CreateDepartmentAsync(
            "Second Move Root",
            "secondmoveroot",
            chiefId,
            locationsId: locationId);
        Guid childId = await CreateDepartmentAsync(
            "Moved Child",
            "movedchild",
            childChiefId,
            firstRootId,
            locationId);

        HttpResponseMessage moveResponse = await Client.PutAsJsonAsync(
            $"/departments/{childId}/parent",
            new { parentId = secondRootId });
        Assert.Equal(HttpStatusCode.OK, moveResponse.StatusCode);

        HttpResponseMessage objectResponse = await Client.GetAsync(
            $"/statistics/by-object/{childId}");
        ApiEnvelope<List<StatisticaResponse>> objectEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(objectResponse);

        Assert.NotNull(objectEnvelope.Result);
        Assert.Contains(
            objectEnvelope.Result,
            item => item.Action == (int)Statistica.Action.DETACH
                && item.ParentId == firstRootId);
        Assert.Contains(
            objectEnvelope.Result,
            item => item.Action == (int)Statistica.Action.ATTACH
                && item.ParentId == secondRootId);

        HttpResponseMessage parentResponse = await Client.GetAsync(
            $"/statistics/by-parent/{secondRootId}");
        ApiEnvelope<List<StatisticaResponse>> parentEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(parentResponse);

        Assert.NotNull(parentEnvelope.Result);
        Assert.Contains(
            parentEnvelope.Result,
            item => item.ObjectId == childId
                && item.Action == (int)Statistica.Action.ATTACH);

        HttpResponseMessage oldParentResponse = await Client.GetAsync(
            $"/statistics/by-object/{firstRootId}");
        ApiEnvelope<List<StatisticaResponse>> oldParentEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(oldParentResponse);

        Assert.NotNull(oldParentEnvelope.Result);
        Assert.Contains(
            oldParentEnvelope.Result,
            item => item.ObjectId == firstRootId
                && item.ParentId == childId
                && item.Action == (int)Statistica.Action.DETACH);

        HttpResponseMessage newParentResponse = await Client.GetAsync(
            $"/statistics/by-object/{secondRootId}");
        ApiEnvelope<List<StatisticaResponse>> newParentEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(newParentResponse);

        Assert.NotNull(newParentEnvelope.Result);
        Assert.Contains(
            newParentEnvelope.Result,
            item => item.ObjectId == secondRootId
                && item.ParentId == childId
                && item.Action == (int)Statistica.Action.ATTACH);
    }

    [Fact]
    public async Task LinkAndDetachLocation_WritesStatisticsForLocation()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid departmentLocationId = await CreateLocationAsync("Main Office", "Main street 1");
        Guid linkedLocationId = await CreateLocationAsync("Linked Office", "Linked street 2");

        Guid departmentId = await CreateDepartmentAsync(
            "Statistics Department",
            "statisticsdepartment",
            chiefId,
            locationsId: departmentLocationId);

        HttpResponseMessage linkResponse = await Client.PatchAsync(
            $"/departments/{departmentId}/locations/{linkedLocationId}",
            content: null);
        Assert.Equal(HttpStatusCode.Created, linkResponse.StatusCode);

        HttpResponseMessage detachResponse = await Client.DeleteAsync(
            $"/departments/{departmentId}/locations/{linkedLocationId}");
        Assert.Equal(HttpStatusCode.OK, detachResponse.StatusCode);

        HttpResponseMessage response = await Client.GetAsync(
            $"/statistics/by-object/{linkedLocationId}");
        ApiEnvelope<List<StatisticaResponse>> envelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(response);

        Assert.NotNull(envelope.Result);
        Assert.Contains(
            envelope.Result,
            item => item.Action == (int)Statistica.Action.ATTACH
                && item.ParentId == departmentId);
        Assert.Contains(
            envelope.Result,
            item => item.Action == (int)Statistica.Action.DETACH
                && item.ParentId == departmentId);

        HttpResponseMessage departmentResponse = await Client.GetAsync(
            $"/statistics/by-object/{departmentId}");
        ApiEnvelope<List<StatisticaResponse>> departmentEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(departmentResponse);

        Assert.NotNull(departmentEnvelope.Result);
        Assert.Contains(
            departmentEnvelope.Result,
            item => item.Action == (int)Statistica.Action.ATTACH
                && item.ParentId == linkedLocationId);
        Assert.Contains(
            departmentEnvelope.Result,
            item => item.Action == (int)Statistica.Action.DETACH
                && item.ParentId == linkedLocationId);
    }

    [Fact]
    public async Task ChangePositionParent_WritesDetachAndAttachStatistics()
    {
        Guid firstRootId = await CreatePositionAsync("First Move Position", "firstmoveposition");
        Guid secondRootId = await CreatePositionAsync("Second Move Position", "secondmoveposition");
        Guid childId = await CreatePositionAsync("Moved Position", "movedposition", firstRootId);

        HttpResponseMessage moveResponse = await Client.PutAsJsonAsync(
            $"/positions/{childId}/parent",
            new { parentId = secondRootId });
        Assert.Equal(HttpStatusCode.OK, moveResponse.StatusCode);

        HttpResponseMessage response = await Client.GetAsync(
            $"/statistics/by-object/{childId}");
        ApiEnvelope<List<StatisticaResponse>> envelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(response);

        Assert.NotNull(envelope.Result);
        Assert.Contains(
            envelope.Result,
            item => item.Action == (int)Statistica.Action.DETACH
                && item.ParentId == firstRootId);
        Assert.Contains(
            envelope.Result,
            item => item.Action == (int)Statistica.Action.ATTACH
                && item.ParentId == secondRootId);

        HttpResponseMessage oldParentResponse = await Client.GetAsync(
            $"/statistics/by-object/{firstRootId}");
        ApiEnvelope<List<StatisticaResponse>> oldParentEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(oldParentResponse);

        Assert.NotNull(oldParentEnvelope.Result);
        Assert.Contains(
            oldParentEnvelope.Result,
            item => item.ObjectId == firstRootId
                && item.ParentId == childId
                && item.Action == (int)Statistica.Action.DETACH);

        HttpResponseMessage newParentResponse = await Client.GetAsync(
            $"/statistics/by-object/{secondRootId}");
        ApiEnvelope<List<StatisticaResponse>> newParentEnvelope =
            await ReadEnvelopeAsync<List<StatisticaResponse>>(newParentResponse);

        Assert.NotNull(newParentEnvelope.Result);
        Assert.Contains(
            newParentEnvelope.Result,
            item => item.ObjectId == secondRootId
                && item.ParentId == childId
                && item.Action == (int)Statistica.Action.ATTACH);
    }
}


