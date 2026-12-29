using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Shuttle.Hopper.Scheduling.SqlServer;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SchedulingDbContext>
{
    public SchedulingDbContext CreateDbContext(string[] args)
    {
        /*
            Either specify the connection string as an application argument:

                dotnet ef database update -- --connection "<connection-string>"

            or right-click on `Shuttle.Hopper.Scheduling.SqlServer` and select `Manage User Secrets`:

                {
                  "Shuttle": {
                    "Hopper": {
                      "Scheduling": {
                        "SqlServer": {
                          "ConnectionString": "Data Source=.;Initial Catalog=Scheduling;user id=<user>;password=<password>;TrustServerCertificate=true"
                        }
                      }
                    }
                  }
                }
        */

        var options = GetOptions(args);

        var optionsBuilder = new DbContextOptionsBuilder<SchedulingDbContext>();

        optionsBuilder.UseSqlServer(options.ConnectionString, builder => builder.MigrationsHistoryTable("__EFMigrationsHistory", options.Schema));

        return new(optionsBuilder.Options, Options.Create(options));
    }

    private static SchedulingSqlServerOptions GetOptions(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (!string.Equals(args[i], "--connection", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return i + 1 >= args.Length
                ? throw new ArgumentException("Missing value for --connection.")
                : new() { ConnectionString = args[i + 1] };
        }

        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<DesignTimeDbContextFactory>()
            .Build();

        return configuration.GetSection(SchedulingSqlServerOptions.SectionName).Get<SchedulingSqlServerOptions>()
               ?? throw new ArgumentException($"Specify the connection string using '--connection', or add a configuration section for '{SchedulingSqlServerOptions.SectionName}'.");
    }
}
