using System.Runtime.Loader;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shuttle.Plugins;

namespace Shuttle.Hopper.Scheduling.Tests;

/// <summary>
///     Loads the published output of the Sql Server plugin, which the tests do not reference; no infrastructure is required.
/// </summary>
[TestFixture]
public class SchedulingSqlServerPluginFixture
{
    private const string PluginName = "Shuttle.Hopper.Scheduling.SqlServer";
    private const string Unreachable = "server=tcp:127.0.0.1,1;database=none;user id=none;password=none;Connect Timeout=1;ConnectRetryCount=0;TrustServerCertificate=true";

    private string _settingsFolder = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _settingsFolder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "settings", Guid.NewGuid().ToString("n"))).FullName;

        File.WriteAllText(Path.Combine(_settingsFolder, $"{PluginName}.settings.json"), "{}");
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_settingsFolder, true);
    }

    private ServiceProvider Build(Dictionary<string, string?> options, Dictionary<string, string?>? configuration = null)
    {
        var values = new Dictionary<string, string?>(configuration ?? []);

        foreach (var (key, value) in options)
        {
            values.Add($"{PluginOptions.SectionName}:{PluginName}:Options:{key}", value);
        }

        return new ServiceCollection()
            .AddLogging()
            .AddPlugins(new ConfigurationBuilder().AddInMemoryCollection(values).Build(), pluginOptions =>
            {
                pluginOptions.PluginFolder = "published";
                pluginOptions.SettingsFolder = _settingsFolder;
            })
            .BuildServiceProvider();
    }

    private static async Task AssertUsesSqlServerAsync(ServiceProvider serviceProvider)
    {
        await using var scope = serviceProvider.CreateAsyncScope();

        var repository = scope.ServiceProvider.GetRequiredService<IScheduleRepository>();

        Assert.That(AssemblyLoadContext.GetLoadContext(repository.GetType().Assembly), Is.Not.SameAs(AssemblyLoadContext.Default));

        // A `SqlException` is only possible once Entity Framework, and the client that it uses, have been loaded.
        var exception = (await Assert.CatchAsync(async () => await repository.FindAsync(Guid.NewGuid())))!;

        Assert.That(exception.ToString(), Does.Contain("SqlException"));
    }

    [Test]
    public async Task Should_be_able_to_use_a_connection_string_async()
    {
        await using var serviceProvider = Build(new() { ["ConnectionString"] = Unreachable });

        await AssertUsesSqlServerAsync(serviceProvider);
    }

    [Test]
    public async Task Should_be_able_to_use_a_connection_string_of_the_application_async()
    {
        await using var serviceProvider = Build(new() { ["ConnectionStringName"] = "Main" }, new() { ["ConnectionStrings:Main"] = Unreachable });

        await AssertUsesSqlServerAsync(serviceProvider);
    }

    [Test]
    public void Should_fail_when_the_connection_string_of_the_application_does_not_exist()
    {
        Assert.That(() => Build(new() { ["ConnectionStringName"] = "Unknown" }), Throws.TypeOf<PluginException>().With.Message.Contains("Missing connection string 'Unknown'"));
    }

    [Test]
    public async Task Should_be_able_to_use_the_subscription_store_async()
    {
        await using var serviceProvider = Build(new() { ["ConnectionString"] = Unreachable, ["Subscription:ConnectionStringName"] = "Main" }, new() { ["ConnectionStrings:Main"] = Unreachable });
        await using var scope = serviceProvider.CreateAsyncScope();

        var repository = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();

        var exception = (await Assert.CatchAsync(async () => await repository.SearchAsync(new())))!;

        Assert.That(exception.ToString(), Does.Contain("SqlException"));
    }

    [Test]
    public async Task Should_not_require_the_subscription_store_async()
    {
        await using var serviceProvider = Build(new() { ["ConnectionString"] = Unreachable });

        Assert.That(serviceProvider.GetRequiredService<IServiceProviderIsService>().IsService(typeof(ISubscriptionRepository)), Is.False);
    }

    [Test]
    public void Should_fail_when_the_subscription_store_has_no_connection_string()
    {
        Assert.That(() => Build(new() { ["ConnectionString"] = Unreachable, ["Subscription:Schema"] = "dbo" }), Throws.TypeOf<PluginException>().With.Message.Contains("'Subscription:ConnectionStringName' is required"));
    }

    [Test]
    public void Should_fail_when_there_is_no_connection_string()
    {
        Assert.That(() => Build(new()), Throws.TypeOf<PluginException>().With.Message.Contains("'ConnectionStringName' is required"));
    }
}
