using LogisticsDashboard.Application.AI.Queries.AskAnalytics;
using LogisticsDashboard.Application.AI.Services;
using LogisticsDashboard.Application.Common.Interfaces;
using LogisticsDashboard.Infrastructure.AI.Plugins;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Text.Json;

namespace LogisticsDashboard.Infrastructure.AI;

public sealed class OpenAIOrchestrator(
    Kernel kernel,
    ILogisticsDbContext _db) : IOpenAIOrchestrator
{
    private const string SystemPrompt = """
        You are a logistics analytics assistant with access to a database of approximately 400 orders from 2025.
        Always call a tool before answering — never generate data from memory.
        Use the analytics_query tool for dashboard queries, KPI calculations and breakdowns.
        Use the forecast tool to predict future demand using linear regression.
        After receiving tool results, provide a clear, concise answer.
        If a chart would help visualize the answer, append this JSON on its own line at the very end of your response:
        {"chart_suggestion":"<chart_type>"}
        where chart_type is one of: revenue_by_region, orders_by_carrier, revenue_by_month, status_breakdown, revenue_by_category
        """;

    public async Task<AiAnswerDto> AskAsync(string question, CancellationToken cancellationToken = default)
    {
        var executor = new AnalyticsToolExecutor(_db);
        kernel.ImportPluginFromObject(new LogisticsPlugin(executor), "Logistics");

        var chatService = kernel.GetRequiredService<IChatCompletionService>();

        var history = new ChatHistory(SystemPrompt);
        history.AddUserMessage(question);

        var settings = new OpenAIPromptExecutionSettings
        {
            ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions
        };

        var response = await chatService.GetChatMessageContentAsync(
            history, settings, kernel, cancellationToken);

        var answerText = response.Content ?? string.Empty;

        string? chartSuggestion = null;
        var lines = answerText.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var lastLine = lines.LastOrDefault()?.Trim();
        if (lastLine != null && lastLine.StartsWith("{\"chart_suggestion\"", StringComparison.Ordinal))
        {
            try
            {
                using var doc = JsonDocument.Parse(lastLine);
                if (doc.RootElement.TryGetProperty("chart_suggestion", out var cs))
                    chartSuggestion = cs.GetString();
                answerText = string.Join('\n', lines[..^1]).Trim();
            }
            catch (JsonException) { }
        }

        return new AiAnswerDto(answerText, null, chartSuggestion);
    }
}
