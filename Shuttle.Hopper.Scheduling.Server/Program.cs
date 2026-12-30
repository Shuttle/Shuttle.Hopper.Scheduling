using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shuttle.Hopper.Plugins;
using Shuttle.Hopper.Scheduling.SqlServer;
using Shuttle.Hopper.SqlServer.Subscription;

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
                    .AddHopper(options =>
                    {
                        configuration.GetSection(HopperOptions.SectionName).Bind(options);
                    })
                    .UseTransportPlugins(configuration, options =>
                    {
                        options.PluginFolder = Environment.GetEnvironmentVariable("TRANSPORTS_FOLDER") ?? TransportPluginOptions.DefaultFolder;
                        options.SettingsFolder = configurationFolder;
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