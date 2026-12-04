# Üyelik Başvuru Akışı — Backend Modülü (Grup 17, Mahmut Karakuzu)

Öğrenci Topluluğu Yönetim Sistemi'nin ilk sürüm "Olmalı" kapsamındaki üyelik başvuru akışı: **FR-04, FR-05, FR-10, FR-11, FR-12** (KT2).
Dayanak: Yazılım Gereksinimleri Raporu v1.18.5.

```
dotnet build Topluluk.sln
dotnet test Topluluk.sln      # 49 test: SQLite in-memory + WebApplicationFactory
```

## Kapsam tablosu

| Gereksinim | Uç | Kod |
|---|---|---|
| FR-04 Üyelik başvurusu | `POST /api/communities/{communityId}/applications` | `ApplicationController.Apply` → `ApplicationService.ApplyAsync` |
| FR-05 Başvurularım | `GET /api/applications/mine`, `GET /api/applications/{id}` | `ApplicationService.GetMineAsync`, `GetMineByIdAsync` |
| FR-10 Bekleyen başvurular | `GET /api/president/communities/{communityId}/applications/pending` | `ApplicationService.GetPendingAsync` |
| FR-11 Kabul / ret | `POST /api/president/applications/{id}/approve`, `.../reject` | `ApplicationService.ApproveAsync`, `RejectAsync`; üyelik: `MembershipService.AddFromApplicationAsync` |
| FR-12 Aktif üye listesi | `GET /api/president/communities/{communityId}/members` | `MembershipController` → `MembershipService.GetActiveMembersAsync` |
| DR-03, DR-04 | — | `Entities/Membership/*`, `DataAccess/MembershipModelConfiguration.cs` |
| BR-07 fiziksel silme yok | DELETE ucu yok, `Remove()` çağrısı yok | `ApiTests.NoDeleteEndpointExists` |
| NFR-07 işlem günlüğü | Kabul/ret ve dönem uyarısı | `IAuditLogger`, kararla aynı `SaveChanges` |

Testler: `ApplicationServiceTests` (TC-03, TC-04, TC-15), `MembershipServiceTests` (FR-12), `ApiTests` (401/403, HTTP eşlemesi), `SqlServerModelTests` (SQL Server şeması).

## API sözleşmesi (ön yüz için — RK-03 ortak sözleşme belgesine aktarılacak)

JSON alan adları camelCase. Tarihler UTC (`2026-12-04T10:00:00`). Hata yanıtı her zaman `{ "message": "..." }`.
Boş liste yanıtı `{ "items": [], "message": "..." }` — ön yüz `message` doluysa onu gösterir.

| Uç | Rol | Başarılı yanıt | Hatalar |
|---|---|---|---|
| `POST /api/communities/{communityId}/applications` (gövde yok) | Öğrenci | `201` `ApplicationCreatedDto` | 401, 403, 404, 409 (mükerrer / pasif topluluk), 500 (teknik hata) |
| `GET /api/applications/mine` | Öğrenci | `200` `ListResult<MyApplicationDto>` | 401, 403 |
| `GET /api/applications/{id}` | Öğrenci (yalnızca sahibi) | `200` `MyApplicationDto` | 401, 403, 404 |
| `GET /api/president/communities/{communityId}/applications/pending` | Topluluk Başkanı (bu topluluğun aktif başkanı) | `200` `ListResult<PendingApplicationDto>` | 401, 403, 404 |
| `POST /api/president/applications/{id}/approve` (gövde yok) | Topluluk Başkanı | `200` `DecisionResultDto` | 401, 403, 404, 409 (zaten sonuçlanmış / pasif topluluk) |
| `POST /api/president/applications/{id}/reject` gövde `{ "reason": "..." }` | Topluluk Başkanı | `200` `DecisionResultDto` | 400 (gerekçe yok / >500), 401, 403, 404, 409 |
| `GET /api/president/communities/{communityId}/members` | Topluluk Başkanı | `200` `ListResult<MemberDto>` | 401, 403, 404 |

401 → ön yüz giriş ekranına yönlendirir.

