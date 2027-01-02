using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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

        var host = Host.CreateDefaultBuilder()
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
                    .AddPlugins(configuration, options =>
                    {
                        options.PluginFolder = Environment.GetEnvironmentVariable("PLUGINS_FOLDER") ?? options.PluginFolder;
                        options.SettingsFolder = configurationFolder;
                    })
                    .AddHopper(options =>
                    {
                        configuration.GetSection(HopperOptions.SectionName).Bind(options);
                    })
                    .Services
                    .AddHostedService<Scheduler>();
            })
            .Build();

        if (!host.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IScheduleRepository)))
        {
            throw new ApplicationException($"No plugin has registered an implementation of '{nameof(IScheduleRepository)}'.");
        }

        await host.RunAsync();
    }
}