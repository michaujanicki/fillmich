using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace FillmichAPI.Tests;

[TestClass]
public sealed class TestEnvironmentSettings
{
    private static string? _previousDatabaseProvider;
    private static string? _previousJwtKey;

    [AssemblyInitialize]
    public static void ConfigureTestEnvironment(TestContext _)
    {
        _previousDatabaseProvider = Environment.GetEnvironmentVariable("Database__Provider");
        _previousJwtKey = Environment.GetEnvironmentVariable("Jwt__Key");

        // Environment variables override Development User Secrets when the app starts.
        Environment.SetEnvironmentVariable("Database__Provider", "Sqlite");
        Environment.SetEnvironmentVariable("Jwt__Key", "0123456789abcdef0123456789abcdef");
    }

    [AssemblyCleanup]
    public static void RestoreTestEnvironment()
    {
        Environment.SetEnvironmentVariable("Database__Provider", _previousDatabaseProvider);
        Environment.SetEnvironmentVariable("Jwt__Key", _previousJwtKey);
    }
}