```ts
ApplicationCreatedDto { id, communityId, status, appliedAt, message }       // message: "Üyelik başvurunuz alınmıştır"
MyApplicationDto      { id, communityId, communityName, appliedAt, status,  // status: "Beklemede" | "Onaylandı" | "Reddedildi"
                        decidedAt?, rejectionReason? }                       // yalnızca "Reddedildi" iken dolu
PendingApplicationDto { id, fullName, studentNumber, faculty, department, appliedAt }   // en eskiden yeniye
DecisionResultDto     { id, status, decidedAt, message }
MemberDto             { membershipId, userId, fullName, studentNumber, faculty, department, startDate } // başkan da listede
ListResult<T>         { items: T[], message?: string }
```

Kullanıcı mesajlarının tamamı `src/Topluluk.Business/Common/Messages.cs` içindedir. Kabul ölçütü metinleri FR satırlarıyla birebir aynıdır.

## Tasarım notları

- **Yetki:** Controller'da rol (`[Authorize(Roles=...)]`). Servislerde `ICommunityAccessGuard` ile topluluk bazlı başkan kontrolü yapılır: rol + DR-11 aktif atama (BR-09).
- **Tek işlem:** Başvuru, karar + üyelik + günlük kaydı tek `SaveChanges` içinde yazılır; EF bunu tek transaction'da çalıştırır. Hata olursa hiçbir şey yazılmaz.
- **Mükerrer yarışı:** Önce sorgu ile kontrol edilir. Son güvence `UX_MembershipApplications_SinglePending` (filtreli benzersiz indeks). İndeks ihlali olursa kullanıcıya teknik hata yerine mükerrer mesajı döner.
- **Eş zamanlı karar:** `RowVersion` (SQL Server `rowversion`) + `Status` concurrency token. İkinci karar `DbUpdateConcurrencyException` alır ve kullanıcıya "Bu başvuru zaten sonuçlandırılmış" döner.
- **Pasif kontrolü yetkiden önce yapılır:** Pasife almada başkan ataması da sona erdiğinden (BR-11), başkan 403 yerine FR-11'deki pasif topluluk uyarısını görür.
- **Akademik dönem (DR-10):** İşlem günü Türkiye saatine (UTC+3) göre belirlenir. Kapsayan dönem yoksa üyelik en son başlayan döneme bağlanır ve `UyelikDonemUyarisi` günlük kaydı yazılır. Hiç dönem yoksa 409 döner.
- **FR-21 genişleme noktası:** `IApplicationLimitPolicy`. Şimdilik `NoApplicationLimitPolicy` kayıtlı ve hiçbir başvuruyu engellemiyor. FR-21 için yeni bir uygulama yazılıp `AddMembershipModule()` çağrısından önce kaydedilmesi yeterli.

## Ana projeye ekleme adımları

1. `Entities/Membership/*.cs` ortak Entities projesine kopyalanır. `Shared` kullanımları ekibin gerçek `User`/`Community`/`AcademicTerm` sınıflarıyla değiştirilir.
2. Ortak DbContext'e iki DbSet eklenir: `MembershipApplications`, `Memberships`. `OnModelCreating` içinde şu satır çağrılır:
   `MembershipModelConfiguration.Apply(modelBuilder, Database.ProviderName);`
3. Database/API ekibi migration'ı oluşturur (`dotnet ef migrations add Uyelik`). Bu modülde migration yoktur.
4. `Business/` klasörü (Abstractions, Common, Dtos, Services ve DI uzantısı) ortak Business projesine taşınır. Servisler şu an `AppDbContext` tipine bağlı; tip adı ortak bağlamla değiştirilir.
5. `Program.cs` içinde Abidin'in `ICurrentUser`, `ICommunityAccessGuard` ve `IAuditLogger` kayıtlarından **sonra** `builder.Services.AddMembershipModule();` çağrılır. TryAdd kullanıldığı için önce kaydedilen gerçek uygulamalar geçerli olur.
6. `WebApi/Controllers/*` taşınır. Ahmet Yusuf'un hata katmanı devreye girince `TemporaryAppExceptionFilter` kaydı kaldırılır.

## Bağımlılıklar ve GEÇİCİ kodlar

