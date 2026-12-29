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


    public async Task<PackageResponse> CreateExamplePackageAsync()
    {
                int productId = await CreateExampleProductAsync();
        
        PackageRequest newPackageRequest = new(
            ProductId: productId,
            UnitOfMeasureId: 1,
            FullCount: 10,
            CountLeft: 10,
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

        return createdPackage;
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
        PackageResponse createdPackage = await CreateExamplePackageAsync();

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

    [TestMethod]
    public async Task CreateTwoPackagesAndRetrieveListTest()
    {
        int productId = await CreateExampleProductAsync();
        
        PackageRequest newPackageRequest1 = new(
            ProductId: productId,
            UnitOfMeasureId: 1,
            FullCount: 100,
            CountLeft: 100,
            ExpirationDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            SerialNumber: "SN987654",
            LotNumber: "LOT987654"
        );

        PackageRequest newPackageRequest2 = new(
            ProductId: productId,
            UnitOfMeasureId: 1,
            FullCount: 200,
            CountLeft: 200,
            ExpirationDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2)),
            SerialNumber: "SN123456",
            LotNumber: "LOT123456"
        );

        using var createRequestMessage = new HttpRequestMessage(HttpMethod.Post, "/package");
        createRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        createRequestMessage.Content = JsonContent.Create(newPackageRequest1);

        var createResponse = await _client!.SendAsync(createRequestMessage);
        createResponse.EnsureSuccessStatusCode();

        var createdPackage = await createResponse.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(createdPackage, "Expected a valid PackageResponse after creating a new package.");

        using var createRequestMessage2 = new HttpRequestMessage(HttpMethod.Post, "/package");
        createRequestMessage2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        createRequestMessage2.Content = JsonContent.Create(newPackageRequest2);

        var createResponse2 = await _client!.SendAsync(createRequestMessage2);
        createResponse2.EnsureSuccessStatusCode();

        var createdPackage2 = await createResponse2.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(createdPackage2, "Expected a valid PackageResponse after creating a new package.");

        using var createListRequest = new HttpRequestMessage(HttpMethod.Get, "/package");
        createListRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        var listResponse = await _client!.SendAsync(createListRequest);

        listResponse.EnsureSuccessStatusCode();
        var packagesList = await listResponse.Content.ReadFromJsonAsync<List<PackageResponse>>();
        Assert.IsNotNull(packagesList, "Expected a valid list of PackageResponse objects.");
        Assert.HasCount(2, packagesList, "Expected two packages in the list response.");

        PackageResponse? retrievedPackage1 = packagesList.FirstOrDefault(p => p.Id == createdPackage!.Id);
        PackageResponse? retrievedPackage2 = packagesList.FirstOrDefault(p => p.Id == createdPackage2!.Id);

        Assert.IsNotNull(retrievedPackage1, "The first created package should be present in the retrieved list.");
        Assert.IsNotNull(retrievedPackage2, "The second created package should be present in the retrieved list.");
        Assert.AreEqual(createdPackage.ProductId, retrievedPackage1!.ProductId, "The retrieved first package ProductId should match the created package ProductId.");
        Assert.AreEqual(createdPackage2.ProductId, retrievedPackage2!.ProductId, "The retrieved second package ProductId should match the created package ProductId.");
        Assert.AreEqual(createdPackage.FullCount, retrievedPackage1!.FullCount, "The retrieved first package FullCount should match the created package FullCount.");
        Assert.AreEqual(createdPackage2.FullCount, retrievedPackage2!.FullCount, "The retrieved second package FullCount should match the created package FullCount.");
        Assert.AreEqual(createdPackage.CountLeft, retrievedPackage1!.CountLeft, "The retrieved first package CountLeft should match the created package CountLeft.");
        Assert.AreEqual(createdPackage2.CountLeft, retrievedPackage2!.CountLeft, "The retrieved second package CountLeft should match the created package CountLeft.");
        Assert.AreEqual(createdPackage.ExpirationDate, retrievedPackage1!.ExpirationDate, "The retrieved first package ExpirationDate should match the created package ExpirationDate.");
        Assert.AreEqual(createdPackage2.ExpirationDate, retrievedPackage2!.ExpirationDate, "The retrieved second package ExpirationDate should match the created package ExpirationDate.");
        Assert.AreEqual(createdPackage.SerialNumber, retrievedPackage1!.SerialNumber, "The retrieved first package SerialNumber should match the created package SerialNumber.");
        Assert.AreEqual(createdPackage2.SerialNumber, retrievedPackage2!.SerialNumber, "The retrieved second package SerialNumber should match the created package SerialNumber.");
        Assert.AreEqual(createdPackage.LotNumber, retrievedPackage1!.LotNumber, "The retrieved first package LotNumber should match the created package LotNumber.");
        Assert.AreEqual(createdPackage2.LotNumber, retrievedPackage2!.LotNumber, "The retrieved second package LotNumber should match the created package LotNumber.");

    }

    [TestMethod]
    public async Task CreateThenDeleteAndTryToGetDeletedPackageTest()
    {
        PackageResponse createdPackage = await CreateExamplePackageAsync();
        Assert.IsNotNull(createdPackage, "Expected a valid PackageResponse after creating a new package.");

        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"/package/{createdPackage.Id}");
        deleteRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage deleteResponse = await _client.SendAsync(deleteRequest);
        deleteResponse.EnsureSuccessStatusCode();

        using var getRequest = new HttpRequestMessage(HttpMethod.Get, $"/package/{createdPackage.Id}");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);

        HttpResponseMessage getResponse = await _client.SendAsync(getRequest);

        Assert.IsFalse(getResponse.IsSuccessStatusCode, "Expected failure when trying to retrieve a deleted package.");
    }

    [TestMethod]
    public async Task UpdatePackageTest()
    {
        PackageResponse createdPackage = await CreateExamplePackageAsync();
        Assert.IsNotNull(createdPackage, "Expected a valid PackageResponse after creating a new package.");

        PackageRequest packageUpdateModel = new(
            ProductId: createdPackage.ProductId,
            UnitOfMeasureId: createdPackage.UnitOfMeasureId,
            FullCount: 80,
            CountLeft: 80,
            ExpirationDate: createdPackage.ExpirationDate,
            SerialNumber: createdPackage.SerialNumber,
            LotNumber: createdPackage.LotNumber
        );

        using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/package/{createdPackage.Id}");
        updateRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        updateRequest.Content = JsonContent.Create(packageUpdateModel);

        HttpResponseMessage updateResponse = await _client.SendAsync(updateRequest);
        updateResponse.EnsureSuccessStatusCode();

        PackageResponse updatedPackage = await updateResponse.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(updatedPackage, "Expected a valid PackageResponse after updating the package.");

        Assert.AreEqual(packageUpdateModel.FullCount, updatedPackage.FullCount, "The updated package FullCount should match the update model.");
        Assert.AreEqual(packageUpdateModel.CountLeft, updatedPackage.CountLeft, "The updated package CountLeft should match the update model.");
        Assert.AreEqual(packageUpdateModel.ExpirationDate, updatedPackage.ExpirationDate, "The updated package ExpirationDate should match the update model.");
        Assert.AreEqual(packageUpdateModel.SerialNumber, updatedPackage.SerialNumber, "The updated package SerialNumber should match the update model.");
        Assert.AreEqual(packageUpdateModel.LotNumber, updatedPackage.LotNumber, "The updated package LotNumber should match the update model.");

        using var getRequest = new HttpRequestMessage(HttpMethod.Get, $"/package/{createdPackage.Id}");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        HttpResponseMessage getResponse = await _client.SendAsync(getRequest);
        getResponse.EnsureSuccessStatusCode();

        PackageResponse retrievedPackage = await getResponse.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(retrievedPackage, "Expected a valid PackageResponse when retrieving the updated package.");
        Assert.AreEqual(updatedPackage.FullCount, retrievedPackage.FullCount, "The retrieved package FullCount should match the updated package FullCount.");
        Assert.AreEqual(updatedPackage.CountLeft, retrievedPackage.CountLeft, "The retrieved package CountLeft should match the updated package CountLeft.");
        Assert.AreEqual(updatedPackage.ExpirationDate, retrievedPackage.ExpirationDate, "The retrieved package ExpirationDate should match the updated package ExpirationDate.");
        Assert.AreEqual(updatedPackage.SerialNumber, retrievedPackage.SerialNumber, "The retrieved package SerialNumber should match the updated package SerialNumber.");
        Assert.AreEqual(updatedPackage.LotNumber, retrievedPackage.LotNumber, "The retrieved package LotNumber should match the updated package LotNumber.");
    }


    [TestMethod]
    public async Task ConsumeTest()
    {
        PackageResponse createdPackage = await CreateExamplePackageAsync();
        Assert.IsNotNull(createdPackage, "Expected a valid PackageResponse after creating a new package.");
        Assert.IsNotNull(createdPackage.CountLeft, "CountLeft should not be null for the created package.");

        Assert.IsGreaterThan(0, createdPackage.CountLeft.Value, "CountLeft should be greater than 0 for the created package.");
        Assert.IsLessThan(100, createdPackage.CountLeft.Value, "CountLeft should be less than 100 for the created package. Greater values may slow down the test too much.");
        int countLeft = createdPackage.CountLeft.Value;

        ConsumeRequest consumeRequestBody = new(Amount: 1);

        while (countLeft >= 0)
        {
            using var consumeRequest = new HttpRequestMessage(HttpMethod.Post, $"/package/{createdPackage.Id}/consume");
            consumeRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
            consumeRequest.Content = JsonContent.Create(consumeRequestBody);

            HttpResponseMessage consumeResponse = await _client.SendAsync(consumeRequest);


            if (countLeft == 0)
            {
                Assert.IsFalse(consumeResponse.IsSuccessStatusCode, "Expected failure when trying to consume from a package with CountLeft = 0.");
                break;
            }

            consumeResponse.EnsureSuccessStatusCode();
            PackageResponse consumedPackage = await consumeResponse.Content.ReadFromJsonAsync<PackageResponse>();
            Assert.IsNotNull(consumedPackage, "Expected a valid PackageResponse after consuming from the package.");
            Assert.IsNotNull(consumedPackage.CountLeft, "CountLeft should not be null for the consumed package.");
            Assert.AreEqual(countLeft - 1, consumedPackage.CountLeft.Value, "CountLeft should decrease by 1 after consuming.");

            countLeft--;
        }
    }

    // Concurrent requests must not both consume from the same stale package count.
    [TestMethod]
    public async Task ConcurrentConsumeRequestsDoNotOverdrawPackage()
    {
        PackageResponse createdPackage = await CreateExamplePackageAsync();

        // Prepare separate authenticated requests so the database operations can overlap.
        async Task<HttpResponseMessage> SendConsumeRequestAsync()
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"/package/{createdPackage.Id}/consume");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
            request.Content = JsonContent.Create(new ConsumeRequest(Amount: 6));
            return await _client!.SendAsync(request);
        }

        HttpResponseMessage[] responses = await Task.WhenAll(
            SendConsumeRequestAsync(),
            SendConsumeRequestAsync());

        using HttpResponseMessage firstResponse = responses[0];
        using HttpResponseMessage secondResponse = responses[1];
        Assert.AreEqual(1, responses.Count(response => response.IsSuccessStatusCode));
        Assert.AreEqual(1, responses.Count(response =>
            response.StatusCode == System.Net.HttpStatusCode.BadRequest));

        // Verify that only one six-unit decrement was applied to the original count of ten.
        using var getRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/package/{createdPackage.Id}");
        getRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userAccessToken);
        using HttpResponseMessage getResponse = await _client!.SendAsync(getRequest);
        getResponse.EnsureSuccessStatusCode();

        PackageResponse? updatedPackage =
            await getResponse.Content.ReadFromJsonAsync<PackageResponse>();
        Assert.IsNotNull(updatedPackage);
        Assert.AreEqual(4, updatedPackage.CountLeft);
    }

}