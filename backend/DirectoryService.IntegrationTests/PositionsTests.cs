using System.Net;
using System.Net.Http.Json;
using DirectoryService.Contracts;
using DirectoryService.Contracts.PositionsMatrix;
using DirectoryService.IntegrationTests.Infrastructure;
using Xunit;

namespace DirectoryService.IntegrationTests;

public sealed class PositionsTests : IntegrationTestBase
{
    public PositionsTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task CreateAndRenameChildPosition_ReturnsUpdatedPath()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager", "manager", rootId);

        HttpResponseMessage createdResponse = await Client.GetAsync($"/positions/{childId}");
        ApiEnvelope<GetPositionMatrixResponse> createdEnvelope =
            await ReadEnvelopeAsync<GetPositionMatrixResponse>(createdResponse);

        Assert.Equal(HttpStatusCode.OK, createdResponse.StatusCode);
        Assert.NotNull(createdEnvelope.Result);
        Assert.Equal("director.manager", createdEnvelope.Result.Path);

        HttpResponseMessage updateResponse = await Client.PutAsJsonAsync(
            $"/positions/{childId}",
            new { newName = "Senior Manager", newSlug = "seniormanager" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        HttpResponseMessage updatedResponse = await Client.GetAsync($"/positions/{childId}");
        ApiEnvelope<GetPositionMatrixResponse> updatedEnvelope =
            await ReadEnvelopeAsync<GetPositionMatrixResponse>(updatedResponse);

        Assert.Equal(HttpStatusCode.OK, updatedResponse.StatusCode);
        Assert.NotNull(updatedEnvelope.Result);
        Assert.Equal("director.seniormanager", updatedEnvelope.Result.Path);
    }

    [Fact]
    public async Task CreatePosition_WithDigitSlug_ReturnsPath()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager 2", "manager2", rootId);

        HttpResponseMessage response = await Client.GetAsync($"/positions/{childId}");
        ApiEnvelope<GetPositionMatrixResponse> envelope =
            await ReadEnvelopeAsync<GetPositionMatrixResponse>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Equal("director.manager2", envelope.Result.Path);
    }

    [Fact]
    public async Task DeletePosition_SoftDeletesAndHidesFromReads()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager", "manager", rootId);

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/positions/{childId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        ApiEnvelope<bool?> deleteEnvelope = await ReadEnvelopeAsync<bool?>(deleteResponse);
        Assert.False(deleteEnvelope.IsError);
        Assert.True(deleteEnvelope.Result == true);

        Assert.Equal(1, await CountRowsAsync("positionsmatrix", "id", childId));
        Assert.True(await IsSoftDeletedAsync("positionsmatrix", "id", childId));

        HttpResponseMessage getResponse = await Client.GetAsync($"/positions/{childId}");
        ApiEnvelope<GetPositionMatrixResponse> getEnvelope =
            await ReadEnvelopeAsync<GetPositionMatrixResponse>(getResponse);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.NotNull(getEnvelope.Result);
        Assert.NotNull(getEnvelope.Result.DeletedAt);

        HttpResponseMessage listResponse = await Client.GetAsync("/positions");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> listEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(listResponse);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.NotNull(listEnvelope.Result);
        Assert.DoesNotContain(listEnvelope.Result.Items, position => position.Id == childId);
    }

    [Fact]
    public async Task RestorePosition_RestoresSoftDeletedPosition()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager", "manager", rootId);

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/positions/{childId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        HttpResponseMessage restoreResponse =
            await Client.PostAsync($"/positions/{childId}/restore", content: null);
        ApiEnvelope<bool?> restoreEnvelope =
            await ReadEnvelopeAsync<bool?>(restoreResponse);

        Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);
        Assert.False(restoreEnvelope.IsError);
        Assert.True(restoreEnvelope.Result == true);
        Assert.False(await IsSoftDeletedAsync("positionsmatrix", "id", childId));