| GEÇİCİ kod | Dosya | Sahibi | Beklenen |
|---|---|---|---|
| `AppUser`, `Faculty`, `Department`, `AcademicTerm`, `AuditLog` | `Entities/Shared/SharedEntities.cs` | Elif & Ahmet | Ortak varlıklar; kullanıcı kimliği `int` (DR-01, veri sözlüğü) |
| `Community`, `PresidentAssignment` | `Entities/Shared/SharedEntities.cs` | Burak | Durum metinleri "Aktif"/"Pasif" |
| `AppDbContext` | `DataAccess/AppDbContext.cs` | Elif & Ahmet | Ortak bağlam + migration + seed (30 öğrenci, 50 topluluk) |
| `TemporaryHttpCurrentUser` | `WebApi/Infrastructure/TemporaryInfrastructure.cs` | Abidin | `ICurrentUser` |
| `TemporaryCommunityAccessGuard` | `Business/Abstractions/TemporaryImplementations.cs` | Abidin | `ICommunityAccessGuard` (BR-09) |
| `TemporaryAuditLogger` | aynı dosya | Abidin | `IAuditLogger`. Sözleşme: `Add` kaydı yalnızca bağlama ekler, **SaveChanges çağırmaz** |
| `Roles` sabitleri | `Business/Common/Messages.cs` | Abidin | Rol adları: "Öğrenci", "Topluluk Başkanı", "Süper Admin" |
| Cookie kimlik doğrulaması (401/403 döndürür) | `WebApi/Program.cs` | Abidin | Identity + giriş ucu |
| `TemporaryAppExceptionFilter` | `WebApi/Infrastructure/TemporaryInfrastructure.cs` | Ahmet Yusuf | Exception → HTTP: NotFound 404, Forbidden 403, Validation 400, BusinessRule 409, Technical 500 |
| Bağlantı dizesi (LocalDB) | `WebApi/appsettings.json` | Elif & Ahmet | |

## Açık konular

- **AK-09** — Başkan başvuruda hangi öğrenci bilgilerini görecek? *Geçici varsayım:* yalnızca ad soyad, öğrenci no, fakülte/bölüm (`PendingApplicationDto`). Karar değişirse yalnızca DTO ve projeksiyon genişler.
- **AK-11** — Pasife alınan topluluktaki bekleyen başvurular ne olacak? *Geçici varsayım:* başvurular "Beklemede" kalır. Pasif toplulukta karar verilemez (409). Yeniden aktifleşip başkan atanınca yeni başkan değerlendirir (BR-10).
- **AK-19** — Başvuruyu geri çekme ve retten sonra bekleme süresi. *Geçici varsayım:* geri çekme sonraki sürümde (uç yok). Retten sonra hemen yeniden başvurulabilir (test edildi).

## Rapordaki metin farkları (FR metni esas alındı)

| Yer | FR metni (kullanılan) | UC metni |
|---|---|---|
| Mükerrer başvuru | FR-04: "Bu toplulukta zaten başvurunuz/üyeliğiniz bulunuyor" | UC-01 2c: "…zaten bekleyen bir başvurunuz veya aktif üyeliğiniz bulunmaktadır" |
| Başarılı başvuru | FR-04: "Üyelik başvurunuz alınmıştır" | UC-01 6: "…, başvuru durumunu kendi ekranınızdan takip edebilirsiniz" |
| Çakışan karar | FR-11: "Bu başvuru zaten sonuçlandırılmış" | UC-02 6a: "Başvuru zaten değerlendirilmiş" |

Raporda karşılığı olmayan ve ekip önerisi olarak eklenen mesajlar `Messages.cs` dosyasında ayrı bölümde durur: ret gerekçesi 500 karakter sınırı, onay/ret başarı mesajı, 403/404 metinleri, dönem tanımsız ve genel teknik hata.

## Çalışma şekli

- Dal: `feature/uyelik-basvuru` (yerel). Henüz uzak depo bağlı değil. Bağlandığında haftalık olarak ana dala birleştirilecek (RK-03). Yetki koduna dokunan PR'ları Hilal inceleyecek (RK-06, RK-07).
- NFR-01 (≤2 sn) için okuma sorgularında `AsNoTracking` + projeksiyon kullanıldı, liste sorguları için indeksler eklendi. Gerçek 30 öğrenci / 50 topluluk verisiyle süre ölçümü (PT-01) seed geldikten sonra yapılacak.
