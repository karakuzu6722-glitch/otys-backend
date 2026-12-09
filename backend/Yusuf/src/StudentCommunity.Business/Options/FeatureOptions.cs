namespace StudentCommunity.Business.Options;

public sealed class FeatureOptions
{
    public const string SectionName = "Features";

    public bool EventApprovalEnabled { get; set; }
    public bool ApplicationLimitEnabled { get; set; }
    public int ApplicationLimitInitialValue { get; set; } = 3;
}
