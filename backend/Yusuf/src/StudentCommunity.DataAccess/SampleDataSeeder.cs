using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.DataAccess;

public static class SampleDataSeeder
{
    private static readonly CultureInfo TurkishCulture = new("tr-TR");

    public const string InvalidSeedPasswordMessage =
        "Seed:DefaultPassword parola kurallarına uymuyor: en az 8 karakter olmalı; büyük harf, küçük harf, rakam ve " +
        "özel karakter içermelidir. Örnek veri oluşturulmadı; uygulamayı kurallara uyan bir parolayla yeniden başlatın.";

    private static readonly string[] StudentFullNames =
    [
        "Kaan Yalçın", "Ayşe Demir", "Mehmet Kaya", "Fatma Çelik", "Mustafa Şahin",
        "Zeynep Yıldız", "Emre Arslan", "Nazlı Aydın", "Arda Öztürk", "Merve Koç",
        "Can Aksoy", "Selin Kurt", "Oğuzhan Özkan", "Büşra Şimşek", "Kerem Polat",
        "Ece Erdoğan", "Efe Kılıç", "İrem Aslan", "Hakan Çetin", "Deniz Kara",
        "Tolga Doğan", "Ceren Yavuz", "Serkan Güneş", "Gamze Bulut", "Onur Keskin",
        "Sude Korkmaz", "Berkay Acar", "Melis Karaca", "Furkan Tekin", "Beren Uçar"
    ];

    private static readonly string[] CommunityNames =
    [
        "Yazılım ve Kodlama Topluluğu",
        "Müzik Topluluğu",
        "Tiyatro Topluluğu",
        "Fotoğrafçılık Topluluğu",
        "Robotik ve Otomasyon Topluluğu",
        "Dağcılık ve Doğa Sporları Topluluğu",
        "Satranç Topluluğu",
        "Yapay Zeka ve Veri Bilimi Topluluğu",
        "Siber Güvenlik Topluluğu",
        "Girişimcilik ve İnovasyon Topluluğu",
        "Sinema ve Kısa Film Topluluğu",
        "Edebiyat ve Kitap Topluluğu",
        "Bisiklet Topluluğu",
        "Münazara Topluluğu",
        "Astronomi ve Uzay Bilimleri Topluluğu",
        "Halk Oyunları Topluluğu",
        "Resim ve Görsel Sanatlar Topluluğu",
        "Oyun Geliştirme Topluluğu",
        "Elektrikli Araçlar Topluluğu",
        "Havacılık ve İHA Topluluğu",
        "Kariyer ve Kişisel Gelişim Topluluğu",
        "Ekonomi ve Finans Topluluğu",
        "Hukuk ve İnsan Hakları Topluluğu",
        "Çevre ve Sürdürülebilirlik Topluluğu",
        "Gönüllülük ve Sosyal Sorumluluk Topluluğu",
        "Hayvan Hakları Topluluğu",
        "Eczacılık ve Sağlık Bilimleri Topluluğu",
        "Matematik ve Mantık Topluluğu",
        "Fizik ve Deneysel Bilimler Topluluğu",
        "Endüstri ve Verimlilik Topluluğu",
        "Makine ve Tasarım Topluluğu",
        "Mekatronik Sistemler Topluluğu",
        "Elektronik ve Gömülü Sistemler Topluluğu",
        "Bulut Bilişim Topluluğu",
        "Açık Kaynak Yazılım Topluluğu",
        "Kültür ve Tarih Topluluğu",
        "Yabancı Diller Topluluğu",
        "Gastronomi ve Mutfak Sanatları Topluluğu",
        "E-Spor Topluluğu",
        "Masa Oyunları Topluluğu",
        "Dans ve Ritim Topluluğu",
        "Okçuluk Topluluğu",
        "Yelken ve Su Sporları Topluluğu",
        "İlk Yardım ve Afet Bilinci Topluluğu",
        "Bilim Kurgu ve Fantastik Edebiyat Topluluğu",
        // 5 Pasif topluluk (46..50)
        "Radyo ve Yayın Topluluğu",
        "Klasik Türk Müziği Topluluğu",
        "Karikatür ve Mizah Topluluğu",
        "Model Birleşmiş Milletler Topluluğu",
        "Endüstriyel Tasarım Topluluğu"
    ];

