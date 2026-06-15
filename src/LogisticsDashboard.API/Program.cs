using LogisticsDashboard.API.Endpoints;
using LogisticsDashboard.Application;
using LogisticsDashboard.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

var allowedOrigin = builder.Configuration["CORS_ORIGIN"];
builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(policy =>
    {
        if (allowedOrigin is not null)
            policy.WithOrigins(allowedOrigin);
        else
            policy.SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Host == "localhost");

        policy.AllowAnyHeader().AllowAnyMethod();
    }));

var app = builder.Build();

app.UseCors();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapAnalyticsEndpoints();
app.MapAiEndpoints();

app.Run();
