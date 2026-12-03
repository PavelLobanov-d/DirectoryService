using System.Net;
using System.Net.Http.Json;
using DirectoryService.Contracts.Departments;
using DirectoryService.IntegrationTests.Infrastructure;
using Npgsql;
using Xunit;

namespace DirectoryService.IntegrationTests;

public sealed class DepartmentsTests : IntegrationTestBase
{
    public DepartmentsTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task GetDepartment_WithoutChiefPosition_ReturnsNullChiefPositionId()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid locationId = await CreateLocationAsync("No Chief Office", "No Chief street 1");
        Guid departmentId = await CreateDepartmentAsync(
            "No Chief Department",
            "nochiefdepartment",
            chiefId,
            locationsId: locationId);

        await using (var connection = new NpgsqlConnection(Fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "DELETE FROM department_chiefpositions WHERE department_id = @departmentId",
                connection);
            command.Parameters.AddWithValue("departmentId", departmentId);
            await command.ExecuteNonQueryAsync();
        }

        HttpResponseMessage response = await Client.GetAsync($"/departments/{departmentId}");
        ApiEnvelope<GetDepartmentResponse> envelope =
            await ReadEnvelopeAsync<GetDepartmentResponse>(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(envelope.Result);
        Assert.Equal(departmentId, envelope.Result.Id);
        Assert.Null(envelope.Result.ChiefPositionId);
    }

    [Fact]
    public async Task CreateReadFilterAndDeleteDepartment_Works()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid locationId = await CreateLocationAsync("Head Office", "Head street 1");
        Guid departmentId = await CreateDepartmentAsync(
            "Dept Alpha",
            "deptalpha",
            chiefId,
            locationsId: locationId);

        await CreateDepartmentAsync(
            "Dept Beta",
            "deptbeta",
            chiefId,
            locationsId: locationId);

        HttpResponseMessage getByIdResponse = await Client.GetAsync($"/departments/{departmentId}");
        Assert.Equal(HttpStatusCode.OK, getByIdResponse.StatusCode);

        ApiEnvelope<GetDepartmentResponse> departmentEnvelope =
            await ReadEnvelopeAsync<GetDepartmentResponse>(getByIdResponse);

        Assert.False(departmentEnvelope.IsError);
        Assert.NotNull(departmentEnvelope.Result);
        Assert.Equal(departmentId, departmentEnvelope.Result.Id);
        Assert.Equal("Dept Alpha", departmentEnvelope.Result.Name);
        Assert.Contains(locationId, departmentEnvelope.Result.LocationsIds ?? []);

        HttpResponseMessage listResponse = await Client.GetAsync("/departments?search=dept%20alpha");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        ApiEnvelope<GetDepartmentsResponse> listEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(listResponse);

        Assert.False(listEnvelope.IsError);
        Assert.NotNull(listEnvelope.Result);
        Assert.Equal(1L, listEnvelope.Result.TotalCount);
        Assert.Single(listEnvelope.Result.Items);

        HttpResponseMessage commonSearchResponse = await Client.GetAsync("/departments?search=dept");
        ApiEnvelope<GetDepartmentsResponse> commonSearchEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(commonSearchResponse);

        Assert.Equal(HttpStatusCode.OK, commonSearchResponse.StatusCode);
        Assert.NotNull(commonSearchEnvelope.Result);
        Assert.Equal(2L, commonSearchEnvelope.Result.TotalCount);
        Assert.Equal(2, commonSearchEnvelope.Result.Items.Count);

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/departments/{departmentId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        ApiEnvelope<bool?> deleteEnvelope = await ReadEnvelopeAsync<bool?>(deleteResponse);
        Assert.False(deleteEnvelope.IsError);
        Assert.True(deleteEnvelope.Result == true);

        Assert.Equal(1, await CountRowsAsync("departments", "id", departmentId));
        Assert.True(await IsSoftDeletedAsync("departments", "id", departmentId));
        Assert.Equal(0, await CountRowsAsync("department_locations", "department_id", departmentId));
        Assert.Equal(0, await CountRowsAsync("department_chiefpositions", "department_id", departmentId));

        HttpResponseMessage listAfterDeleteResponse =
            await Client.GetAsync("/departments?search=dept%20alpha");
        ApiEnvelope<GetDepartmentsResponse> listAfterDeleteEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(listAfterDeleteResponse);

        Assert.Equal(HttpStatusCode.OK, listAfterDeleteResponse.StatusCode);
        Assert.NotNull(listAfterDeleteEnvelope.Result);
        Assert.Equal(0L, listAfterDeleteEnvelope.Result.TotalCount);

        HttpResponseMessage getDeletedResponse = await Client.GetAsync($"/departments/{departmentId}");
        ApiEnvelope<GetDepartmentResponse> getDeletedEnvelope =
            await ReadEnvelopeAsync<GetDepartmentResponse>(getDeletedResponse);

        Assert.Equal(HttpStatusCode.OK, getDeletedResponse.StatusCode);
        Assert.NotNull(getDeletedEnvelope.Result);
        Assert.NotNull(getDeletedEnvelope.Result.DeletedAt);
        Assert.Null(getDeletedEnvelope.Result.ChiefPositionId);
    }

