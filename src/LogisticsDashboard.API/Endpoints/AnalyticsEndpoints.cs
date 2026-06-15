using LogisticsDashboard.Application.Analytics.Queries.GetChartData;
using LogisticsDashboard.Application.Analytics.Queries.GetForecast;
using LogisticsDashboard.Application.Analytics.Queries.GetKpiSummary;
using MediatR;

namespace LogisticsDashboard.API.Endpoints;

public static class AnalyticsEndpoints
{
    public static void MapAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").WithTags("Analytics");

        group.MapGet("/kpi", async (IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetKpiSummaryQuery(), ct);
            return Results.Ok(result);
        });

        group.MapGet("/charts/{type}", async (string type, IMediator mediator, CancellationToken ct) =>
        {
            try
            {
                var result = await mediator.Send(new GetChartDataQuery(type), ct);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { code = "VALIDATION_ERROR", message = ex.Message });
            }
        });

        group.MapGet("/forecast", async (string metric, int periods, IMediator mediator, CancellationToken ct) =>
        {
            if (periods < 1 || periods > 12)
                return Results.BadRequest(new { code = "VALIDATION_ERROR", message = "periods must be between 1 and 12" });

            var result = await mediator.Send(new GetForecastQuery(metric, periods), ct);
            return Results.Ok(result);
        });
    }
}
