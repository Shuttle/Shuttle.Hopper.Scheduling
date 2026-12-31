# Shuttle.Hopper.Scheduling

`Shuttle.Hopper.Scheduling` is a cron-based scheduling service built on top of the [`Shuttle.Hopper`](https://github.com/Shuttle/Shuttle.Hopper) message bus. Schedules are persisted, evaluated against a cron expression, and — when due — dispatched as `ScheduleNotification` messages over the bus for interested endpoints to consume.

## Solution layout

| Project | Description |
|---|---|
| `Shuttle.Hopper.Scheduling` | Core abstractions: the `Schedule` model, `IScheduleRepository`, and the `AddScheduling()` registration extension. |
| `Shuttle.Hopper.Scheduling.SqlServer` | Entity Framework Core / SQL Server implementation of `IScheduleRepository`, including migrations. |
| `Shuttle.Hopper.Scheduling.Messages` | The `ScheduleNotification` message contract, referenced by projects that consume schedule notifications. |
| `Shuttle.Hopper.Scheduling.Server` | A worker service host that polls due schedules and publishes/sends `ScheduleNotification` messages via `Shuttle.Hopper`. |
| `Shuttle.Hopper.Scheduling.WebApi` | A minimal-API web service for managing schedules (create, search, update, remove). |
| `Shuttle.Hopper.Scheduling.WebApi.Contracts` | The `v1` request/response DTOs used by `Shuttle.Hopper.Scheduling.WebApi`. |

## Packages

Consumers reference `Shuttle.Hopper.Scheduling.Messages` to receive notifications, and clients of the web API may reference `Shuttle.Hopper.Scheduling.WebApi.Contracts`:

```bash
dotnet add package Shuttle.Hopper.Scheduling.Messages
dotnet add package Shuttle.Hopper.Scheduling.WebApi.Contracts
```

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

`AddScheduling()` returns a `SchedulingBuilder` exposing the underlying `IServiceCollection`, and `UseSqlServer()` registers `IScheduleRepository`, `SchedulingDbContext`, and the options validator needed to run against SQL Server.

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

`Shuttle.Hopper.Scheduling.SqlServer` binds `SchedulingSqlServerOptions` from configuration:

```json
{
  "Shuttle": {
    "Hopper": {
      "Scheduling": {
        "SqlServer": {
          "Schema": "scheduling",
          "CommandTimeout": "00:01:00"
        }
      }
    }
  }
}
```

| Property | Default | Description |
|---|---|---|
| `ConnectionString` | | The connection string used by the `SchedulingDbContext`. The server and the web API set it to the connection string named `Scheduling`. |
| `Schema` | `scheduling` | Default database schema for the scheduling tables. |
| `CommandTimeout` | `00:01:00` | Command timeout applied to the underlying SQL Server provider. |

`SectionName` (`Shuttle:Hopper:Scheduling:SqlServer`) identifies the configuration section above.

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

The server does not reference any Hopper transport. Transports are loaded when it starts, using [Shuttle.Hopper.Plugins](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.Plugins/README.md), so any transport that supports it may be used. Each transport requires its binaries and a settings file, whose names are case-sensitive on Linux:

| Location | Contents |
|---|---|
| `{TRANSPORTS_FOLDER}/{transport}` | The binaries of the transport. The `TRANSPORTS_FOLDER` environment variable is optional and defaults to the `transports` folder of the application. |
| `{CONFIGURATION_FOLDER}/Shuttle.Hopper.{transport}.settings.json` | The settings of the transport, next to `appsettings.json`. A transport is only loaded when this file exists, and at least one is required. |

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

Published notifications are sent to the subscribers in the [Shuttle.Hopper.SqlServer.Subscription](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.SqlServer.Subscription/README.md) store, which has to be the same store that the subscribers use. It is configured in the `Shuttle:Hopper:SqlServer:Subscription` section, and uses the connection string named `Subscription` when no `ConnectionString` is specified; the server does not start when neither is available. The table is created when the server starts, unless `ConfigureDatabase` is `false`.

A notification that is published while there are no subscribers is not delivered to anyone.

### Development

The launch profile uses the `transports` folder in the root of the repository, which is not under source control. The Azure Storage Queues transport is active by default, and has to be downloaded before the server is run, and again when its version changes:

```powershell
./.package/get-transport.ps1 -Package Shuttle.Hopper.AzureStorageQueues -Version 24.0.0-rc.1
```

The `Scheduling` connection string is specified in the user secrets of the server and the web API, and the `Subscription` connection string in those of the server.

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

A minimal-API web service, built on the same conventions as `Shuttle.Access.WebApi` / `Shuttle.Recall.WebApi`, for managing schedules directly against `IScheduleRepository` (create, search, look up, edit, remove — no message bus is required to run it). Authorization is delegated to a deployed `Shuttle.Access` (version 13) instance via `Shuttle.Access.AspNetCore` (`AddAccessAuthorization`, `UseAccessAuthorization`, `.RequireSystemPermission()`), following the same pattern as `Shuttle.Recall.WebApi`.

Endpoints (all under `/v1`, tagged `Schedules`):

| Method | Route | Permission | Description |
|---|---|---|---|
| `POST` | `/schedules/search` | `view` | Search using a `Schedule.Specification` (`Ids`, `NameMatch`, `NextNotificationAtFromInclusive`, `NextNotificationAtToExclusive`). |
| `GET` | `/schedules/{id}` | `view` | Get a single schedule by id. |
| `POST` | `/schedules` | `manage` | Register a new schedule (`RegisterSchedule`). |
| `DELETE` | `/schedules/{id}` | `manage` | Remove a schedule. |
| `PATCH` | `/schedules/{id}/name` | `manage` | Set the schedule's name (`SetName`). |
| `PATCH` | `/schedules/{id}/cron-expression` | `manage` | Set the schedule's cron expression, recalculating `NextNotificationAt` (`SetCronExpression`). |
| `PATCH` | `/schedules/{id}/inbox-work-queue-uri` | `manage` | Set (or clear) the schedule's `InboxWorkQueueUri` (`SetInboxWorkQueueUri`). |

The permissions have to be registered in `Shuttle.Access`, and assigned to a role in the system tenant since schedules do not belong to a tenant:

| Permission | Description |
|---|---|
| `scheduling://schedules/view` | Search for, and look up, schedules. |
| `scheduling://schedules/manage` | Register, edit, and remove schedules. |
| `scheduling://*` | All of the above. |

To register them, upload [`permissions.json`](permissions.json) on the permissions page of `Shuttle.Portal` while working in the system tenant.  Permissions that have already been registered are left unchanged.

A user that manages schedules in `Shuttle.Portal` requires both `view` and `manage`.

Plus a `GET /v1/server/configuration` endpoint reporting the assembly version.

It requires a `CONFIGURATION_FOLDER` environment variable pointing at a directory containing its `appsettings.json`, with `ConnectionStrings:Scheduling`, `Shuttle:Access:Authorization:BaseAddress` (the `Shuttle.Access` deployment used to resolve sessions), and `Shuttle:Hopper:Scheduling:SqlServer` sections configured. API documentation is served via Scalar at `/scalar/v1`.

## Docker images

| Image | Contents |
|---|---|
| `shuttle/scheduling-server` | `Shuttle.Hopper.Scheduling.Server`. |
| `shuttle/scheduling-webapi` | `Shuttle.Hopper.Scheduling.WebApi`. |
| `shuttle/scheduling-sqlserver-linux` | Sql Server with a `Scheduling` database, for demonstration purposes only. |

The images do not contain any settings, nor any transport. Mount a folder that contains `appsettings.json`, and for the server also the settings file of each transport, and specify it using `CONFIGURATION_FOLDER`.

### Adding a transport

Only the server requires a transport, since the web API does not send messages. Each transport is available as an image that contains only its binaries, such as `shuttle/hopper-transport-azurestoragequeues`; see [Transport images](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.Plugins/README.md#transport-images) for all of them. The tag is the version of `Shuttle.Hopper`, and has to have the same major version as that used by Shuttle.Hopper.Scheduling, which is `24` for Shuttle.Hopper.Scheduling `1.0.0`.

#### Docker

Copy the transport to a volume:

```powershell
docker run --rm -v scheduling-transports:/transports shuttle/hopper-transport-azurestoragequeues:24.0.0-rc.1
```

Then specify the volume, and the settings file of the transport, for the server:

```powershell
docker run -d --name scheduling-server -e "CONFIGURATION_FOLDER=/configuration" -e "TRANSPORTS_FOLDER=/transports" -v "scheduling-transports:/transports:ro" -v "{folder}/server-appsettings.json:/configuration/appsettings.json:ro" -v "{folder}/Shuttle.Hopper.AzureStorageQueues.settings.json:/configuration/Shuttle.Hopper.AzureStorageQueues.settings.json:ro" shuttle/scheduling-server:{version}
```

More than one transport may be copied to the same volume. Run the transport image again, and restart the container, to use another version of the transport.

#### Azure Container Apps

An init container copies the transport to a volume that only exists for the replica, and the settings files are mounted from secrets:

```bicep
template: {
  initContainers: [
    {
      name: 'transport'
      image: transportImage
      volumeMounts: [
        { volumeName: 'transports', mountPath: '/transports' }
      ]
    }
  ]
  containers: [
    {
      name: 'scheduling-server'
      image: schedulingServerImage
      env: [
        { name: 'CONFIGURATION_FOLDER', value: '/configuration' }
        { name: 'TRANSPORTS_FOLDER', value: '/transports' }
      ]
      volumeMounts: [
        { volumeName: 'transports', mountPath: '/transports' }
        { volumeName: 'configuration', mountPath: '/configuration' }
      ]
    }
  ]
  volumes: [
    { name: 'transports', storageType: 'EmptyDir' }
    {
      name: 'configuration'
      storageType: 'Secret'
      secrets: [
        { secretRef: 'appsettings', path: 'appsettings.json' }
        { secretRef: 'transport-settings', path: 'Shuttle.Hopper.AzureStorageQueues.settings.json' }
      ]
    }
  ]
}
```

#### Custom image

The transport may also be included in an image that is based on that of the server, in which case `TRANSPORTS_FOLDER` is not required:

```dockerfile
FROM shuttle/scheduling-server:{version}

COPY --from=shuttle/hopper-transport-azurestoragequeues:24.0.0-rc.1 /plugins/ /opt/shuttle.hopper.scheduling.server/transports/
```

#### Other transports

A transport that does not have an image is downloaded using the [`get-transport.ps1`](.package/get-transport.ps1) script, which requires PowerShell, the .NET SDK and access to the NuGet sources. The folder that it creates may be mounted, or copied to a custom image:

```powershell
./.package/get-transport.ps1 -Package {package} -Version {version} -Runtime linux-x64
```

### Building the images

The following requires Docker, PowerShell and the .NET SDK. It creates the images, tagged with both the version and `latest`, as well as the migration bundles for Linux and Windows in `.package/deployment`:

```powershell
dotnet msbuild .package/package.msbuild -p:Version={version}
```

The images are pushed using `.package/docker-push.ps1`, which only pushes the `latest` tag for a stable version.

## `Shuttle.Hopper.Scheduling.WebApi.Contracts`

The `v1` request/response DTOs (`Schedule`, `Schedule.Specification`, `RegisterSchedule`, `SetName`, `SetCronExpression`, `SetInboxWorkQueueUri`) used by `Shuttle.Hopper.Scheduling.WebApi`, published as a standalone package so clients can depend on the contracts without pulling in the web host.
