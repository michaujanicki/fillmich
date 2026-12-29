using FillmichAPI;
using FillmichAPI.Auth;
using FillmichAPI.Data;
using FillmichAPI.Data.Seeding;
using FillmichAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using Microsoft.EntityFrameworkCore;


public class Program
{
    public static WebApplication CreateApp(string[] args, string? sqliteFilePath = null)
    {
        var builder = WebApplication.CreateBuilder(args);

        Console.WriteLine("Initializing application...");

        var databaseUrl = builder.Configuration["DATABASE_URL"];
        var provider = builder.Configuration["Database:Provider"]
            ?? (string.IsNullOrWhiteSpace(databaseUrl) ? "Sqlite" : "Postgres");
        Console.WriteLine($"Using database provider: {provider}");

        string connectionString = provider.ToLowerInvariant() switch
        {
            "sqlite" => GetSqliteConnectionString(builder.Configuration, sqliteFilePath),
            "postgres" => GetPostgresConnectionString(
                builder.Configuration,
                databaseUrl,
                builder.Environment.IsDevelopment()),
            _ => throw new InvalidOperationException(
                $"Unsupported database provider '{provider}'.")
        };

        builder.Services.AddDbContext<AppDbContext>(options =>
        {
            switch (provider.ToLowerInvariant())
            {
                case "sqlite":
                    // Seeding according to docs: https://learn.microsoft.com/en-us/ef/core/modeling/data-seeding
                    options.UseSqlite(connectionString)
                        .UseSeeding((context, _) => UnitOfMeasureSeeder.Seed(context))
                        .UseAsyncSeeding((context, _, cancellationToken) =>
                            UnitOfMeasureSeeder.SeedAsync(context, cancellationToken));
                    break;

                case "postgres":
                    options.UseNpgsql(connectionString)
                        .UseSeeding((context, _) => UnitOfMeasureSeeder.Seed(context))
                        .UseAsyncSeeding((context, _, cancellationToken) =>
                        UnitOfMeasureSeeder.SeedAsync(context, cancellationToken));
                    break;
            }
        });

        builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        builder.Services.AddJwtAuthentication(builder.Configuration);

        var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapAuthEndpoints();
        app.MapEndpoints();

        return app;
    }

    private static string GetSqliteConnectionString(
        IConfiguration configuration,
        string? sqliteFilePath)
    {
        if (sqliteFilePath is null)
        {
            return configuration.GetConnectionString("Default")
                ?? "Data Source=database.sqlite";
        }

        var sqliteConnectionStringBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = sqliteFilePath
        };
        return sqliteConnectionStringBuilder.ToString();
    }

    private static string GetPostgresConnectionString(
        IConfiguration configuration,
        string? databaseUrl,
        bool isDevelopment)
    {
        if (!string.IsNullOrWhiteSpace(databaseUrl))
        {
            if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != "postgres" && uri.Scheme != "postgresql"))
            {
                throw new InvalidOperationException(
                    "DATABASE_URL must be a valid PostgreSQL URL.");
            }

            var credentials = uri.UserInfo.Split(':', 2);
            var databaseName = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            if (credentials.Length != 2
                || string.IsNullOrWhiteSpace(credentials[0])
                || string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException(
                    "DATABASE_URL must include a username, password, and database name.");
            }

            var connectionStringBuilder = new Npgsql.NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.IsDefaultPort ? 5432 : uri.Port,
                Database = databaseName,
                Username = Uri.UnescapeDataString(credentials[0]),
                Password = Uri.UnescapeDataString(credentials[1]),
                SslMode = isDevelopment ? Npgsql.SslMode.Disable : Npgsql.SslMode.Require
            };
            return connectionStringBuilder.ConnectionString;
        }

        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "PostgreSQL is selected but no DATABASE_URL or ConnectionStrings:Default is configured.");

        if (!isDevelopment)
        {
            return connectionString;
        }

        var developmentConnectionStringBuilder =
            new Npgsql.NpgsqlConnectionStringBuilder(connectionString)
            {
                SslMode = Npgsql.SslMode.Disable
            };
        return developmentConnectionStringBuilder.ConnectionString;
    }

    public static void Main(string[] args) => CreateApp(args).Run();
}