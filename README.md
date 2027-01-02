# Shuttle.Hopper.Scheduling

`Shuttle.Hopper.Scheduling` is a cron-based scheduling service built on top of the [`Shuttle.Hopper`](https://github.com/Shuttle/Shuttle.Hopper) message bus. Schedules are persisted, evaluated against a cron expression, and — when due — dispatched as `ScheduleNotification` messages over the bus for interested endpoints to consume.

The repository is a mono-repo: all the packages share one version and are released together.

## Solution layout

| Project | Description |
|---|---|
| `Shuttle.Hopper.Scheduling` | Core abstractions: the `Schedule` and `Subscription` models, `IScheduleRepository`, `ISubscriptionRepository`, and the `AddScheduling()` registration extension. |
| `Shuttle.Hopper.Scheduling.SqlServer` | Entity Framework Core / SQL Server implementation of `IScheduleRepository`, including migrations, and the SQL Server implementation of `ISubscriptionRepository`. It is loaded by the server and the web API as a [plugin](#plugins). |
| `Shuttle.Hopper.Scheduling.Messages` | The `ScheduleNotification` message contract, referenced by projects that consume schedule notifications. |
| `Shuttle.Hopper.Scheduling.Server` | A worker service host that polls due schedules and publishes/sends `ScheduleNotification` messages via `Shuttle.Hopper`. |
| `Shuttle.Hopper.Scheduling.WebApi` | A minimal-API web service for managing schedules (create, search, update, remove) and subscriptions (add, search, remove). |
| `Shuttle.Hopper.Scheduling.WebApi.Contracts` | The `v1` request/response DTOs used by `Shuttle.Hopper.Scheduling.WebApi`. |
| `Shuttle.Hopper.Scheduling.RestClient` | Calls the web API via `ISchedulingClient`. |

## Packages

| Package | Purpose |
|---|---|
| `Shuttle.Hopper.Scheduling.Messages` | Referenced by consumers to receive notifications. |
| `Shuttle.Hopper.Scheduling.RestClient` | Calls the web API via `ISchedulingClient`; see the [README](Shuttle.Hopper.Scheduling.RestClient/README.md). |
| `Shuttle.Hopper.Scheduling.WebApi.Contracts` | Request/response contracts for the web API, which are included with `Shuttle.Hopper.Scheduling.RestClient`. |

The server and the web API are available as [Docker images](#docker-images). All the projects target .NET 10.

## Registration

Register scheduling with `AddScheduling()`, then choose a storage implementation such as `UseSqlServer()` (from `Shuttle.Hopper.Scheduling.SqlServer`):

```csharp
services
    .AddScheduling()
    .UseSqlServer(options =>
    {
        configuration.GetSection(SchedulingSqlServerOptions.SectionName).Bind(options);

        options.ConnectionString = configuration.GetConnectionString("Scheduling")
            ?? throw new ApplicationException("Missing connection string 'Scheduling'.");
    });
```

`AddScheduling()` returns a `SchedulingBuilder` exposing the underlying `IServiceCollection`, and `UseSqlServer()` registers `IScheduleRepository`, `SchedulingDbContext`, and the options validator needed to run against SQL Server. `UseSqlServerSubscription()` registers `ISubscriptionRepository`, which is only required to manage [subscriptions](#managing-subscriptions).

The server and the web API do not reference a storage implementation; it is loaded as a [plugin](#plugins) instead.

## Plugins

The server and the web API do not reference the SQL Server storage, the subscription store, or any Hopper transport. These are loaded when the application starts, using [Shuttle.Plugins](https://github.com/Shuttle/Shuttle.PlugIns). Each plugin requires its binaries and a settings file, whose names are case-sensitive on Linux:

| Location | Contents |
|---|---|
| `{PLUGINS_FOLDER}/{plugin}` | The binaries of the plugin. The `PLUGINS_FOLDER` environment variable is optional and defaults to the `plugins` folder of the application. |
| `{CONFIGURATION_FOLDER}/{plugin}.settings.json` | The settings of the plugin, next to `appsettings.json`. A plugin is only loaded when this file exists. |

| Plugin | Server | Web API |
|---|---|---|
| `Shuttle.Hopper.Scheduling.SqlServer` | Required | Required |
| `Shuttle.Hopper.SqlServer.Subscription` | Required to publish notifications | Not used |
| `Shuttle.Hopper.{transport}` | At least one | Not used |

Every settings file in the folder is loaded, so the server and the web API should not share a `CONFIGURATION_FOLDER`. The `PLUGINS_FOLDER` may be shared.

Any option may be overridden in the `Shuttle:Plugins:{plugin}:Options` section of the application's configuration, for example using an environment variable:

```text
Shuttle__Plugins__Shuttle.Hopper.Scheduling.SqlServer__Options__Schema
```

Since `appsettings.json` takes precedence over the environment variables of the server, an option should not be specified in both.

### Development

The launch profiles use the `plugins` folder in the root of the repository, which is not under source control. The SQL Server storage is published to it, and has to be published again whenever `Shuttle.Hopper.Scheduling.SqlServer` changes:

```powershell
dotnet publish Shuttle.Hopper.Scheduling.SqlServer -o plugins/Shuttle.Hopper.Scheduling.SqlServer
```

The server also requires the subscription store and the Azure Storage Queues transport, which is active by default. These have to be downloaded again when their version changes:

```powershell
./.package/get-plugin.ps1 -Package Shuttle.Hopper.SqlServer.Subscription,Shuttle.Hopper.AzureStorageQueues -Version 24.0.0-rc.1
```

The `Scheduling` connection string is specified in the user secrets of the server and the web API, as is the `Subscription` connection string.

### Upgrading

The web API does not start without the `Subscription` section in its `Shuttle.Hopper.Scheduling.SqlServer.settings.json`; see [Managing subscriptions](#managing-subscriptions).

The `Shuttle:Hopper:Scheduling:SqlServer` and `Shuttle:Hopper:SqlServer:Subscription` sections of `appsettings.json` are no longer used by the server and the web API. Move these to the settings file of the relevant plugin, and any overrides, such as user secrets, to `Shuttle:Plugins:{plugin}:Options`. The `Scheduling` and `Subscription` connection strings remain in the application's configuration when the settings files specify them as the `ConnectionStringName`.

## The `Schedule` model

Each `Schedule` combines a name, a standard cron expression, and an optional `InboxWorkQueueUri`:

```csharp
public class Schedule
{
    public Guid Id { get; }
    public string Name { get; }
    public string CronExpression { get; }
    public DateTimeOffset NextNotificationAt { get; }
    public string? InboxWorkQueueUri { get; }
}
```

- `CronExpression` is parsed with [`Shuttle.Cron`](https://github.com/Shuttle/Shuttle.Cron) to determine `NextNotificationAt`. It is evaluated in the local time zone of the application, so the server and the web API should use the same time zone (which is UTC in a container unless configured otherwise). `NextNotificationAt` itself is always UTC.
- `ShouldSendNotification` is `true` once `NextNotificationAt` has elapsed.
- `ShouldPublish` is `true` when `InboxWorkQueueUri` is empty — otherwise the notification is sent directly to that queue instead of being published.
- `SetName`, `SetCronExpression`, and `SetInboxWorkQueueUri` mutate the schedule (re-calculating `NextNotificationAt` when the cron expression changes); `SetNextNotification` advances `NextNotificationAt` using the current cron expression.

`IScheduleRepository` provides `AddAsync`, `FindAsync`, `RemoveAsync`, `SaveAsync`, `SearchAsync` (accepting a fluent `Schedule.Specification` — `AddId(s)`, `WithNameMatch`, `WithNextNotificationAtFromInclusive`, `WithNextNotificationAtToExclusive`), and `AllAsync`/`SetNextNotificationAsync` (used by the `Server` poll loop).

## SQL Server storage

The options are specified in `Shuttle.Hopper.Scheduling.SqlServer.settings.json` when it is loaded as a [plugin](#plugins):

```json
{
  "Options": {
    "ConnectionStringName": "Scheduling",
    "Schema": "scheduling",
    "CommandTimeout": "00:01:00"
  }
}
```

| Option | Default | Description |
|---|---|---|
| `ConnectionString` | | The connection string used by the `SchedulingDbContext`. |
| `ConnectionStringName` | | The name of a connection string in the `ConnectionStrings` section of the application's configuration, which is used when there is no `ConnectionString`. Only available to the plugin. |
| `Schema` | `scheduling` | Default database schema for the scheduling tables. |
| `CommandTimeout` | `00:01:00` | Command timeout applied to the underlying SQL Server provider. |

The application does not start when there is neither a `ConnectionString` nor a `ConnectionStringName`. An application that references the project may bind `SchedulingSqlServerOptions` to the `Shuttle:Hopper:Scheduling:SqlServer` section (`SectionName`), as shown in [Registration](#registration).

### Managing subscriptions

The web API manages the subscriptions in the store that is used by the [server](#subscriptions). The store may be in another database than the schedules, so it is specified in a `Subscription` section, which the server does not require:

```json
{
  "Options": {
    "ConnectionStringName": "Scheduling",
    "Schema": "scheduling",
    "Subscription": {
      "ConnectionStringName": "Subscription",
      "Schema": "dbo"
    }
  }
}
```

| Option | Default | Description |
|---|---|---|
| `ConnectionString` | | The connection string of the subscription store. |
| `ConnectionStringName` | | The name of a connection string of the application, which is used when there is no `ConnectionString`. Only available to the plugin. |
| `Schema` | `dbo` | The schema that contains the `SubscriberMessageType` table, which has to be the same as the `Schema` of `Shuttle.Hopper.SqlServer.Subscription`. |
| `CommandTimeout` | `00:01:00` | The timeout of each command. |

The table belongs to `Shuttle.Hopper.SqlServer.Subscription`, and is created when the server, or a subscriber, starts.

### Migrations

The database is created, or updated, by applying the migrations using the `dotnet-ef` tool:

```bash
dotnet ef database update --project Shuttle.Hopper.Scheduling.SqlServer -- --Shuttle:Hopper:Scheduling:SqlServer:ConnectionString "Server=.;Database=Scheduling;User ID=<user>;Password=<password>;TrustServerCertificate=True"
```

Without this argument the `ConnectionString` is read from the `Shuttle:Hopper:Scheduling:SqlServer` section of the user secrets of the project.

## `Shuttle.Hopper.Scheduling.Server`

The `Server` project hosts a `Scheduler` background service that, every 5 seconds:

1. Loads all schedules via `IScheduleRepository`.
2. For each schedule where `ShouldSendNotification` is `true`, dispatches a `ScheduleNotification`:
   - **Publishes** the notification via `IBus.PublishAsync` when `ShouldPublish` is `true` (no `InboxWorkQueueUri` configured), so any subscribed endpoint receives it.
   - Otherwise **sends** the notification via `IBus.SendAsync` directly to the schedule's `InboxWorkQueueUri`.
3. Advances `NextNotificationAt` using the cron expression and persists it back through `IScheduleRepository.SetNextNotificationAsync`.

A schedule that was missed while the server was not running results in one notification when it starts. Only one instance of the server should be running, since each instance would send its own notifications.

The `CONFIGURATION_FOLDER` environment variable is required, and specifies the folder that contains `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Scheduling": "<connection-string>",
    "Subscription": "<connection-string>"
  }
}
```

The server only sends messages, so it does not require an inbox.

### Transports

Transports are loaded as [plugins](#plugins), so any transport that supports it may be used, and at least one is required.

The server requires a transport for the scheme of every `InboxWorkQueueUri` and subscriber. The host of the URI selects the child key of `Options`; for example, `azuresq://azure/{queue}` uses the following `Shuttle.Hopper.AzureStorageQueues.settings.json`:

```json
{
  "Options": {
    "azure": {
      "ConnectionString": "UseDevelopmentStorage=true"
    }
  }
}
```

### Subscriptions

Published notifications are sent to the subscribers in the [Shuttle.Hopper.SqlServer.Subscription](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.SqlServer.Subscription/README.md) store, which has to be the same store that the subscribers use. It is loaded as a [plugin](#plugins), and configured in `Shuttle.Hopper.SqlServer.Subscription.settings.json`:

```json
{
  "Options": {
    "ConnectionStringName": "Subscription"
  }
}
```

The table is created when the server starts, unless `ConfigureDatabase` is `false`.

A notification that is published while there are no subscribers is not delivered to anyone.

## `Shuttle.Hopper.Scheduling.Messages`

Consumers that need to react to due schedules reference this package for the `ScheduleNotification` (`v1`) message:

```csharp
namespace Shuttle.Hopper.Scheduling.Messages.v1;

public class ScheduleNotification
{
    public string Name { get; set; }
    public string CronExpression { get; set; }
    public DateTimeOffset NextNotificationAt { get; set; }
}
```

Handle it like any other `Shuttle.Hopper` message, e.g. via `IMessageHandler<ScheduleNotification>` or `IContextMessageHandler<ScheduleNotification>`.

## `Shuttle.Hopper.Scheduling.WebApi`

A minimal-API web service, built on the same conventions as `Shuttle.Access.WebApi` / `Shuttle.Recall.WebApi`, for managing schedules directly against `IScheduleRepository` (create, search, look up, edit, remove), and subscriptions directly against `ISubscriptionRepository` (add, search, remove) — no message bus is required to run it. Authorization is delegated to a deployed `Shuttle.Access` (version 13) instance via `Shuttle.Access.AspNetCore` (`AddAccessAuthorization`, `UseAccessAuthorization`, `.RequireSystemPermission()`), following the same pattern as `Shuttle.Recall.WebApi`.

Endpoints (all under `/v1`):

| Method | Route | Permission | Description |
|---|---|---|---|
| `POST` | `/schedules/search` | `view` | Search using a `Schedule.Specification` (`Ids`, `NameMatch`, `NextNotificationAtFromInclusive`, `NextNotificationAtToExclusive`). |
| `GET` | `/schedules/{id}` | `view` | Get a single schedule by id. |
| `POST` | `/schedules` | `manage` | Register a new schedule (`RegisterSchedule`). |
| `DELETE` | `/schedules/{id}` | `manage` | Remove a schedule. |
| `PATCH` | `/schedules/{id}/name` | `manage` | Set the schedule's name (`SetName`). |
| `PATCH` | `/schedules/{id}/cron-expression` | `manage` | Set the schedule's cron expression, recalculating `NextNotificationAt` (`SetCronExpression`). |
| `PATCH` | `/schedules/{id}/inbox-work-queue-uri` | `manage` | Set (or clear) the schedule's `InboxWorkQueueUri` (`SetInboxWorkQueueUri`). |
| `POST` | `/subscriptions/search` | `view` | Search using a `Subscription.Specification` (`MessageTypeMatch`, `InboxWorkQueueUriMatch`). |
| `POST` | `/subscriptions` | `manage` | Add a subscription (`RegisterSubscription`); nothing happens when it already exists. |
| `DELETE` | `/subscriptions?messageType={messageType}&inboxWorkQueueUri={uri}` | `manage` | Remove a subscription; nothing happens when it does not exist. Both values are required, and have to be URL-encoded. |

The `MessageType` is the full name of the type, e.g. `Shuttle.Hopper.Scheduling.Messages.v1.ScheduleNotification`, and the `InboxWorkQueueUri` has to be an absolute URI. Neither may be longer than 250 characters.

The store may be shared with other applications, and the endpoints are not limited to the subscriptions to `ScheduleNotification`. A subscriber that starts with `SubscriptionMode.Standard` adds its subscription again after it has been removed. Changes take effect with the next message that is published, unless the publisher has a `CacheTimeout` in its Hopper `Subscription` options, in which case the cached subscriptions have to expire first.

The `schedules` endpoints use the `scheduling://schedules` permissions, and the `subscriptions` endpoints the `scheduling://subscriptions` permissions. These have to be registered in `Shuttle.Access`, and assigned to a role in the system tenant since schedules and subscriptions do not belong to a tenant:

| Permission | Description |
|---|---|
| `scheduling://schedules/view` | Search for, and look up, schedules. |
| `scheduling://schedules/manage` | Register, edit, and remove schedules. |
| `scheduling://subscriptions/view` | Search for subscriptions. |
| `scheduling://subscriptions/manage` | Add and remove subscriptions. |
| `scheduling://*` | All of the above. |

To register them, upload [`permissions.json`](permissions.json) on the permissions page of `Shuttle.Portal` while working in the system tenant.  Permissions that have already been registered are left unchanged.

A user that manages schedules in `Shuttle.Portal` requires both `view` and `manage`.

Plus a `GET /v1/server/configuration` endpoint reporting the assembly version.

It requires a `CONFIGURATION_FOLDER` environment variable pointing at a directory containing its `appsettings.json`, with `ConnectionStrings:Scheduling`, `ConnectionStrings:Subscription`, `Shuttle:Access:Authorization:BaseAddress` (the `Shuttle.Access` deployment used to resolve sessions) configured, as well as the `Shuttle.Hopper.Scheduling.SqlServer` [plugin](#plugins). API documentation is served via Scalar at `/scalar/v1`.

## Docker images

| Image | Contents |
|---|---|
| `shuttle/scheduling-server` | `Shuttle.Hopper.Scheduling.Server`. |
| `shuttle/scheduling-webapi` | `Shuttle.Hopper.Scheduling.WebApi`. |
| `shuttle/scheduling-plugin-sqlserver` | The `Shuttle.Hopper.Scheduling.SqlServer` plugin, which both of the above require. |
| `shuttle/scheduling-sqlserver-linux` | Sql Server with a `Scheduling` database, for demonstration purposes only. |

The images of the server and the web API do not contain any settings, nor any [plugins](#plugins). Mount a folder that contains `appsettings.json` and the settings file of each plugin, and specify it using `CONFIGURATION_FOLDER`.

### Adding the plugins

Each plugin is available as an image that contains only its binaries. The tag of `shuttle/scheduling-plugin-sqlserver` should be that of the server and the web API.

Only the server requires the subscription store, `shuttle/hopper-subscription-sqlserver`, and a transport, such as `shuttle/hopper-transport-azurestoragequeues`; see [Plugins](https://github.com/Shuttle/Shuttle.Hopper/blob/master/README.md#plugins) for all of them. The tag of these is the version of `Shuttle.Hopper`, and has to have the same major version as that used by Shuttle.Hopper.Scheduling, which is `24` for Shuttle.Hopper.Scheduling `1.0.0`.

#### Docker

Copy the plugins to a volume:

```powershell
docker run --rm -v scheduling-plugins:/target shuttle/scheduling-plugin-sqlserver:{version}
```

```powershell
docker run --rm -v scheduling-plugins:/target shuttle/hopper-subscription-sqlserver:24.0.0-rc.1
```

```powershell
docker run --rm -v scheduling-plugins:/target shuttle/hopper-transport-azurestoragequeues:24.0.0-rc.1
```

Then specify the volume, and the folder that contains `appsettings.json` and the settings files, for the server:

```powershell
docker run -d --name scheduling-server -e "CONFIGURATION_FOLDER=/configuration" -e "PLUGINS_FOLDER=/plugins" -v "scheduling-plugins:/plugins:ro" -v "{server-folder}:/configuration:ro" shuttle/scheduling-server:{version}
```

The web API uses the same volume, with its own folder that only contains `appsettings.json` and `Shuttle.Hopper.Scheduling.SqlServer.settings.json`:

```powershell
docker run -d --name scheduling-webapi -p 8080:8080 -e "CONFIGURATION_FOLDER=/configuration" -e "PLUGINS_FOLDER=/plugins" -v "scheduling-plugins:/plugins:ro" -v "{webapi-folder}:/configuration:ro" shuttle/scheduling-webapi:{version}
```

More than one transport may be copied to the same volume. Run the image of a plugin again, and restart the containers, to use another version of it.

#### Azure Container Apps

An init container for each plugin copies it to a volume that only exists for the replica, and the settings files are mounted from secrets:

```bicep
template: {
  initContainers: [
    {
      name: 'storage'
      image: storageImage
      volumeMounts: [
        { volumeName: 'plugins', mountPath: '/target' }
      ]
    }
    {
      name: 'subscription'
      image: subscriptionImage
      volumeMounts: [
        { volumeName: 'plugins', mountPath: '/target' }
      ]
    }
    {
      name: 'transport'
      image: transportImage
      volumeMounts: [
        { volumeName: 'plugins', mountPath: '/target' }
      ]
    }
  ]
  containers: [
    {
      name: 'scheduling-server'
      image: schedulingServerImage
      env: [
        { name: 'CONFIGURATION_FOLDER', value: '/configuration' }
        { name: 'PLUGINS_FOLDER', value: '/plugins' }
      ]
      volumeMounts: [
        { volumeName: 'plugins', mountPath: '/plugins' }
        { volumeName: 'configuration', mountPath: '/configuration' }
      ]
    }
  ]
  volumes: [
    { name: 'plugins', storageType: 'EmptyDir' }
    {
      name: 'configuration'
      storageType: 'Secret'
      secrets: [
        { secretRef: 'appsettings', path: 'appsettings.json' }
        { secretRef: 'storage-settings', path: 'Shuttle.Hopper.Scheduling.SqlServer.settings.json' }
        { secretRef: 'subscription-settings', path: 'Shuttle.Hopper.SqlServer.Subscription.settings.json' }
        { secretRef: 'transport-settings', path: 'Shuttle.Hopper.AzureStorageQueues.settings.json' }
      ]
    }
  ]
}
```

The web API only requires the `storage` init container and its settings.

#### Custom image

The plugins may also be included in an image that is based on that of the server, in which case `PLUGINS_FOLDER` is not required:

```dockerfile
FROM shuttle/scheduling-server:{version}

COPY --from=shuttle/scheduling-plugin-sqlserver:{version} /plugins/ /opt/shuttle.hopper.scheduling.server/plugins/
COPY --from=shuttle/hopper-subscription-sqlserver:24.0.0-rc.1 /plugins/ /opt/shuttle.hopper.scheduling.server/plugins/
COPY --from=shuttle/hopper-transport-azurestoragequeues:24.0.0-rc.1 /plugins/ /opt/shuttle.hopper.scheduling.server/plugins/
```

The folder for the web API is `/opt/shuttle.hopper.scheduling.webapi/plugins/`.

#### Other transports

A transport that does not have an image is downloaded using the [`get-plugin.ps1`](.package/get-plugin.ps1) script, which requires PowerShell, the .NET SDK and access to the NuGet sources. The folder that it creates may be mounted, or copied to a custom image:

```powershell
./.package/get-plugin.ps1 -Package {package} -Version {version} -Runtime linux-x64
```

### Building the images

The following requires Docker, PowerShell and the .NET SDK. It creates the images, tagged with both the version and `latest`, as well as the migration bundles for Linux and Windows in `.package/deployment`:

```powershell
dotnet msbuild .package/package.msbuild -p:Version={version}
```

The images are pushed using `.package/docker-push.ps1`, which only pushes the `latest` tag for a stable version.

## `Shuttle.Hopper.Scheduling.WebApi.Contracts`

The `v1` request/response DTOs (`Schedule`, `Schedule.Specification`, `RegisterSchedule`, `SetName`, `SetCronExpression`, `SetInboxWorkQueueUri`, `Subscription`, `Subscription.Specification`, `RegisterSubscription`) used by `Shuttle.Hopper.Scheduling.WebApi`, published as a standalone package so clients can depend on the contracts without pulling in the web host.
