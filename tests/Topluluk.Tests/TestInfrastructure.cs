using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Topluluk.Business.Abstractions;
using Topluluk.Business.Common;
using Topluluk.Business.Services;
using Topluluk.DataAccess;
using Topluluk.Entities.Membership;
using Topluluk.Entities.Shared;

namespace Topluluk.Tests;

/// <summary>Örnek veri kimlikleri.</summary>
public static class Ids
{
    public const int StudentEce = 1, StudentMehmet = 2, PresidentA = 3, PresidentB = 4, Admin = 5;
    public const int CommunityA = 1, CommunityB = 2, PassiveC = 3, ChairlessD = 4;
    public const int CurrentTerm = 1, OlderTerm = 2;
}

/// <summary>
/// SQLite in-memory veritabanı: filtreli benzersiz indeksler, check constraint'ler ve transaction'lar gerçekten uygulanır.
/// Bağlantı açık kaldığı sürece veritabanı yaşar; aynı bağlantıyla açılan bağlamlar aynı veriyi görür.
/// </summary>
public sealed class TestDb : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    public SqliteConnection Connection { get; } = new("DataSource=:memory:");

    public TestDb()
    {
        Connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
        Seed(db);
    }

    public AppDbContext NewContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Connection).AddInterceptors(interceptors).Options);

    public void Dispose() => Connection.Dispose();

    private static void Seed(AppDbContext db)
    {
        var faculty = new Faculty { Id = 1, Name = "Mühendislik Fakültesi" };
        var dept = new Department { Id = 1, Name = "Bilgisayar Mühendisliği", Faculty = faculty };
        db.Users.AddRange(
            new AppUser { Id = Ids.StudentEce, FullName = "Ece Yılmaz", StudentNumber = "4567890123", Department = dept },
            new AppUser { Id = Ids.StudentMehmet, FullName = "Mehmet Kaya", StudentNumber = "1234567890", DepartmentId = 1 },
            new AppUser { Id = Ids.PresidentA, FullName = "Ayşe Demir", StudentNumber = "1111111111", DepartmentId = 1 },
            new AppUser { Id = Ids.PresidentB, FullName = "Can Öz", StudentNumber = "2222222222", DepartmentId = 1 },
            new AppUser { Id = Ids.Admin, FullName = "Süper Admin" });
        db.Communities.AddRange(
            new Community { Id = Ids.CommunityA, Name = "Robotik Topluluğu" },
            new Community { Id = Ids.CommunityB, Name = "Satranç Topluluğu" },
            new Community { Id = Ids.PassiveC, Name = "Fotoğraf Topluluğu", Status = CommunityStatus.Passive },
            new Community { Id = Ids.ChairlessD, Name = "Tiyatro Topluluğu" });
        db.PresidentAssignments.AddRange(
            new PresidentAssignment { UserId = Ids.PresidentA, CommunityId = Ids.CommunityA, StartDate = new(2026, 9, 1) },
            new PresidentAssignment { UserId = Ids.PresidentB, CommunityId = Ids.CommunityB, StartDate = new(2026, 9, 1) });
        db.AcademicTerms.AddRange(
            new AcademicTerm { Id = Ids.CurrentTerm, Name = "2026-2027 Güz", StartDate = new(2026, 9, 15), EndDate = new(2027, 1, 31) },
            new AcademicTerm { Id = Ids.OlderTerm, Name = "2025-2026 Bahar", StartDate = new(2026, 2, 10), EndDate = new(2026, 6, 30) });
        // Başkan Ayşe, A'nın aktif üyesi (başkan atamasıyla; bağlı başvuru yok).
        db.Memberships.Add(new CommunityMembership
        {
            UserId = Ids.PresidentA, CommunityId = Ids.CommunityA, AcademicTermId = Ids.CurrentTerm,
            StartDate = new(2026, 9, 1), Status = MembershipStatus.Active,
        });
        db.SaveChanges();
    }
}

public sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class FakeCurrentUser(int? userId, params string[] roles) : ICurrentUser
{
    public int? UserId { get; } = userId;
    public bool IsInRole(string role) => roles.Contains(role);
}

/// <summary>Gerçek servisler + geçici guard/logger ile bir kullanıcı adına servis kurar.</summary>
public sealed class Actor
{
    public AppDbContext Db { get; }
    public ApplicationService Applications { get; }
    public MembershipService Memberships { get; }

    public Actor(AppDbContext db, FixedTime time, int userId, params string[] roles)
    {
        Db = db;
        var user = new FakeCurrentUser(userId, roles);
        var guard = new TemporaryCommunityAccessGuard(db, user);
        var audit = new TemporaryAuditLogger(db, time);
        Memberships = new MembershipService(db, user, guard, audit);
        Applications = new ApplicationService(db, user, guard, audit, new NoApplicationLimitPolicy(), Memberships, time);
    }

    public static string[] Student => [Roles.Student];
    public static string[] President => [Roles.Student, Roles.President]; // başkan Öğrenci rolünü korur (BR-09)
}

/// <summary>UC-01 5a için: kayıt sırasında veritabanı hatası taklidi.</summary>
public sealed class FailingSaveInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        throw new DbUpdateException("Simüle edilmiş bağlantı kopması");
}