    [Fact]
    public async Task RestoreDepartment_ClearsDeletedAt()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid departmentId = await CreateDepartmentAsync(
            "Restore Department",
            "restoredepartment",
            chiefId);

        HttpResponseMessage deleteResponse =
            await Client.DeleteAsync($"/departments/{departmentId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        HttpResponseMessage restoreResponse =
            await Client.PostAsync($"/departments/{departmentId}/restore", content: null);
        ApiEnvelope<bool?> restoreEnvelope =
            await ReadEnvelopeAsync<bool?>(restoreResponse);

        Assert.Equal(HttpStatusCode.OK, restoreResponse.StatusCode);
        Assert.False(restoreEnvelope.IsError);
        Assert.True(restoreEnvelope.Result == true);
        Assert.False(await IsSoftDeletedAsync("departments", "id", departmentId));

        HttpResponseMessage getResponse =
            await Client.GetAsync($"/departments/{departmentId}");
        ApiEnvelope<GetDepartmentResponse> getEnvelope =
            await ReadEnvelopeAsync<GetDepartmentResponse>(getResponse);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.NotNull(getEnvelope.Result);
        Assert.Null(getEnvelope.Result.DeletedAt);
    }

    [Fact]
    public async Task FilterDepartments_ByFullPath_ReturnsSubtree()
    {
        Guid rootPositionId = await CreatePositionAsync("Director", "director");
        Guid childPositionId = await CreatePositionAsync("Manager", "manager", rootPositionId);
        Guid locationId = await CreateLocationAsync("Path Office", "Path street 1");

        Guid parentDepartmentId = await CreateDepartmentAsync(
            "Path Parent",
            "pathparent",
            rootPositionId,
            locationsId: locationId);
        Guid childDepartmentId = await CreateDepartmentAsync(
            "Path Child",
            "pathchild",
            childPositionId,
            parentDepartmentId,
            locationId);

        HttpResponseMessage parentResponse = await Client.GetAsync("/departments?search=pathparent");
        ApiEnvelope<GetDepartmentsResponse> parentEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(parentResponse);

        Assert.Equal(HttpStatusCode.OK, parentResponse.StatusCode);
        Assert.NotNull(parentEnvelope.Result);
        Assert.Equal(2L, parentEnvelope.Result.TotalCount);
        Assert.Contains(parentEnvelope.Result.Items, item => item.Id == parentDepartmentId);
        Assert.Contains(parentEnvelope.Result.Items, item => item.Id == childDepartmentId);

        HttpResponseMessage childResponse =
            await Client.GetAsync("/departments?search=pathparent.pathchild");
        ApiEnvelope<GetDepartmentsResponse> childEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(childResponse);

        Assert.Equal(HttpStatusCode.OK, childResponse.StatusCode);
        Assert.NotNull(childEnvelope.Result);
        Assert.Equal(1L, childEnvelope.Result.TotalCount);
        Assert.Single(childEnvelope.Result.Items);
        Assert.Equal(childDepartmentId, childEnvelope.Result.Items[0].Id);
    }

