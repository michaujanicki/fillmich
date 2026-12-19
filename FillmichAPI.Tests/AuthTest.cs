using FillmichAPI.Data;
using FillmichAPI.Auth.Contracts;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


namespace FillmichAPI.Tests;

[TestClass]
public sealed class AuthTest
{
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private string? _tempDirectory;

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
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Database:Provider"] = "Sqlite",
                        ["ConnectionStrings:Default"] = $"Data Source={sqlitePath}",
                        ["Jwt:Key"] = "0123456789abcdef0123456789abcdef"
                    })));
        _factory = factory;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Create the database schema if it doesn't exist
        await db.Database.EnsureCreatedAsync();

        _client = factory.CreateClient();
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
    public async Task UnauthenticatedRequestToMeReturnsUnauthorized()
    {
        using var response = await _client!.GetAsync("/auth/me");

        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }


    [TestMethod]
    public async Task RegisterReturnsOk()
    {
        RegisterRequest request = new(
            Email: $"jan-{Guid.NewGuid():N}@example.test",
            Password: "a-long-example-password",
            FirstName: "Jan",
            LastName: "Kowalski");
    
        using var response = await _client!.PostAsJsonAsync("/auth/register", request);
    
        Assert.AreEqual(System.Net.HttpStatusCode.OK, response.StatusCode);
    
        var createdUser = await response.Content.ReadFromJsonAsync<UserResponse>()
            ?? throw new AssertFailedException("Expected the response to contain the created user.");
    
        Assert.IsGreaterThan(0, createdUser.Id);
        Assert.AreEqual(request.Email, createdUser.Email);
        Assert.AreEqual(request.FirstName, createdUser.FirstName);
        Assert.AreEqual(request.LastName, createdUser.LastName);
    }
}