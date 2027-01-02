namespace Shuttle.Hopper.Scheduling;

/// <summary>
///     The Shuttle.Access permissions.  Schedules and subscriptions do not belong to a tenant, so these have to be granted in the system tenant.
/// </summary>
public static class Permissions
{
    public const string Administrator = "scheduling://*";

    public static class Schedules
    {
        public const string Manage = "scheduling://schedules/manage";
        public const string View = "scheduling://schedules/view";
    }

    public static class Subscriptions
    {
        public const string Manage = "scheduling://subscriptions/manage";
        public const string View = "scheduling://subscriptions/view";
    }
}
