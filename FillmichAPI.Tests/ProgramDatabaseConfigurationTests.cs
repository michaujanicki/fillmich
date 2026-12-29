using FillmichAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Data.Common;

namespace FillmichAPI.Tests;

[TestClass]
public sealed class ProgramDatabaseConfigurationTests
{
    [TestMethod]
    public async Task CreateApp_UsesSqliteWhenDatabaseUrlIsNotConfigured()
    {
        await using var app = Program.CreateApp(
            ["--DATABASE_URL=", "--Jwt:Key=0123456789abcdef0123456789abcdef"]);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.AreEqual("Microsoft.EntityFrameworkCore.Sqlite", db.Database.ProviderName);
    }

    [TestMethod]
    public async Task CreateApp_UsesHerokuDatabaseUrlForPostgres()
    {
        await using var app = Program.CreateApp(
        [
            "--Database:Provider=Postgres",
            "--environment=Production",
            "--DATABASE_URL=postgres://test%40user:p%40ss%3Aword@db.example.com:5433/fillmich%20db",
            "--Jwt:Key=0123456789abcdef0123456789abcdef"
        ]);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connection = new DbConnectionStringBuilder
        {
            ConnectionString = db.Database.GetDbConnection().ConnectionString
        };

        Assert.AreEqual("Npgsql.EntityFrameworkCore.PostgreSQL", db.Database.ProviderName);
        Assert.AreEqual("db.example.com", connection["Host"]);
        Assert.AreEqual("5433", connection["Port"]);
        Assert.AreEqual("fillmich db", connection["Database"]);
        Assert.AreEqual("test@user", connection["Username"]);
        Assert.AreEqual("p@ss:word", connection["Password"]);
        Assert.AreEqual("Require", connection["SSL Mode"]);
    }

    [TestMethod]
    public async Task CreateApp_MigrationModeDoesNotRequireJwtKey()
    {
        await using var app = Program.CreateApp(
        [
            "--Database:Provider=Postgres",
            "--environment=Production",
            "--DATABASE_URL=postgres://user:password@db.example.com:5432/fillmich"
        ],
        migrationMode: true);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.AreEqual("Npgsql.EntityFrameworkCore.PostgreSQL", db.Database.ProviderName);
    }

    [TestMethod]
    public async Task CreateApp_DisablesSslForDatabaseUrlInDevelopment()
    {
        await using var app = Program.CreateApp(
        [
            "--Database:Provider=Postgres",
            "--environment=Development",
            "--DATABASE_URL=postgres://user:password@localhost:5432/fillmich_dev",
            "--Jwt:Key=0123456789abcdef0123456789abcdef"
        ]);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connection = new DbConnectionStringBuilder
        {
            ConnectionString = db.Database.GetDbConnection().ConnectionString
        };

        Assert.AreEqual("Disable", connection["SSL Mode"]);
    }

    [TestMethod]
    public async Task CreateApp_DisablesSslForConfiguredConnectionStringInDevelopment()
    {
        await using var app = Program.CreateApp(
        [
            "--environment=Development",
            "--Database:Provider=Postgres",
            "--ConnectionStrings:Default=Host=localhost;Database=fillmich_dev;Username=user;Password=password",
            "--Jwt:Key=0123456789abcdef0123456789abcdef"
        ]);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connection = new DbConnectionStringBuilder
        {
            ConnectionString = db.Database.GetDbConnection().ConnectionString
        };

        Assert.AreEqual("Disable", connection["SSL Mode"]);
    }
}
