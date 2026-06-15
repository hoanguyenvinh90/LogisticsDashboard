using LogisticsDashboard.API.Models;
using LogisticsDashboard.Application.AI.Queries.AskAnalytics;
using MediatR;

namespace LogisticsDashboard.API.Endpoints;

public static class AiEndpoints
{
    public static void MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ai").WithTags("AI");

        group.MapPost("/ask", async (AskRequest req, IMediator mediator, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Question))
                return Results.BadRequest(new { code = "VALIDATION_ERROR", message = "Question is required" });

            var result = await mediator.Send(new AskAnalyticsQuery(req.Question), ct);
            return Results.Ok(result);
        });
    }
}