        HttpResponseMessage getResponse = await Client.GetAsync($"/positions/{childId}");
        ApiEnvelope<GetPositionMatrixResponse> getEnvelope =
            await ReadEnvelopeAsync<GetPositionMatrixResponse>(getResponse);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.NotNull(getEnvelope.Result);
        Assert.Null(getEnvelope.Result.DeletedAt);
    }

    [Fact]
    public async Task Search_ReturnsMatchesWithLtreeAncestorsAndValidatesQueryLength()
    {
        Guid directorId = await CreatePositionAsync("Director", "director");
        Guid managerId = await CreatePositionAsync("Manager", "manager", directorId);
        Guid engineerId = await CreatePositionAsync("Engineer", "engineer", managerId);

        HttpResponseMessage response = await Client.GetAsync("/positions/search?q=ENGI");
        ApiEnvelope<List<PositionMatrixTreeSearchItemResponse>> envelope =
            await ReadEnvelopeAsync<List<PositionMatrixTreeSearchItemResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        PositionMatrixTreeSearchItemResponse item = Assert.Single(envelope.Result);
        Assert.Equal(engineerId, item.Id);
        Assert.Equal("director.manager.engineer", item.Path);
        Assert.Equal(2, item.Depth);
        Assert.False(item.HasChildren);
        Assert.Equal(0, item.ChildrenCount);
        Assert.Equal(2, item.Ancestors.Count);
        Assert.Equal(directorId, item.Ancestors[0].Id);
        Assert.Equal(managerId, item.Ancestors[1].Id);

        HttpResponseMessage shortResponse = await Client.GetAsync("/positions/search?q=e");
        Assert.Equal(HttpStatusCode.BadRequest, shortResponse.StatusCode);

        HttpResponseMessage emptyResponse = await Client.GetAsync("/positions/search");
        Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);
    }

    [Fact]
    public async Task Search_ExcludesSoftDeletedPositions()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager", "manager", rootId);

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/positions/{childId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        HttpResponseMessage response = await Client.GetAsync("/positions/search?q=manager");
        ApiEnvelope<List<PositionMatrixTreeSearchItemResponse>> envelope =
            await ReadEnvelopeAsync<List<PositionMatrixTreeSearchItemResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Empty(envelope.Result);

        HttpResponseMessage deletedResponse =
            await Client.GetAsync("/positions/search?q=manager&isDeleted=true");
        ApiEnvelope<List<PositionMatrixTreeSearchItemResponse>> deletedEnvelope =
            await ReadEnvelopeAsync<List<PositionMatrixTreeSearchItemResponse>>(deletedResponse);

        Assert.Equal(HttpStatusCode.OK, deletedResponse.StatusCode);
        Assert.NotNull(deletedEnvelope.Result);
        Assert.Equal(childId, Assert.Single(deletedEnvelope.Result).Id);
    }

    [Fact]
    public async Task GetChildren_ReturnsDirectChildrenOrderedByNameWithGrandchildIds()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid analystId = await CreatePositionAsync("Analyst", "analyst", rootId);
        Guid managerId = await CreatePositionAsync("Manager", "manager", rootId);
        Guid engineerId = await CreatePositionAsync("Engineer", "engineer", managerId);

        HttpResponseMessage response = await Client.GetAsync($"/positions/{rootId}/children");
        ApiEnvelope<List<GetPositionMatrixResponse>> envelope =
            await ReadEnvelopeAsync<List<GetPositionMatrixResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Equal(2, envelope.Result.Count);
        Assert.Equal(analystId, envelope.Result[0].Id);
        Assert.Equal(managerId, envelope.Result[1].Id);
        Assert.Equal(rootId, envelope.Result[0].ParentId);
        Assert.Equal(rootId, envelope.Result[1].ParentId);
        Assert.Empty(envelope.Result[0].ChildsIds);
        Assert.Equal(new[] { engineerId }, envelope.Result[1].ChildsIds);

        HttpResponseMessage missingResponse =
            await Client.GetAsync($"/positions/{Guid.NewGuid()}/children");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
    }

    [Fact]
    public async Task GetChildren_ExcludesSoftDeletedChildren()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager", "manager", rootId);

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/positions/{childId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        HttpResponseMessage response = await Client.GetAsync($"/positions/{rootId}/children");
        ApiEnvelope<List<GetPositionMatrixResponse>> envelope =
            await ReadEnvelopeAsync<List<GetPositionMatrixResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Empty(envelope.Result);
    }

    [Fact]
    public async Task GetChildren_IncludesSoftDeletedChildrenWhenRequested()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid activeChildId = await CreatePositionAsync("Active", "active", rootId);
        Guid deletedChildId = await CreatePositionAsync("Deleted", "deleted", rootId);
        Guid deletedGrandchildId =
            await CreatePositionAsync("Deleted Grandchild", "deletedgrandchild", activeChildId);

        HttpResponseMessage deleteChildResponse =
            await Client.DeleteAsync($"/positions/{deletedChildId}");
        Assert.Equal(HttpStatusCode.OK, deleteChildResponse.StatusCode);

        HttpResponseMessage deleteGrandchildResponse =
            await Client.DeleteAsync($"/positions/{deletedGrandchildId}");
        Assert.Equal(HttpStatusCode.OK, deleteGrandchildResponse.StatusCode);

        HttpResponseMessage response =
            await Client.GetAsync($"/positions/{rootId}/children?includeDeleted=true");
        ApiEnvelope<List<GetPositionMatrixResponse>> envelope =
            await ReadEnvelopeAsync<List<GetPositionMatrixResponse>>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Equal(2, envelope.Result.Count);
        Assert.Contains(envelope.Result, child => child.Id == activeChildId);
        Assert.Contains(envelope.Result, child => child.Id == deletedChildId);

        GetPositionMatrixResponse activeChild =
            Assert.Single(envelope.Result, child => child.Id == activeChildId);
        Assert.Contains(deletedGrandchildId, activeChild.ChildsIds);

        HttpResponseMessage defaultResponse =
            await Client.GetAsync($"/positions/{activeChildId}/children");
        ApiEnvelope<List<GetPositionMatrixResponse>> defaultEnvelope =
            await ReadEnvelopeAsync<List<GetPositionMatrixResponse>>(defaultResponse);

        Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
        Assert.NotNull(defaultEnvelope.Result);
        Assert.Empty(defaultEnvelope.Result);
    }

    [Fact]
    public async Task ListPositions_FiltersSortsPaginatesAndIncludesDeleted()
    {
        Guid alphaId = await CreatePositionAsync("Alpha Role", "alpharole");
        Guid betaId = await CreatePositionAsync("Beta Role", "betarole");
        Guid gammaId = await CreatePositionAsync("Gamma Role", "gammarole");

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/positions/{betaId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        HttpResponseMessage firstPageResponse = await Client.GetAsync(
            "/positions?sortBy=name&sortDir=desc&pageSize=1");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> firstPageEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(firstPageResponse);

        Assert.Equal(HttpStatusCode.OK, firstPageResponse.StatusCode);
        Assert.NotNull(firstPageEnvelope.Result);
        Assert.Equal(2L, firstPageEnvelope.Result.TotalCount);
        Assert.Single(firstPageEnvelope.Result.Items);
        Assert.Equal(gammaId, firstPageEnvelope.Result.Items[0].Id);

        HttpResponseMessage secondPageResponse = await Client.GetAsync(
            "/positions?sortBy=name&sortDir=asc&page=2&pageSize=1");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> secondPageEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(secondPageResponse);

        Assert.Equal(HttpStatusCode.OK, secondPageResponse.StatusCode);
        Assert.NotNull(secondPageEnvelope.Result);
        Assert.Equal(2L, secondPageEnvelope.Result.TotalCount);
        Assert.Single(secondPageEnvelope.Result.Items);
        Assert.Equal(gammaId, secondPageEnvelope.Result.Items[0].Id);

        HttpResponseMessage deletedResponse =
            await Client.GetAsync("/positions?isDeleted=true&search=beta");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> deletedEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(deletedResponse);

        Assert.Equal(HttpStatusCode.OK, deletedResponse.StatusCode);
        Assert.NotNull(deletedEnvelope.Result);
        Assert.Equal(1L, deletedEnvelope.Result.TotalCount);
        Assert.Single(deletedEnvelope.Result.Items);
        Assert.Equal(betaId, deletedEnvelope.Result.Items[0].Id);

        HttpResponseMessage searchResponse = await Client.GetAsync("/positions?search=alpha");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> searchEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(searchResponse);

        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        Assert.NotNull(searchEnvelope.Result);
        Assert.Equal(1L, searchEnvelope.Result.TotalCount);
        Assert.Equal(alphaId, searchEnvelope.Result.Items[0].Id);

        HttpResponseMessage excludedResponse =
            await Client.GetAsync($"/positions?excludedIds={gammaId}");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> excludedEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(excludedResponse);

        Assert.Equal(HttpStatusCode.OK, excludedResponse.StatusCode);
        Assert.NotNull(excludedEnvelope.Result);
        Assert.Equal(1L, excludedEnvelope.Result.TotalCount);
        Assert.Equal(alphaId, excludedEnvelope.Result.Items[0].Id);
    }

    [Fact]
    public async Task ListPositions_ExcludesSubtrees()
    {
        Guid rootId = await CreatePositionAsync("Director", "director");
        Guid childId = await CreatePositionAsync("Manager", "manager", rootId);

        HttpResponseMessage rootExcludedResponse =
            await Client.GetAsync($"/positions?excludedIds={rootId}");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> rootExcludedEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(rootExcludedResponse);

        Assert.Equal(HttpStatusCode.OK, rootExcludedResponse.StatusCode);
        Assert.NotNull(rootExcludedEnvelope.Result);
        Assert.Equal(0L, rootExcludedEnvelope.Result.TotalCount);
        Assert.Empty(rootExcludedEnvelope.Result.Items);

        HttpResponseMessage childExcludedResponse =
            await Client.GetAsync($"/positions?excludedIds={childId}");
        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> childExcludedEnvelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(childExcludedResponse);

        Assert.Equal(HttpStatusCode.OK, childExcludedResponse.StatusCode);
        Assert.NotNull(childExcludedEnvelope.Result);
        Assert.Equal(1L, childExcludedEnvelope.Result.TotalCount);
        Assert.Equal(rootId, childExcludedEnvelope.Result.Items[0].Id);
    }

    [Theory]
    [InlineData("/positions?page=0")]
    [InlineData("/positions?sortBy=rawSql")]
    [InlineData("/positions?sortDir=sideways")]
    public async Task ListPositions_InvalidParameters_ReturnBadRequest(string url)
    {
        HttpResponseMessage response = await Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        ApiEnvelope<PagedResult<GetPositionMatrixResponse>> envelope =
            await ReadEnvelopeAsync<PagedResult<GetPositionMatrixResponse>>(response);

        Assert.True(envelope.IsError);
        Assert.NotNull(envelope.Errors);
        Assert.Contains(envelope.Errors, error => error.Code == "value.is.invalid");
    }
}
