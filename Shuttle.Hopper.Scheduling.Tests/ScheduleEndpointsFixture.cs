using Asp.Versioning;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shuttle.Access.AspNetCore;
using Shuttle.Hopper.Scheduling.WebApi;

namespace Shuttle.Hopper.Scheduling.Tests;

[TestFixture]
public class ScheduleEndpointsFixture
{
    [Test]
    public async Task Should_require_a_system_permission_for_every_endpoint_async()
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.Services.AddApiVersioning(options => options.ApiVersionReader = new UrlSegmentApiVersionReader());

        await using var app = builder.Build();

        app.MapScheduleEndpoints(app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build());

        var permissions = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(
                endpoint => $"{endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {endpoint.RoutePattern.RawText!.Replace("/v{version:apiVersion}", string.Empty)}",
                endpoint => endpoint.Metadata.GetMetadata<AccessSystemPermissionRequirement>()?.Permissions.Single());

        Assert.That(permissions, Is.EquivalentTo(new Dictionary<string, string?>
        {
            ["POST /schedules/search"] = "scheduling://schedules/view",
            ["GET /schedules/{id:Guid}"] = "scheduling://schedules/view",
            ["POST /schedules"] = "scheduling://schedules/manage",
            ["DELETE /schedules/{id:Guid}"] = "scheduling://schedules/manage",
            ["PATCH /schedules/{id:Guid}/name"] = "scheduling://schedules/manage",
            ["PATCH /schedules/{id:Guid}/cron-expression"] = "scheduling://schedules/manage",
            ["PATCH /schedules/{id:Guid}/inbox-work-queue-uri"] = "scheduling://schedules/manage"
        }));
    }
}