    [Fact]
    public async Task FilterDepartments_DapperByFullPath_ReturnsSubtree()
    {
        Guid rootPositionId = await CreatePositionAsync("Director", "director");
        Guid childPositionId = await CreatePositionAsync("Manager", "manager", rootPositionId);
        Guid locationId = await CreateLocationAsync("Dapper Office", "Dapper street 1");

        Guid parentDepartmentId = await CreateDepartmentAsync(
            "Dapper Parent",
            "dapperparent",
            rootPositionId,
            locationsId: locationId);
        Guid childDepartmentId = await CreateDepartmentAsync(
            "Dapper Child",
            "dapperchild",
            childPositionId,
            parentDepartmentId,
            locationId);

        HttpResponseMessage parentResponse =
            await Client.GetAsync("/departments/dapper?search=path%3Ddapperparent");
        ApiEnvelope<GetDepartmentsResponse> parentEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(parentResponse);

        Assert.Equal(HttpStatusCode.OK, parentResponse.StatusCode);
        Assert.NotNull(parentEnvelope.Result);
        Assert.Equal(2L, parentEnvelope.Result.TotalCount);
        Assert.Contains(parentEnvelope.Result.Items, item => item.Id == parentDepartmentId);
        Assert.Contains(parentEnvelope.Result.Items, item => item.Id == childDepartmentId);

        HttpResponseMessage childResponse =
            await Client.GetAsync("/departments/dapper?search=path%3Ddapperparent.dapperchild");
        ApiEnvelope<GetDepartmentsResponse> childEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(childResponse);

        Assert.Equal(HttpStatusCode.OK, childResponse.StatusCode);
        Assert.NotNull(childEnvelope.Result);
        Assert.Equal(1L, childEnvelope.Result.TotalCount);
        Assert.Single(childEnvelope.Result.Items);
        Assert.Equal(childDepartmentId, childEnvelope.Result.Items[0].Id);
    }

    [Fact]
    public async Task CreateDepartment_WithDigitSlug_AllowsPathSearch()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid locationId = await CreateLocationAsync("Digit Office", "Digit street 2");

        Guid departmentId = await CreateDepartmentAsync(
            "Digit Department",
            "digitdept2",
            chiefId,
            locationsId: locationId);

        HttpResponseMessage getResponse = await Client.GetAsync($"/departments/{departmentId}");
        ApiEnvelope<GetDepartmentResponse> getEnvelope =
            await ReadEnvelopeAsync<GetDepartmentResponse>(getResponse);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.NotNull(getEnvelope.Result);
        Assert.Equal("digitdept2", getEnvelope.Result.Path);

