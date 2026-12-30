using FillmichAPI.Data;
using FillmichAPI.Auth.Contracts;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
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
                builder.ConfigureServices(services =>
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseSqlite($"Data Source={sqlitePath}"))));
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

    [TestMethod]
    public async Task RegisterLoginGetMeReturnsUser()
    {
        var client = _client
            ?? throw new InvalidOperationException("The test client was not initialized.");

        // Create account
        var registrationRequest = new RegisterRequest(
            Email: $"jan-{Guid.NewGuid():N}@example.test",
            Password: "a-long-example-password",
            FirstName: "Jan",
            LastName: "Kowalski");

        using var registrationResponse = await client.PostAsJsonAsync(
            "/auth/register",
            registrationRequest);
        Assert.AreEqual(
            System.Net.HttpStatusCode.OK,
            registrationResponse.StatusCode);

        // Attempt to access /auth/me without authentication
        using var unauthenticatedResponse = await client.GetAsync("/auth/me");
        Assert.AreEqual(
            System.Net.HttpStatusCode.Unauthorized,
            unauthenticatedResponse.StatusCode);

        // Log in with the newly created account and obtain an access token
        var loginRequest = new LoginRequest(
            registrationRequest.Email,
            registrationRequest.Password);
        using var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            loginRequest);
        Assert.AreEqual(
            System.Net.HttpStatusCode.OK,
            loginResponse.StatusCode);

        var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>()
            ?? throw new AssertFailedException("Expected the login response to contain a token.");
        Assert.AreEqual("Bearer", login.TokenType);
        Assert.IsFalse(string.IsNullOrWhiteSpace(login.AccessToken));

        // Use the access token to make an authenticated request to /auth/me
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
        meRequest.Headers.Authorization =
            new AuthenticationHeaderValue(login.TokenType, login.AccessToken);

        using var meResponse = await client.SendAsync(meRequest);
        Assert.AreEqual(
            System.Net.HttpStatusCode.OK,
            meResponse.StatusCode);

        var currentUser = await meResponse.Content.ReadFromJsonAsync<UserResponse>()
            ?? throw new AssertFailedException("Expected /auth/me to return the authenticated user.");
        Assert.AreEqual(registrationRequest.Email, currentUser.Email);
        Assert.AreEqual(registrationRequest.FirstName, currentUser.FirstName);
        Assert.AreEqual(registrationRequest.LastName, currentUser.LastName);
    }

    [TestMethod]
    public async Task ChangePasswordAllowsLoginWithNewPasswordOnly()
    {
        var client = _client
            ?? throw new InvalidOperationException("The test client was not initialized.");
        const string oldPassword = "a-long-example-password";
        const string newPassword = "another-long-example-password";
        var email = $"jan-{Guid.NewGuid():N}@example.test";

        var registrationRequest = new RegisterRequest(
            Email: email,
            Password: oldPassword,
            FirstName: "Jan",
            LastName: "Kowalski");
        using var registrationResponse = await client.PostAsJsonAsync(
            "/auth/register",
            registrationRequest);
        Assert.IsTrue(registrationResponse.IsSuccessStatusCode, "Registration failed.");

        using var loginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, oldPassword));
        Assert.AreEqual(System.Net.HttpStatusCode.OK, loginResponse.StatusCode);
        var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>()
            ?? throw new AssertFailedException("Expected the login response to contain a token.");

        using var changePasswordRequest = new HttpRequestMessage(
            HttpMethod.Post,
            "/auth/change-password")
        {
            Content = JsonContent.Create(new PasswordChangeRequest(oldPassword, newPassword))
        };
        changePasswordRequest.Headers.Authorization =
            new AuthenticationHeaderValue(login.TokenType, login.AccessToken);
        using var changePasswordResponse = await client.SendAsync(changePasswordRequest);
        Assert.IsTrue(changePasswordResponse.IsSuccessStatusCode, "Change password request failed.");

        using var oldPasswordLoginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, oldPassword));
            Assert.AreEqual(
                System.Net.HttpStatusCode.Unauthorized,
                oldPasswordLoginResponse.StatusCode);

        using var newPasswordLoginResponse = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, newPassword));
        Assert.IsTrue(newPasswordLoginResponse.IsSuccessStatusCode, "Login with new password failed.");
    }
}