using FillmichAPI.Data;
using FillmichAPI.Contracts;
using FillmichAPI.Auth.Contracts;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;

namespace FillmichAPI.Tests;

[TestClass]
public class UnitOfMeasureTest
{
     private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private string? _tempDirectory;

    // Token wchich can be used to authenticate requests to the API during tests
    private string? _userAccessToken;

    [TestInitialize]
    public async Task TestInitialize()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "FillmichAPI.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);

        var sqlitePath = Path.Combine(_tempDirectory, "test.sqlite");

        // Initialize the WebApplicationFactory with a custom configuration for testing
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Database:Provider"] = "Sqlite",
                        ["Jwt:Key"] = "0123456789abcdef0123456789abcdef"
                    }));
                builder.ConfigureServices(services =>
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseSqlite($"Data Source={sqlitePath}")));
            });
        _factory = factory;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Create the database schema if it doesn't exist
        await db.Database.EnsureCreatedAsync();

        _client = factory.CreateClient();

        // Create a test user and obtain an access token for authenticated requests
        RegisterRequest registrationRequest = new RegisterRequest(
            Email: $"testuser-{Guid.NewGuid():N}@example.com",
            Password: "Password123!",
            FirstName: "Test",
            LastName: "User"
        );

        var response = await _client.PostAsJsonAsync("/auth/register", registrationRequest);
        response.EnsureSuccessStatusCode();

        var loginRequest = new LoginRequest(
            Email: registrationRequest.Email,
            Password: registrationRequest.Password
        );

        var loginResponse = await _client.PostAsJsonAsync("/auth/login", loginRequest);
        loginResponse.EnsureSuccessStatusCode();

        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        _userAccessToken = loginResult?.AccessToken;

        Assert.IsFalse(string.IsNullOrWhiteSpace(_userAccessToken), "Failed to obtain access token for test user.");
    }


    [TestCleanup]
    public async Task TestCleanup()
    {
        _client?.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_tempDirectory is not null && Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    [TestMethod]
    public async Task BuiltInUnitsAreSeededAndEnsureCreatedIsIdempotent()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // First, EnsureCreatedAsync is called to create the database and seed the built-in units
        await db.Database.EnsureCreatedAsync();
        // Then, EnsureCreated (synchronous version of the same operation) is called again
        // to verify that it does not throw an exception and does not duplicate the built-in units
        db.Database.EnsureCreated();
        var units = await db.UnitsOfMeasure.ToListAsync();

        Assert.HasCount(7, units);
        CollectionAssert.AreEquivalent(
            new[]
            {
                "tabletka|tab|True",
                "kapsułka|cap|True",
                "mililitr|ml|True",
                "gram|g|True",
                "miligram|mg|True",
                "mikrogram|mcg|True",
                "jednostka międzynarodowa|IU|True"
            },
            units.Select(unit => $"{unit.Name}|{unit.Abbreviation}|{unit.BuiltIn}").ToArray());
    }

    [TestMethod]
    public async Task GettingSingleBuiltInUomTest()
    {
        int uomIdToGet = 1;
        using HttpRequestMessage request = new(HttpMethod.Get, $"/unit-of-measure/{uomIdToGet}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage response = await _client!.SendAsync(request);


        Assert.IsTrue(response.IsSuccessStatusCode, "Expected successful response when getting a built-in unit of measure.");
        UnitOfMeasureResponse receivedUom = await response.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(receivedUom, "Expected to get a valid UnitOfMeasureResponse.");
        Assert.AreEqual(uomIdToGet, receivedUom.Id, "The ID of the received unit of measure does not match the requested ID.");
        Assert.IsTrue(receivedUom.BuiltIn, "The received unit of measure should be marked as built-in.");
    }

    [TestMethod]
    public async Task CreateValidUomTest()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        UnitOfMeasureRequest newUom = new(
            Name: $"Test UOM {Guid.NewGuid():N}",
            Abbreviation: "TUOM"
        );

        using HttpRequestMessage request = new(HttpMethod.Post, "/unit-of-measure");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        request.Content = JsonContent.Create(newUom);

        HttpResponseMessage response = await _client.SendAsync(request);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, "Expected OK response for creating a new unit of measure.");

        UnitOfMeasureResponse responseUom = await response.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(responseUom, "Expected a valid UnitOfMeasureResponse after creating a new unit of measure.");
        Assert.AreEqual(newUom.Name, responseUom.Name);
        Assert.AreEqual(newUom.Abbreviation, responseUom.Abbreviation);
        Assert.IsFalse(responseUom.BuiltIn, "Expected a non-built-in unit of measure.");
        
        // Getting created UoM by ID
        using HttpRequestMessage getRequest = new(HttpMethod.Get, $"/unit-of-measure/{responseUom.Id}");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        HttpResponseMessage getResponse = await _client.SendAsync(getRequest);
        Assert.AreEqual(System.Net.HttpStatusCode.OK, getResponse.StatusCode, "Expected OK response for getting the created unit of measure.");
        UnitOfMeasureResponse getResponseUom = await getResponse.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();
        Assert.IsNotNull(getResponseUom, "Expected a valid UnitOfMeasureResponse after getting the created unit of measure.");
        Assert.AreEqual(responseUom.Name, getResponseUom.Name);
        Assert.AreEqual(responseUom.Abbreviation, getResponseUom.Abbreviation);
        Assert.AreEqual(responseUom.BuiltIn, getResponseUom.BuiltIn);
    }

    [TestMethod]
    public async Task CreateInvalidUomTest()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        UnitOfMeasureRequest newUomWithoutName = new(
            Name: "",
            Abbreviation: "TUOM"
        );

        UnitOfMeasureRequest newUomWithoutAbbreviation = new(
            Name: $"Test UOM {Guid.NewGuid():N}",
            Abbreviation: ""
        );

        using HttpRequestMessage requestNoName = new(HttpMethod.Post, "/unit-of-measure");
        requestNoName.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestNoName.Content = JsonContent.Create(newUomWithoutName);

        HttpResponseMessage responseNoName = await _client.SendAsync(requestNoName);

        using HttpRequestMessage requestNoAbbreviation = new(HttpMethod.Post, "/unit-of-measure");
        requestNoAbbreviation.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestNoAbbreviation.Content = JsonContent.Create(newUomWithoutAbbreviation);

        HttpResponseMessage responseNoAbbreviation = await _client.SendAsync(requestNoAbbreviation);

        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, responseNoName.StatusCode, "Expected BadRequest response for creating a new unit of measure without a name.");

        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, responseNoAbbreviation.StatusCode, "Expected BadRequest response for creating a new unit of measure without an abbreviation.");
    }

    [TestMethod]
    public async Task CreateDuplicateUomTest()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        UnitOfMeasureRequest newUom = new(
            Name: $"Test UOM {Guid.NewGuid():N}",
            Abbreviation: "TUOM"
        );

        using HttpRequestMessage request = new(HttpMethod.Post, "/unit-of-measure");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        request.Content = JsonContent.Create(newUom);

        HttpResponseMessage response = await _client.SendAsync(request);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, "Expected OK response for creating a new unit of measure.");

        UnitOfMeasureResponse responseUom = await response.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(responseUom, "Expected a valid UnitOfMeasureResponse after creating a new unit of measure.");
        Assert.AreEqual(newUom.Name, responseUom.Name);
        Assert.AreEqual(newUom.Abbreviation, responseUom.Abbreviation);
        Assert.IsFalse(responseUom.BuiltIn, "Expected a non-built-in unit of measure.");

        // Try to create the same unit of measure again
        using HttpRequestMessage requestDuplicate = new(HttpMethod.Post, "/unit-of-measure");
        requestDuplicate.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestDuplicate.Content = JsonContent.Create(newUom);

        HttpResponseMessage responseDuplicate = await _client.SendAsync(requestDuplicate);

        Assert.AreEqual(System.Net.HttpStatusCode.Conflict, responseDuplicate.StatusCode, "Expected Conflict response for creating a duplicate unit of measure.");
    }


    [TestMethod]
    public async Task UpdatingUomValidTest()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        UnitOfMeasureRequest newUom = new(
            Name: $"Test UOM {Guid.NewGuid():N}",
            Abbreviation: "TUOM"
        );

        using HttpRequestMessage request = new(HttpMethod.Post, "/unit-of-measure");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        request.Content = JsonContent.Create(newUom);

        HttpResponseMessage response = await _client.SendAsync(request);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, "Expected OK response for creating a new unit of measure.");

        UnitOfMeasureResponse responseUom = await response.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(responseUom, "Expected a valid UnitOfMeasureResponse after creating a new unit of measure.");
        Assert.AreEqual(newUom.Name, responseUom.Name);
        Assert.AreEqual(newUom.Abbreviation, responseUom.Abbreviation);
        Assert.IsFalse(responseUom.BuiltIn, "Expected a non-built-in unit of measure.");

        // Update the unit of measure
        UnitOfMeasureRequest updatedUom = new(
            Name: $"Updated Test UOM {Guid.NewGuid():N}",
            Abbreviation: "UTUOM"
        );

        using HttpRequestMessage updateRequest = new(HttpMethod.Patch, $"/unit-of-measure/{responseUom.Id}");
        updateRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        updateRequest.Content = JsonContent.Create(updatedUom);

        HttpResponseMessage updateResponse = await _client.SendAsync(updateRequest);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, updateResponse.StatusCode, "Expected OK response for updating the unit of measure.");

        UnitOfMeasureResponse updatedResponseUom = await updateResponse.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(updatedResponseUom, "Expected a valid UnitOfMeasureResponse after updating the unit of measure.");
        Assert.AreEqual(updatedUom.Name, updatedResponseUom.Name);
        Assert.AreEqual(updatedUom.Abbreviation, updatedResponseUom.Abbreviation);
    }

        [TestMethod]
    public async Task UpdatingUomInvalidTest()
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        UnitOfMeasureRequest newUom = new(
            Name: $"Test UOM {Guid.NewGuid():N}",
            Abbreviation: "TUOM"
        );

        using HttpRequestMessage request = new(HttpMethod.Post, "/unit-of-measure");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        request.Content = JsonContent.Create(newUom);

        HttpResponseMessage response = await _client.SendAsync(request);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, "Expected OK response for creating a new unit of measure.");

        UnitOfMeasureResponse firstResponseUom = await response.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(firstResponseUom, "Expected a valid UnitOfMeasureResponse after creating a new unit of measure.");
        Assert.AreEqual(newUom.Name, firstResponseUom.Name);
        Assert.AreEqual(newUom.Abbreviation, firstResponseUom.Abbreviation);
        Assert.IsFalse(firstResponseUom.BuiltIn, "Expected a non-built-in unit of measure.");

        // Update the unit of measure - no name provided
        UnitOfMeasureRequest updatedNoNameUom = new(
            Name: "",
            Abbreviation: "UTUOM"
        );

        using HttpRequestMessage updateRequestNoName = new(HttpMethod.Patch, $"/unit-of-measure/{firstResponseUom.Id}");
        updateRequestNoName.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        updateRequestNoName.Content = JsonContent.Create(updatedNoNameUom);

        HttpResponseMessage updateResponse = await _client.SendAsync(updateRequestNoName);

        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, updateResponse.StatusCode, "Expected BadRequest response for updating the unit of measure with an empty name.");

        // Update the unit of measure - no abbreviation provided
        UnitOfMeasureRequest updatedNoAbbrUom = new(
            Name: newUom.Name,
            Abbreviation: ""
        );

        using HttpRequestMessage updateRequestNoAbbr = new(HttpMethod.Patch, $"/unit-of-measure/{firstResponseUom.Id}");
        updateRequestNoAbbr.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        updateRequestNoAbbr.Content = JsonContent.Create(updatedNoAbbrUom);

        updateResponse = await _client.SendAsync(updateRequestNoAbbr);

        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, updateResponse.StatusCode, "Expected BadRequest response for updating the unit of measure with an empty abbreviation.");

        using HttpRequestMessage getRequest = new(HttpMethod.Get, $"/unit-of-measure/{firstResponseUom.Id}");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage getResponse = await _client.SendAsync(getRequest);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, getResponse.StatusCode, "Expected OK response for getting created unit of measure.");

        UnitOfMeasureResponse getResponseUom = await getResponse.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();
        Assert.IsNotNull(getResponseUom, "Expected a valid UnitOfMeasureResponse after getting the created unit of measure.");
        Assert.AreEqual(firstResponseUom.Name, getResponseUom.Name, "Name should not have changed after failed update attempts.");
        Assert.AreEqual(firstResponseUom.Abbreviation, getResponseUom.Abbreviation, "Abbreviation should not have changed after failed update attempts.");
    }


    [TestMethod]
    public async Task DeleteBuiltInUomIsNotPossible()
    {
        HttpRequestMessage requestGetAll = new(HttpMethod.Get, "/unit-of-measure");
        requestGetAll.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage responseGetAll = await _client.SendAsync(requestGetAll);
        responseGetAll.EnsureSuccessStatusCode();

        List<UnitOfMeasureResponse> availableUoms = await responseGetAll.Content.ReadFromJsonAsync<List<UnitOfMeasureResponse>>();

        var query = from uom in availableUoms
                        where uom.BuiltIn select uom;

        UnitOfMeasureResponse builtInUom = query.First();

        HttpRequestMessage deletionRequest = new(HttpMethod.Delete, $"/unit-of-measure/{builtInUom.Id}");
        deletionRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage deletionResponse = await _client.SendAsync(deletionRequest);

        Assert.IsFalse(deletionResponse.IsSuccessStatusCode);
    }

    [TestMethod]
    public async Task DeleteOwnedUomIsPossible()
    {
        // Create valid UoM
        await using var scope = _factory.Services.CreateAsyncScope();

        UnitOfMeasureRequest newUom = new(
            Name: $"Test UOM {Guid.NewGuid():N}",
            Abbreviation: "TUOM"
        );

        using HttpRequestMessage creationRequest = new(HttpMethod.Post, "/unit-of-measure");
        creationRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        creationRequest.Content = JsonContent.Create(newUom);

        HttpResponseMessage response = await _client.SendAsync(creationRequest);

        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode, "Expected OK response for creating a new unit of measure.");

        UnitOfMeasureResponse responseUom = await response.Content.ReadFromJsonAsync<UnitOfMeasureResponse>();

        Assert.IsNotNull(responseUom, "Expected a valid UnitOfMeasureResponse after creating a new unit of measure.");

        // Try to delete it

        using HttpRequestMessage deletionRequest = new(HttpMethod.Delete, $"/unit-of-measure/{responseUom.Id}");
        deletionRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage deletionResponse = await _client.SendAsync(deletionRequest);

        Assert.IsTrue(deletionResponse.IsSuccessStatusCode, "Failed to delete owned unit of measure.");

        // Check if it's not there anymore
        using HttpRequestMessage getDeletedRequest = new(HttpMethod.Get, $"/unit-of-measure/{responseUom.Id}");
        getDeletedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage getDeletedResponse = await _client.SendAsync(getDeletedRequest);

        Assert.IsFalse(getDeletedResponse.IsSuccessStatusCode, "Getting deleted UoM should be impossible.");
    }
}
