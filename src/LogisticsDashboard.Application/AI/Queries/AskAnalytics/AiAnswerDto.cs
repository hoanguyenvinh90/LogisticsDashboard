namespace LogisticsDashboard.Application.AI.Queries.AskAnalytics;

public sealed record AiAnswerDto(
    string Answer,
    string? Thinking,
    string? ChartSuggestion
);
