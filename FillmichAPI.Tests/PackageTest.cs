using FillmichAPI.Data;
using FillmichAPI.Contracts;
using FillmichAPI.Auth.Contracts;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


namespace FillmichAPI.Tests;

[TestClass]
public sealed class PackageEndpointsTest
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

    public async Task<int> CreateExampleProductAsync()
    {
        var newProduct = new ProductRequest(
            RetailName: "Test Product",
            ActiveIngredient: "Test Ingredient",
            EAN: "1234567890123"
        );

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/product");
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestMessage.Content = JsonContent.Create(newProduct);

        var response = await _client!.SendAsync(requestMessage);
        response.EnsureSuccessStatusCode();

        var productResponse = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.IsNotNull(productResponse, "Expected a valid ProductResponse after creating a new product.");

        return productResponse.Id;
    }


    [TestMethod]
    public async Task NewPackagePostReturnNewPackage()
    {
        int productId = await CreateExampleProductAsync();

        PackageRequest newPackage = new(
            ProductId: productId,
            UnitOfMeasureId: 1, // Assuming 1 is a valid UnitOfMeasureId in the seeded data
            FullCount: 100,
            CountLeft: 100,
            ExpirationDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            SerialNumber: "SN123456",
            LotNumber: "LOT123456"
        );


        using var unauthenticatedRequest = new HttpRequestMessage(HttpMethod.Post, "/package");
        unauthenticatedRequest.Content = JsonContent.Create(newPackage);

        var unauthenticatedResponse = await _client!.SendAsync(unauthenticatedRequest);
        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, unauthenticatedResponse.StatusCode,
            "Expected unauthorized response for unauthenticated request.");

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/package");
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestMessage.Content = JsonContent.Create(newPackage);

        var response = await _client!.SendAsync(requestMessage);
        response.EnsureSuccessStatusCode();

        var packageResponse = await response.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(packageResponse, "Expected a valid PackageResponse after creating a new package.");
        Assert.AreEqual(newPackage.ProductId, packageResponse.ProductId);
        Assert.AreEqual(newPackage.UnitOfMeasureId, packageResponse.UnitOfMeasureId);
        Assert.AreEqual(newPackage.FullCount, packageResponse.FullCount);
        Assert.AreEqual(newPackage.CountLeft, packageResponse.CountLeft);
        Assert.AreEqual(newPackage.ExpirationDate, packageResponse.ExpirationDate);
        Assert.AreEqual(newPackage.SerialNumber, packageResponse.SerialNumber);
        Assert.AreEqual(newPackage.LotNumber, packageResponse.LotNumber);
    }


    [TestMethod]
    public async Task DuplicatePackagePostReturnsBadRequest()
    {
        int productId = await CreateExampleProductAsync();

        PackageRequest newPackage = new(
            ProductId: productId,
            UnitOfMeasureId: 1, // Assuming 1 is a valid UnitOfMeasureId in the seeded data
            FullCount: 100,
            CountLeft: 100,
            ExpirationDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            SerialNumber: "SN123456",
            LotNumber: "LOT123456"
        );

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/package");
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestMessage.Content = JsonContent.Create(newPackage);

        var response = await _client!.SendAsync(requestMessage);
        response.EnsureSuccessStatusCode();

        // Attempt to create a duplicate package with the same attributes
        using var requestMessage2 = new HttpRequestMessage(HttpMethod.Post, "/package");
        requestMessage2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestMessage2.Content = JsonContent.Create(newPackage);
        var duplicateResponse = await _client.SendAsync(requestMessage2);
        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, duplicateResponse.StatusCode,
            "Expected bad request response for duplicate package creation.");
    }

    [TestMethod]
    [DataRow(0, null)]
    [DataRow(-1, null)]
    [DataRow(100, -1)]
    [DataRow(100, 101)]
    public async Task CreatingPackageWithInvalidCountsReturnsBadRequest(int fullCount, int? countLeft)
    {
        int productId = await CreateExampleProductAsync();

        // Test with FullCount <= 0
        PackageRequest invalidFullCountPackage = new(
            ProductId: productId,
            UnitOfMeasureId: 1,
            FullCount: fullCount,
            CountLeft: countLeft,
            ExpirationDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            SerialNumber: "SN000001",
            LotNumber: "LOT000001"
        );

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/package");
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestMessage.Content = JsonContent.Create(invalidFullCountPackage);

        var response = await _client!.SendAsync(requestMessage);
        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, response.StatusCode,
            "Expected bad request response for package creation with invalid FullCount.");
    }



    [TestMethod]
    public async Task CreateAndRetrieveNewPackageTest()
    {
        int productId = await CreateExampleProductAsync();
        
        PackageRequest newPackageRequest = new(
            ProductId: productId,
            UnitOfMeasureId: 1,
            FullCount: 100,
            CountLeft: 100,
            ExpirationDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            SerialNumber: "SN987654",
            LotNumber: "LOT987654"
        );

        using var createRequestMessage = new HttpRequestMessage(HttpMethod.Post, "/package");
        createRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        createRequestMessage.Content = JsonContent.Create(newPackageRequest);

        var createResponse = await _client!.SendAsync(createRequestMessage);
        createResponse.EnsureSuccessStatusCode();

        var createdPackage = await createResponse.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(createdPackage, "Expected a valid PackageResponse after creating a new package.");

        using var getRequestMessage = new HttpRequestMessage(HttpMethod.Get, $"/package/{createdPackage!.Id}");
        getRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        var getResponse = await _client!.SendAsync(getRequestMessage);
        getResponse.EnsureSuccessStatusCode();

        var retrievedPackage = await getResponse.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(retrievedPackage, "Expected a valid PackageResponse when retrieving the created package.");
        Assert.AreEqual(createdPackage.Id, retrievedPackage!.Id, "The retrieved package ID should match the created package ID.");
        Assert.AreEqual(createdPackage.ProductId, retrievedPackage.ProductId, "The retrieved package ProductId should match the created package ProductId.");
        Assert.AreEqual(createdPackage.UnitOfMeasureId, retrievedPackage.UnitOfMeasureId, "The retrieved package UnitOfMeasureId should match the created package UnitOfMeasureId.");
        Assert.AreEqual(createdPackage.FullCount, retrievedPackage.FullCount, "The retrieved package FullCount should match the created package FullCount.");
        Assert.AreEqual(createdPackage.CountLeft, retrievedPackage.CountLeft, "The retrieved package CountLeft should match the created package CountLeft.");
        Assert.AreEqual(createdPackage.ExpirationDate, retrievedPackage.ExpirationDate, "The retrieved package ExpirationDate should match the created package ExpirationDate.");
        Assert.AreEqual(createdPackage.SerialNumber, retrievedPackage.SerialNumber, "The retrieved package SerialNumber should match the created package SerialNumber.");
        Assert.AreEqual(createdPackage.LotNumber, retrievedPackage.LotNumber, "The retrieved package LotNumber should match the created package LotNumber.");
    }

}