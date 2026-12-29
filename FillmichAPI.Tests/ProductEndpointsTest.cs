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
public sealed class ProductEndpointsTest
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
    public async Task NewProductPostReturnNewProduct()
    {
        ProductRequest newProduct = new(
            RetailName: $"Test Product {Guid.NewGuid():N}",
            ActiveIngredient: "Test Ingredient",
            EAN: "1234567890123"
        );

        using var unauthenticatedRequest = new HttpRequestMessage(HttpMethod.Post, "/product");
        unauthenticatedRequest.Content = JsonContent.Create(newProduct);

        var unauthenticatedResponse = await _client!.SendAsync(unauthenticatedRequest);
        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, unauthenticatedResponse.StatusCode,
            "Expected unauthorized response for unauthenticated request.");

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/product");
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        requestMessage.Content = JsonContent.Create(newProduct);

        var response = await _client!.SendAsync(requestMessage);
        response.EnsureSuccessStatusCode();

        var productResponse = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.IsNotNull(productResponse, "Expected a valid ProductResponse after creating a new product.");
        Assert.AreEqual(newProduct.RetailName, productResponse.RetailName);
        Assert.AreEqual(newProduct.ActiveIngredient, productResponse.ActiveIngredient);
        Assert.AreEqual(newProduct.EAN, productResponse.EAN);
    }

    [TestMethod]
    public async Task CreatingDuplicateProductReturnsExistingProduct()
    {
        ProductRequest newProduct = new(
            RetailName: $"Duplicate Test Product {Guid.NewGuid():N}",
            ActiveIngredient: "Duplicate Test Ingredient",
            EAN: "9876543210987"
        );

        using var firstRequestMessage = new HttpRequestMessage(HttpMethod.Post, "/product");
        firstRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        firstRequestMessage.Content = JsonContent.Create(newProduct);

        var firstResponse = await _client!.SendAsync(firstRequestMessage);
        firstResponse.EnsureSuccessStatusCode();

        var firstProductResponse = await firstResponse.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.IsNotNull(firstProductResponse, "Expected a valid ProductResponse after creating the first product.");

        var secondRequestMessage = new HttpRequestMessage(HttpMethod.Post, "/product");
        secondRequestMessage.Headers.Authorization = firstRequestMessage.Headers.Authorization;
        secondRequestMessage.Content = firstRequestMessage.Content;

        var secondResponse = await _client.SendAsync(secondRequestMessage);
        secondResponse.EnsureSuccessStatusCode();

        var secondProductResponse = await secondResponse.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.IsNotNull(secondProductResponse, "Expected a valid ProductResponse after attempting to create a duplicate product.");
        Assert.AreEqual(firstProductResponse.Id, secondProductResponse.Id, "Expected the same product ID for duplicate creation attempt.");
    }
}