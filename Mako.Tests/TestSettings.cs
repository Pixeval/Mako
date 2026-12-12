using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace Mako.Tests;

[TestClass]
public static class TestSettings
{
    public static string? RefreshToken { get; } = Environment.GetEnvironmentVariable("MAKO_TEST_REFRESH_TOKEN");

    public static bool HasRefreshToken => !string.IsNullOrWhiteSpace(RefreshToken);

    public static MakoClient Client { get; } = new(new(), NullLogger.Instance);

    [AssemblyInitialize]
    public static Task AssemblyInitAsync(TestContext _) =>
        HasRefreshToken ? Client.SetTokenAsync(RefreshToken) : Task.CompletedTask;

    [AssemblyCleanup]
    public static ValueTask AssemblyCleanupAsync() => Client.DisposeAsync();
}
