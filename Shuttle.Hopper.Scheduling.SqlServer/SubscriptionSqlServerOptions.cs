namespace Shuttle.Hopper.Scheduling.SqlServer;

/// <summary>
///     The store used by `Shuttle.Hopper.SqlServer.Subscription`, which may be in another database than the schedules.
/// </summary>
public class SubscriptionSqlServerOptions
{
    public const string SectionName = "Shuttle:Hopper:Scheduling:SqlServer:Subscription";

    public TimeSpan CommandTimeout { get; set; } = TimeSpan.FromMinutes(1);
    public string ConnectionString { get; set; } = string.Empty;
    public string Schema { get; set; } = "dbo";
}
