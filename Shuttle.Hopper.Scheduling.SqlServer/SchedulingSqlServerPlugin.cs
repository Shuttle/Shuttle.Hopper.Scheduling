using Microsoft.Extensions.Configuration;
using Shuttle.Contract;
using Shuttle.Hopper.Scheduling.SqlServer;
using Shuttle.Plugins;

[assembly: Plugin(typeof(SchedulingSqlServerPlugin))]

namespace Shuttle.Hopper.Scheduling.SqlServer;

public class SchedulingSqlServerPlugin : IPlugin
{
    public void Configure(IPluginContext context)
    {
        Guard.AgainstNull(context);

        var schedulingBuilder = new SchedulingBuilder(context.Services);
        var connectionString = GetConnectionString(context, context.Options);

        schedulingBuilder.UseSqlServer(options =>
        {
            context.Options.Bind(options);

            options.ConnectionString = connectionString;
        });

        var subscriptionOptions = context.Options.GetSection("Subscription");

        // Only required by an application that manages the subscriptions, which the server does not.
        if (!subscriptionOptions.Exists())
        {
            return;
        }

        var subscriptionConnectionString = GetConnectionString(context, subscriptionOptions);

        schedulingBuilder.UseSqlServerSubscription(options =>
        {
            subscriptionOptions.Bind(options);

            options.ConnectionString = subscriptionConnectionString;
        });
    }

    // Uses the same options as `Shuttle.Hopper.SqlServer.Subscription`, where the name is that of a connection string of the application.
    private static string GetConnectionString(IPluginContext context, IConfiguration options)
    {
        var connectionString = options[nameof(SchedulingSqlServerOptions.ConnectionString)];

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return connectionString;
        }

        var connectionStringName = options["ConnectionStringName"];

        if (string.IsNullOrWhiteSpace(connectionStringName))
        {
            throw new InvalidOperationException($"Either option '{GetKey("ConnectionString")}' or '{GetKey("ConnectionStringName")}' is required.");
        }

        connectionString = context.Configuration.GetConnectionString(connectionStringName);

        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException($"Missing connection string '{connectionStringName}'.")
            : connectionString;

        string GetKey(string name)
        {
            return ReferenceEquals(options, context.Options) ? name : $"Subscription:{name}";
        }
    }
}
