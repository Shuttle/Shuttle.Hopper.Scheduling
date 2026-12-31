using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shuttle.Hopper.Scheduling.SqlServer;
using Shuttle.Hopper.SqlServer.Subscription;
using Shuttle.Plugins;

namespace Shuttle.Hopper.Scheduling.Server;

internal class Program
{
    private static async Task Main()
    {
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

        var configurationFolder = Environment.GetEnvironmentVariable("CONFIGURATION_FOLDER");

        if (string.IsNullOrEmpty(configurationFolder))
        {
            throw new ApplicationException("Environment variable `CONFIGURATION_FOLDER` has not been set.");
        }

        var appsettingsPath = Path.Combine(configurationFolder, "appsettings.json");

        if (!File.Exists(appsettingsPath))
        {
            throw new ApplicationException($"File '{appsettingsPath}' cannot be accessed/found.");
        }

        await Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                var configuration = new ConfigurationBuilder()
                    .AddUserSecrets<Program>(true)
                    .AddEnvironmentVariables()
                    .AddJsonFile(appsettingsPath)
                    .Build();

                services
                    .AddSingleton<IConfiguration>(configuration)
                    .AddLogging(loggingBuilder =>
                    {
                        loggingBuilder.AddConsole();
                    })
                    .AddScheduling()
                    .UseSqlServer(options =>
                    {
                        configuration.GetSection(SchedulingSqlServerOptions.SectionName).Bind(options);

                        options.ConnectionString = configuration.GetConnectionString("Scheduling") ?? throw new ApplicationException("Missing connection string 'Scheduling'.");
                    })
                    .Services
                    .AddPlugins(configuration, options =>
                    {
                        options.PluginFolder = Environment.GetEnvironmentVariable("PLUGINS_FOLDER") ?? options.PluginFolder;
                        options.SettingsFolder = configurationFolder;
                    })
                    .AddHopper(options =>
                    {
                        configuration.GetSection(HopperOptions.SectionName).Bind(options);
                    })
                    .UseSqlServerSubscription(options =>
                    {
                        configuration.GetSection(SqlServerSubscriptionOptions.SectionName).Bind(options);

                        if (string.IsNullOrWhiteSpace(options.ConnectionString))
                        {
                            options.ConnectionString = configuration.GetConnectionString("Subscription") ?? throw new ApplicationException("Missing connection string 'Subscription'.");
                        }
                    })
                    .Services
                    .AddHostedService<Scheduler>();
            })
            .Build()
            .RunAsync();
    }
}