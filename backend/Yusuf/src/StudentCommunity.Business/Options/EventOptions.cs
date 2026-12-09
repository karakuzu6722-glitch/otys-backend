namespace StudentCommunity.Business.Options;

public sealed class EventOptions
{
    public const string SectionName = "Events";

    public bool BackgroundCompletionEnabled { get; set; } = true;
    public int CompletionIntervalSeconds { get; set; } = 60;
}
