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

        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<DesignTimeDbContextFactory>()
            .AddCommandLine(args, new Dictionary<string, string>
            {
                ["--connection"] = $"{SchedulingSqlServerOptions.SectionName}:{nameof(SchedulingSqlServerOptions.ConnectionString)}"
            })
            .Build();

        var options = configuration.GetSection(SchedulingSqlServerOptions.SectionName).Get<SchedulingSqlServerOptions>()
                      ?? throw new InvalidOperationException($"Could not find a section called '{SchedulingSqlServerOptions.SectionName}' in the configuration.");

        var optionsBuilder = new DbContextOptionsBuilder<SchedulingDbContext>();

        optionsBuilder.UseSqlServer(options.ConnectionString, builder => builder.MigrationsHistoryTable("__EFMigrationsHistory", options.Schema));

        return new(optionsBuilder.Options, Options.Create(options));
    }
}
