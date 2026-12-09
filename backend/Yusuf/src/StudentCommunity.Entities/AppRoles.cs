namespace StudentCommunity.Entities;

public static class AppRoles
{
    public const string Student = "Ogrenci";
    public const string CommunityPresident = "ToplulukBaskani";
    public const string SuperAdmin = "SuperAdmin";

    public static readonly string[] All = [Student, CommunityPresident, SuperAdmin];
}