    private static readonly string[] AdvisorNames =
    [
        "Prof. Dr. Kemal Aydın",
        "Doç. Dr. Leyla Karahan",
        "Dr. Öğr. Üyesi Selçuk Yılmaz",
        "Prof. Dr. Nurcan Demirtaş",
        "Doç. Dr. Orhan Kılıç",
        "Dr. Öğr. Üyesi Esra Çakır",
        "Prof. Dr. Tarık Özdemir",
        "Doç. Dr. Sibel Arslan",
        "Dr. Öğr. Üyesi Murat Koçak",
        "Prof. Dr. Aylin Şen"
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SampleDataSeeder");

        var defaultPassword = configuration["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(defaultPassword))
        {
            logger.LogWarning("Seed:DefaultPassword tanımlı değil; örnek kullanıcılar oluşturulmadı.");
            return;
        }

        var db = serviceProvider.GetRequiredService<AppDbContext>();
        if (await db.Communities.AnyAsync(ct))
        {
            return;
        }

        var userManager = serviceProvider.GetRequiredService<UserManager<AppUser>>();

        // Parola, veritabanına hiçbir şey yazılmadan önce Identity parola kurallarıyla denetlenir.
        foreach (var validator in userManager.PasswordValidators)
        {
            var check = await validator.ValidateAsync(userManager, new AppUser(), defaultPassword);
            if (!check.Succeeded)
            {
                throw new InvalidOperationException(InvalidSeedPasswordMessage);
            }
        }

        var timeProvider = serviceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var emailDomain = configuration["Seed:EmailDomain"];
        if (string.IsNullOrWhiteSpace(emailDomain))
        {
            emailDomain = "universite.example";
        }

        // Örnek veri ya tamamen yüklenir ya hiç yüklenmez (yarıda kalırsa geri alınır).
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // 1. Fakülteler ve bölümler
        var departments = await SeedFacultiesAndDepartmentsAsync(db, ct);

        // 2. Akademik dönemler
        var (springTerm, currentTerm) = await SeedAcademicTermsAsync(db, ct);

        // 3. Süper Admin (1 kişi)
        var adminEmail = $"admin@{emailDomain}";
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Sistem Yöneticisi",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now.AddDays(-180)
            };
            await EnsureSucceededAsync(await userManager.CreateAsync(admin, defaultPassword), "Süper Admin oluşturulamadı");
            await EnsureSucceededAsync(await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin), "SuperAdmin rolü atanamadı");
        }

        // 4. 30 Öğrenci (28 Aktif, 2 Pasif; KVKK onayı boş)
        var students = new List<AppUser>(30);
        for (var i = 0; i < 30; i++)
        {
            var studentNumber = $"2026{(i + 1):D6}";
            var email = $"{studentNumber}@{emailDomain}";
            var existing = await userManager.FindByEmailAsync(email);
            if (existing is not null)
            {
                students.Add(existing);
                continue;
            }

            var student = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = StudentFullNames[i],
                StudentNumber = studentNumber,
                DepartmentId = departments[i % departments.Count].Id,
                AccountStatus = i < 28 ? AccountStatus.Active : AccountStatus.Passive,
                KvkkConsentAt = null,
                KvkkTextVersion = null,
                CreatedAt = now.AddDays(-120 + i)
            };

            await EnsureSucceededAsync(await userManager.CreateAsync(student, defaultPassword), $"Öğrenci oluşturulamadı: {studentNumber}");
            await EnsureSucceededAsync(await userManager.AddToRoleAsync(student, AppRoles.Student), $"Ogrenci rolü atanamadı: {studentNumber}");
            students.Add(student);
        }

        // 5. 50 Topluluk (45 Aktif, 5 Pasif)
        var communities = new List<Community>(50);
        for (var i = 0; i < 50; i++)
        {
            var name = CommunityNames[i];
            var isActive = i < 45;
            var community = new Community
            {
                Name = name,
                NormalizedName = NormalizeName(name),
                FoundedYear = 2012 + (i % 13),
                Description = $"{name}, öğrencilerin mesleki, kültürel ve sosyal gelişimini desteklemek amacıyla etkinlikler ve çalışma grupları düzenler.",
                AcademicAdvisor = AdvisorNames[i % AdvisorNames.Length],
                ContactInfo = $"topluluk{i + 1:D2}@{emailDomain}",
                Status = isActive ? CommunityStatus.Active : CommunityStatus.Passive,
                CreatedAt = now.AddDays(-150 + i),
                UpdatedAt = now.AddDays(-30 + (i % 25))
            };
            communities.Add(community);
        }

        db.Communities.AddRange(communities);
        await db.SaveChangesAsync(ct);

        // 6. İlk 10 aktif topluluğa 1–10 numaralı öğrenciler başkan (atama + üyelik + rol)
        var presidentAssignments = new List<PresidentAssignment>(10);
        for (var i = 0; i < 10; i++)
        {
            var assignment = new PresidentAssignment
            {
                UserId = students[i].Id,
                CommunityId = communities[i].Id,
                AssignedById = admin.Id,
                StartDate = now.AddDays(-60),
                Status = AssignmentStatus.Active
            };
            presidentAssignments.Add(assignment);
        }

        db.PresidentAssignments.AddRange(presidentAssignments);
        await db.SaveChangesAsync(ct);

        for (var i = 0; i < 10; i++)
        {
            db.Memberships.Add(new Membership
            {
                UserId = students[i].Id,
                CommunityId = communities[i].Id,
                AcademicTermId = currentTerm.Id,
                StartDate = now.AddDays(-60),
                Status = MembershipStatus.Active,
                SourcePresidentAssignmentId = presidentAssignments[i].Id
            });

            if (!await userManager.IsInRoleAsync(students[i], AppRoles.CommunityPresident))
            {
                await EnsureSucceededAsync(
                    await userManager.AddToRoleAsync(students[i], AppRoles.CommunityPresident),
                    $"ToplulukBaskani rolü atanamadı: {students[i].StudentNumber}");
            }
        }

        // 7. Sona ermiş başkanlık ataması (FR-06 geçmişi için: 11. öğrenci geçmişte 1. topluluğun başkanıymış)
        db.PresidentAssignments.Add(new PresidentAssignment
        {
            UserId = students[10].Id,
            CommunityId = communities[0].Id,
            AssignedById = admin.Id,
            StartDate = new DateTime(2026, 2, 15, 9, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 6, 30, 17, 0, 0, DateTimeKind.Utc),
            Status = AssignmentStatus.Passive,
            EndReason = "Dönem sonu görev devri."
        });

        // 8. 2025-2026 Bahar dönemine ait bitiş tarihli (Passive) geçmiş üyelikler
        db.Memberships.AddRange(
            new Membership
            {
                UserId = students[10].Id,
                CommunityId = communities[0].Id,
                AcademicTermId = springTerm.Id,
                StartDate = new DateTime(2026, 2, 10, 9, 0, 0, DateTimeKind.Utc),
                EndDate = new DateTime(2026, 6, 30, 17, 0, 0, DateTimeKind.Utc),
                Status = MembershipStatus.Passive
            },
            new Membership
            {
                UserId = students[11].Id,
                CommunityId = communities[1].Id,
                AcademicTermId = springTerm.Id,
                StartDate = new DateTime(2026, 2, 12, 9, 0, 0, DateTimeKind.Utc),
                EndDate = new DateTime(2026, 6, 30, 17, 0, 0, DateTimeKind.Utc),
                Status = MembershipStatus.Passive
            },
            new Membership
            {
                UserId = students[12].Id,
                CommunityId = communities[2].Id,
                AcademicTermId = springTerm.Id,
                StartDate = new DateTime(2026, 2, 14, 9, 0, 0, DateTimeKind.Utc),
                EndDate = new DateTime(2026, 6, 30, 17, 0, 0, DateTimeKind.Utc),
                Status = MembershipStatus.Passive
            });

        // 9. Aktif üyelikler (öğrenci 11–20 arasından)
        var activeMemberPairs = new (int StudentIndex, int CommunityIndex)[]
        {
            (10, 1), (11, 0), (12, 0), (13, 1), (14, 2),
            (15, 3), (16, 4), (17, 5), (18, 6), (19, 7)
        };

        foreach (var (studentIdx, commIdx) in activeMemberPairs)
        {
            db.Memberships.Add(new Membership
            {
                UserId = students[studentIdx].Id,
                CommunityId = communities[commIdx].Id,
                AcademicTermId = currentTerm.Id,
                StartDate = now.AddDays(-35 + studentIdx),
                Status = MembershipStatus.Active
            });
        }

        // 10. Başvurular: Beklemede (en az biri başkansız toplulukta) ve 1 Reddedilmiş (gerekçeli)
        db.MembershipApplications.AddRange(
            new MembershipApplication
            {
                ApplicantId = students[20].Id,
                CommunityId = communities[0].Id,
                AppliedAt = now.AddDays(-5),
                Status = ApplicationStatus.Pending
            },
            new MembershipApplication
            {
                ApplicantId = students[21].Id,
                CommunityId = communities[1].Id,
                AppliedAt = now.AddDays(-4),
                Status = ApplicationStatus.Pending
            },
            new MembershipApplication
            {
                // Başkansız aktif topluluk (11. topluluk, index 10)
                ApplicantId = students[22].Id,
                CommunityId = communities[10].Id,
                AppliedAt = now.AddDays(-3),
                Status = ApplicationStatus.Pending
            },
            new MembershipApplication
            {
                ApplicantId = students[23].Id,
                CommunityId = communities[0].Id,
                AppliedAt = now.AddDays(-12),
                Status = ApplicationStatus.Rejected,
                DecidedById = students[0].Id,
                DecidedAt = now.AddDays(-10),
                RejectionReason = "Dönem içi çalışma grubu kontenjanı dolmuştur."
            });

        // 11. Etkinlikler: gelecekte Published ve geçmişte Completed
        db.Events.AddRange(
            new Event
            {
                CommunityId = communities[0].Id,
                Name = "Temiz Kod ve Mimari Semineri",
                Description = "Katmanlı mimari ve sürdürülebilir yazılım geliştirme pratikleri üzerine seminer.",
                Location = "Mühendislik Konferans Salonu",
                StartTime = now.AddDays(5),
                EndTime = now.AddDays(5).AddHours(2),
                Status = EventStatus.Published,
                CreatedById = students[0].Id,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now.AddDays(-7)
            },
            new Event
            {
                CommunityId = communities[1].Id,
                Name = "Güz Akustik Dinletisi",
                Description = "Topluluk üyelerinin sahne alacağı akustik müzik akşamı.",
                Location = "Kültür Merkezi Salon A",
                StartTime = now.AddDays(9),
                EndTime = now.AddDays(9).AddHours(3),
                Status = EventStatus.Published,
                CreatedById = students[1].Id,
                CreatedAt = now.AddDays(-6),
                UpdatedAt = now.AddDays(-6)
            },
            new Event
            {
                CommunityId = communities[4].Id,
                Name = "Otonom Robot Atölyesi",
                Description = "Sensör entegrasyonu ve temel kontrol algoritmaları uygulamalı atölyesi.",
                Location = "Robotik Laboratuvarı B-104",
                StartTime = now.AddDays(14),
                EndTime = now.AddDays(14).AddHours(4),
                Status = EventStatus.Published,
                CreatedById = students[4].Id,
                CreatedAt = now.AddDays(-4),
                UpdatedAt = now.AddDays(-4)
            },
            new Event
            {
                CommunityId = communities[0].Id,
                Name = "Dönem Açılış Tanışma Toplantısı",
                Description = "Yeni üyelerle tanışma ve dönem çalışma takviminin paylaşılması.",
                Location = "Amfi 2",
                StartTime = now.AddDays(-20),
                EndTime = now.AddDays(-20).AddHours(2),
                Status = EventStatus.Completed,
                CreatedById = students[0].Id,
                CreatedAt = now.AddDays(-30),
                UpdatedAt = now.AddDays(-19),
                ResultHeldOn = now.AddDays(-20),
                ResultParticipantCount = 64,
                ResultSummary = "Dönem hedefleri ve proje ekipleri oluşturuldu.",
                ResultRecordedById = students[0].Id,
                ResultRecordedAt = now.AddDays(-19)
            },
            new Event
            {
                CommunityId = communities[3].Id,
                Name = "Kampüs Sonbahar Fotoğraf Yürüyüşü",
                Description = "Temel kompozisyon ve doğal ışık teknikleri uygulamalı yürüyüşü.",
                Location = "Merkez Kampüs Bahçesi",
                StartTime = now.AddDays(-12),
                EndTime = now.AddDays(-12).AddHours(3),
                Status = EventStatus.Completed,
                CreatedById = students[3].Id,
                CreatedAt = now.AddDays(-22),
                UpdatedAt = now.AddDays(-12)
            });

        // 12. Duyurular: aktif yayım penceresinde birkaç duyuru
        db.Announcements.AddRange(
            new Announcement
            {
                CommunityId = communities[0].Id,
                Title = "Haftalık Algoritma Çalışmaları Başlıyor",
                Content = "Her Çarşamba 17:00'de Mühendislik Binası Lab-3'te algoritma pratikleri yapılacaktır.",
                PublishStart = now.AddDays(-2),
                PublishEnd = now.AddDays(14),
                CreatedById = students[0].Id,
                CreatedAt = now.AddDays(-2)
            },
            new Announcement
            {
                CommunityId = communities[1].Id,
                Title = "Koro Seçmeleri Kayıt Duyurusu",
                Content = "Güz dönemi çok sesli koro çalışmaları için tanışma toplantımız Cuma günü yapılacaktır.",
                PublishStart = now.AddDays(-1),
                PublishEnd = now.AddDays(10),
                CreatedById = students[1].Id,
                CreatedAt = now.AddDays(-1)
            },
            new Announcement
            {
                CommunityId = communities[2].Id,
                Title = "Dönem Oyunu Okuma Provası",
                Content = "Yeni dönem tiyatro oyunu metin okuma provası için tüm üyelerimizi bekleriz.",
                PublishStart = now.AddDays(-3),
                PublishEnd = now.AddDays(12),
                CreatedById = students[2].Id,
                CreatedAt = now.AddDays(-3)
            });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task<List<Department>> SeedFacultiesAndDepartmentsAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.Departments.AnyAsync(ct))
        {
            return await db.Departments.OrderBy(d => d.Id).ToListAsync(ct);
        }

        var structure = new (string FacultyName, string[] DepartmentNames)[]
        {
            ("Mühendislik Fakültesi",
            [
                "Bilgisayar Mühendisliği",
                "Elektrik-Elektronik Mühendisliği",
                "Makine Mühendisliği",
                "Mekatronik Mühendisliği",
                "Endüstri Mühendisliği"
            ]),
            ("Eczacılık Fakültesi", ["Eczacılık"]),
            ("İktisadi ve İdari Bilimler Fakültesi", ["İşletme", "İktisat"]),
            ("Fen Fakültesi", ["Matematik", "Fizik"])
        };

        var departments = new List<Department>(10);
        foreach (var (facultyName, deptNames) in structure)
        {
            var faculty = new Faculty { Name = facultyName };
            db.Faculties.Add(faculty);
            foreach (var deptName in deptNames)
            {
                var department = new Department { Name = deptName, Faculty = faculty };
                db.Departments.Add(department);
                departments.Add(department);
            }
        }

        await db.SaveChangesAsync(ct);
        return departments;
    }

    private static async Task<(AcademicTerm SpringTerm, AcademicTerm CurrentTerm)> SeedAcademicTermsAsync(
        AppDbContext db,
        CancellationToken ct)
    {
        var existingTerms = await db.AcademicTerms.OrderBy(t => t.StartDate).ToListAsync(ct);
        if (existingTerms.Count >= 3)
        {
            return (existingTerms[^2], existingTerms[^1]);
        }

        var fall2025 = new AcademicTerm
        {
            Name = "2025-2026 Güz",
            StartDate = new DateOnly(2025, 9, 15),
            EndDate = new DateOnly(2026, 1, 31)
        };
        var spring2026 = new AcademicTerm
        {
            Name = "2025-2026 Bahar",
            StartDate = new DateOnly(2026, 2, 1),
            EndDate = new DateOnly(2026, 6, 30)
        };
        var fall2026 = new AcademicTerm
        {
            Name = "2026-2027 Güz",
            StartDate = new DateOnly(2026, 9, 14),
            EndDate = new DateOnly(2027, 1, 31)
        };

        db.AcademicTerms.AddRange(fall2025, spring2026, fall2026);
        await db.SaveChangesAsync(ct);
        return (spring2026, fall2026);
    }

    private static string NormalizeName(string name) => name.Trim().ToUpper(TurkishCulture);

    private static Task EnsureSucceededAsync(IdentityResult result, string errorPrefix)
    {
        if (!result.Succeeded)
        {
            var details = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"{errorPrefix}: {details}");
        }

        return Task.CompletedTask;
    }
}
