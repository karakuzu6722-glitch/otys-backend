namespace StudentCommunity.Entities.Enums;

public enum AccountStatus
{
    Active,
    Passive
}

public enum CommunityStatus
{
    Active,
    Passive
}

public enum ApplicationStatus
{
    Pending,
    Approved,
    Rejected
}

public enum MembershipStatus
{
    Active,
    Passive,
    Cancelled
}

public enum AssignmentStatus
{
    Active,
    Passive
}

public enum EventStatus
{
    PendingApproval,
    Published,
    Rejected,
    Completed,
    Cancelled
}

public enum AuditActionType
{
    CommunityCreated,
    CommunityUpdated,
    CommunityPassivated,
    CommunityActivated,
    PresidentAssigned,
    PresidentRemoved,
    ApplicationApproved,
    ApplicationRejected,
    EventCreated,
    EventApproved,
    EventRejected,
    EventResubmitted,
    EventCorrected,
    EventCancelled,
    EventResultRecorded,
    MembershipCancelled,
    ManagementTeamMemberAdded,
    ManagementTeamMemberRemoved,
    ApplicationLimitChanged,
    AnnouncementCreated,
    AcademicTermFallback
}
