namespace StudentCommunity.WebAPI.Tests.Infrastructure;

public sealed class ApprovalEnabledApiFactory : ApiFactory
{
    protected override bool EventApprovalEnabled => true;
}
