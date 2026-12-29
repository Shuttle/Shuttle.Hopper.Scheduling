using Shuttle.Contract;
using Shuttle.Cron;

namespace Shuttle.Hopper.Scheduling;

public class Schedule
{
    private CronExpression _cronExpression;

    public Schedule(Guid id, string name, string cronExpression, DateTimeOffset? nextNotificationAt, string? inboxWorkQueueUri)
    {
        Id = id;
        Name = Guard.AgainstEmpty(name);
        CronExpression = Guard.AgainstEmpty(cronExpression);
        _cronExpression = new(CronExpression);
        NextNotificationAt = nextNotificationAt ?? GetNextNotification();
        InboxWorkQueueUri = inboxWorkQueueUri;
    }

    public string CronExpression { get; private set; }

    public Guid Id { get; }

    public string? InboxWorkQueueUri { get; private set; }

    public string Name { get; private set; }
    public DateTimeOffset NextNotificationAt { get; private set; }
    public bool ShouldPublish => string.IsNullOrWhiteSpace(InboxWorkQueueUri);

    public bool ShouldSendNotification => DateTimeOffset.UtcNow >= NextNotificationAt;

    private DateTimeOffset GetNextNotification()
    {
        // The cron expression is evaluated in the local time zone.
        return new DateTimeOffset(DateTime.SpecifyKind(_cronExpression.NextOccurrence(), DateTimeKind.Local)).ToUniversalTime();
    }

    public void SetCronExpression(string cronExpression)
    {
        CronExpression = Guard.AgainstEmpty(cronExpression);
        _cronExpression = new(CronExpression);
        NextNotificationAt = GetNextNotification();
    }

    public void SetInboxWorkQueueUri(string? inboxWorkQueueUri)
    {
        InboxWorkQueueUri = inboxWorkQueueUri;
    }

    public void SetName(string name)
    {
        Name = Guard.AgainstEmpty(name);
    }

    public void SetNextNotification()
    {
        NextNotificationAt = GetNextNotification();
    }

    public class Specification
    {
        public List<Guid> Ids { get; } = [];
        public string NameMatch { get; private set; } = string.Empty;
        public DateTimeOffset? NextNotificationAtFromInclusive { get; private set; }
        public DateTimeOffset? NextNotificationAtToExclusive { get; private set; }

        public Specification AddId(Guid id)
        {
            Ids.Add(id);

            return this;
        }

        public Specification AddIds(IEnumerable<Guid> ids)
        {
            Ids.AddRange(Guard.AgainstNull(ids));

            return this;
        }

        public Specification WithNameMatch(string nameMatch)
        {
            NameMatch = Guard.AgainstNull(nameMatch);

            return this;
        }

        public Specification WithNextNotificationAtFromInclusive(DateTimeOffset value)
        {
            NextNotificationAtFromInclusive = value;

            return this;
        }

        public Specification WithNextNotificationAtToExclusive(DateTimeOffset value)
        {
            NextNotificationAtToExclusive = value;

            return this;
        }
    }
}