using FillmichAPI;
using FillmichAPI.Auth;
using FillmichAPI.Data;
using FillmichAPI.Data.Seeding;
using FillmichAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;


public class Program
{
    public static WebApplication CreateApp(string[] args, string? sqliteFilePath = null)
    {
        var builder = WebApplication.CreateBuilder(args);

        Console.WriteLine("Initializing application...");

        var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
        Console.WriteLine($"Using database provider: {provider}");

        string connectionString;
        if (sqliteFilePath is null)
        {
            connectionString = builder.Configuration.GetConnectionString("Default")
                ?? "Data Source=database.sqlite";
        }
        else
        {
            var sqliteConnectionStringBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = sqliteFilePath
            };
            connectionString = sqliteConnectionStringBuilder.ToString();
        }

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

                // Add the Npgsql EF Core package when you introduce PostgreSQL.
                // case "postgres":
                //     options.UseNpgsql(connectionString);
                //     break;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported database provider '{provider}'.");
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

    public static void Main(string[] args) => CreateApp(args).Run();
}