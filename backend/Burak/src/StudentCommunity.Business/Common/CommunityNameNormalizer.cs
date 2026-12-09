using System.Globalization;

namespace StudentCommunity.Business.Common;

public static class CommunityNameNormalizer
{
    private static readonly CultureInfo TurkishCulture = new("tr-TR");

    public static string Normalize(string name) => name.Trim().ToUpper(TurkishCulture);
}
