namespace ExpenseTracker.Infrastructure.Reading;

/// <summary>Settings for the Claude bill reader, bound from the Claude section.</summary>
public sealed class ClaudeOptions
{
    public const string Section = "Claude";

    public string? ApiKey { get; set; }
    /// <summary>Read bills with the Claude Code CLI instead of the API. Only works in Development.</summary>
    public bool UseCli { get; set; }
    public string? CliPath { get; set; }
    public int CliTimeoutSeconds { get; set; } = 180;
    public string Model { get; set; } = "claude-opus-5-5";
    public int MaxTokens { get; set; } = 16000;

    /// <summary>How many bills each organization may scan in a day.</summary>
    public int DailyScans { get; set; } = 30;
}
