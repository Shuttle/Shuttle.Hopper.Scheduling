using Shuttle.Contract;

namespace Shuttle.Hopper.Scheduling;

/// <summary>
///     The subscription of an inbox to a message type, as used by Shuttle.Hopper when a message is published.
/// </summary>
public class Subscription(string messageType, string inboxWorkQueueUri)
{
    public string InboxWorkQueueUri { get; } = Guard.AgainstEmpty(inboxWorkQueueUri);
    public string MessageType { get; } = Guard.AgainstEmpty(messageType);

    public class Specification
    {
        public string InboxWorkQueueUriMatch { get; private set; } = string.Empty;
        public string MessageTypeMatch { get; private set; } = string.Empty;

        public Specification WithInboxWorkQueueUriMatch(string inboxWorkQueueUriMatch)
        {
            InboxWorkQueueUriMatch = Guard.AgainstNull(inboxWorkQueueUriMatch);

            return this;
        }

        public Specification WithMessageTypeMatch(string messageTypeMatch)
        {
            MessageTypeMatch = Guard.AgainstNull(messageTypeMatch);

            return this;
        }
    }
}
