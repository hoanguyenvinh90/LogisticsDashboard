using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Infrastructure.AI;
using LogisticsDashboard.Infrastructure.AI.Options;
using LogisticsDashboard.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.SemanticKernel;

namespace LogisticsDashboard.Infrastructure;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<OpenAIOptions>()
            .Bind(configuration.GetRequiredSection("OpenAI"))
            .ValidateOnStart();

        var openAIOptions = configuration
            .GetRequiredSection("OpenAI")
            .Get<OpenAIOptions>()!;

        services.AddKernel()
        .AddAzureOpenAIChatCompletion(openAIOptions.Model, openAIOptions.Endpoint, openAIOptions.ApiKey);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<LogisticsDbContext>(opts =>
            opts.UseNpgsql(connectionString));
        services.TryAddScoped<ILogisticsDbContext>(sp =>
            sp.GetRequiredService<LogisticsDbContext>());

        services.TryAddScoped<IOpenAIOrchestrator, OpenAIOrchestrator>();
    }
}
