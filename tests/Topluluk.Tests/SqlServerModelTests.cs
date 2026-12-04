using Microsoft.EntityFrameworkCore;
using Topluluk.DataAccess;

namespace Topluluk.Tests;

/// <summary>Üretim veritabanı (SQL Server) şemasının kısıtları içerdiğini bağlantı açmadan doğrular.</summary>
public class SqlServerModelTests
{
    [Fact]
    public void CreateScript_ContainsFilteredIndexesCheckConstraintsAndRowVersion()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=.;Database=ScriptOnly;Trusted_Connection=True").Options);

        var script = db.Database.GenerateCreateScript();

        Assert.Contains("[RowVersion] rowversion NULL", script);
        Assert.Contains("[Status] nvarchar(20) NOT NULL", script);
        Assert.Contains("[RejectionReason] nvarchar(500) NULL", script);
        Assert.Contains("[AppliedAt] datetime2 NOT NULL", script);
        Assert.Contains("[UX_MembershipApplications_SinglePending]", script);
        Assert.Contains("WHERE [Status] = 'Beklemede'", script);
        Assert.Contains("[UX_Memberships_SingleActive]", script);
        Assert.Contains("WHERE [Status] = 'Aktif'", script);
        Assert.Contains("[Status] = N'Onaylandı'", script);
        Assert.Contains("N'İptal Edildi'", script);
        Assert.DoesNotContain("ON DELETE CASCADE", script.Split("CREATE TABLE [MembershipApplications]")[1].Split("GO")[0]);
    }
}