        HttpResponseMessage listResponse =
            await Client.GetAsync("/departments?search=digitdept2");
        ApiEnvelope<GetDepartmentsResponse> listEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(listResponse);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.NotNull(listEnvelope.Result);
        Assert.Equal(1L, listEnvelope.Result.TotalCount);
        Assert.Equal(departmentId, listEnvelope.Result.Items[0].Id);
    }

    [Fact]
    public async Task DeleteDepartment_MissingId_ReturnsNotFound()
    {
        HttpResponseMessage response = await Client.DeleteAsync($"/departments/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        ApiEnvelope<bool?> envelope = await ReadEnvelopeAsync<bool?>(response);
        Assert.True(envelope.IsError);
        Assert.NotNull(envelope.Errors);
        Assert.Contains(envelope.Errors, error => error.Code == "record.not.found");
    }

    [Fact]
    public async Task CreateDepartment_DuplicateName_ReturnsConflict()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid locationId = await CreateLocationAsync("Conflict Office", "Conflict street 1");

        await CreateDepartmentAsync("Dept Conflict", "deptconflict", chiefId, locationsId: locationId);

        HttpResponseMessage response = await Client.PostAsJsonAsync("/departments", new
        {
            name = "Dept Conflict",
            slug = "deptconflict",
            parentDepartmentId = (Guid?)null,
            chiefPositionMatrixId = chiefId,
            locationsId = new[] { locationId },
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        ApiEnvelope<Guid?> envelope = await ReadEnvelopeAsync<Guid?>(response);
        Assert.True(envelope.IsError);
        Assert.NotNull(envelope.Errors);
        Assert.Contains(envelope.Errors, error => error.Code == "record.already.exist");
    }

    [Fact]
    public async Task ListDepartments_FiltersSortsPaginatesAndIncludesDeleted()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid locationId = await CreateLocationAsync("List Office", "List street 1");

        Guid alphaId = await CreateDepartmentAsync(
            "Alpha Dept",
            "alphadept",
            chiefId,
            locationsId: locationId);
        Guid betaId = await CreateDepartmentAsync(
            "Beta Dept",
            "betadept",
            chiefId,
            locationsId: locationId);
        Guid gammaId = await CreateDepartmentAsync(
            "Gamma Dept",
            "gammadept",
            chiefId,
            locationsId: locationId);

        HttpResponseMessage deleteResponse = await Client.DeleteAsync($"/departments/{betaId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        HttpResponseMessage activeResponse = await Client.GetAsync(
            "/departments?sortBy=name&sortDir=desc&pageSize=1");
        ApiEnvelope<GetDepartmentsResponse> activeEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(activeResponse);

        Assert.Equal(HttpStatusCode.OK, activeResponse.StatusCode);
        Assert.NotNull(activeEnvelope.Result);
        Assert.Equal(2L, activeEnvelope.Result.TotalCount);
        Assert.Single(activeEnvelope.Result.Items);
        Assert.Equal(gammaId, activeEnvelope.Result.Items[0].Id);

        HttpResponseMessage secondPageResponse = await Client.GetAsync(
            "/departments?sortBy=name&sortDir=asc&page=2&pageSize=1");
        ApiEnvelope<GetDepartmentsResponse> secondPageEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(secondPageResponse);

        Assert.Equal(HttpStatusCode.OK, secondPageResponse.StatusCode);
        Assert.NotNull(secondPageEnvelope.Result);
        Assert.Equal(2L, secondPageEnvelope.Result.TotalCount);
        Assert.Single(secondPageEnvelope.Result.Items);
        Assert.Equal(gammaId, secondPageEnvelope.Result.Items[0].Id);

        HttpResponseMessage deletedResponse =
            await Client.GetAsync("/departments?isDeleted=true&search=beta");
        ApiEnvelope<GetDepartmentsResponse> deletedEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(deletedResponse);

        Assert.Equal(HttpStatusCode.OK, deletedResponse.StatusCode);
        Assert.NotNull(deletedEnvelope.Result);
        Assert.Equal(1L, deletedEnvelope.Result.TotalCount);
        Assert.Single(deletedEnvelope.Result.Items);
        Assert.Equal(betaId, deletedEnvelope.Result.Items[0].Id);

        HttpResponseMessage searchResponse = await Client.GetAsync("/departments?search=alpha");
        ApiEnvelope<GetDepartmentsResponse> searchEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(searchResponse);

        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        Assert.NotNull(searchEnvelope.Result);
        Assert.Equal(1L, searchEnvelope.Result.TotalCount);
        Assert.Equal(alphaId, searchEnvelope.Result.Items[0].Id);
    }

    [Fact]
    public async Task ListDepartments_ExcludesRequestedIds()
    {
        Guid chiefId = await CreatePositionAsync("Director", "director");
        Guid childChiefId = await CreatePositionAsync("Manager", "manager", chiefId);
        Guid locationId = await CreateLocationAsync("Exclude Office", "Exclude street 1");

        Guid excludedId = await CreateDepartmentAsync(
            "Excluded Dept",
            "excludeddept",
            chiefId,
            locationsId: locationId);
        Guid excludedChildId = await CreateDepartmentAsync(
            "Excluded Child Dept",
            "excludedchilddept",
            childChiefId,
            excludedId,
            locationId);
        Guid keptId = await CreateDepartmentAsync(
            "Kept Dept",
            "keptdept",
            chiefId,
            locationsId: locationId);

        HttpResponseMessage oneExcludedResponse = await Client.GetAsync(
            $"/departments?excludedIds={excludedId}&pageSize=100");
        ApiEnvelope<GetDepartmentsResponse> oneExcludedEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(oneExcludedResponse);

        Assert.Equal(HttpStatusCode.OK, oneExcludedResponse.StatusCode);
        Assert.NotNull(oneExcludedEnvelope.Result);
        Assert.Equal(1L, oneExcludedEnvelope.Result.TotalCount);
        Assert.Single(oneExcludedEnvelope.Result.Items);
        Assert.Equal(keptId, oneExcludedEnvelope.Result.Items[0].Id);
        Assert.DoesNotContain(
            oneExcludedEnvelope.Result.Items,
            item => item.Id == excludedChildId);

        HttpResponseMessage bothExcludedResponse = await Client.GetAsync(
            $"/departments?excludedIds={excludedId}&excludedIds={keptId}");
        ApiEnvelope<GetDepartmentsResponse> bothExcludedEnvelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(bothExcludedResponse);

        Assert.Equal(HttpStatusCode.OK, bothExcludedResponse.StatusCode);
        Assert.NotNull(bothExcludedEnvelope.Result);
        Assert.Equal(0L, bothExcludedEnvelope.Result.TotalCount);
        Assert.Empty(bothExcludedEnvelope.Result.Items);
    }

    [Theory]
    [InlineData("/departments?page=0")]
    [InlineData("/departments?sortBy=rawSql")]
    [InlineData("/departments?sortDir=sideways")]
    public async Task ListDepartments_InvalidParameters_ReturnBadRequest(string url)
    {
        HttpResponseMessage response = await Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        ApiEnvelope<GetDepartmentsResponse> envelope =
            await ReadEnvelopeAsync<GetDepartmentsResponse>(response);

        Assert.True(envelope.IsError);
        Assert.NotNull(envelope.Errors);
        Assert.Contains(envelope.Errors, error => error.Code == "value.is.invalid");
    }
}



