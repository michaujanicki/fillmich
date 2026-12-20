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
}
