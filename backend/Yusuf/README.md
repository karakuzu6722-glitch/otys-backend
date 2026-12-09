# Öğrenci Topluluğu Yönetim Sistemi (ÖTYS) — Backend

ASP.NET Core (.NET 10), Entity Framework Core (Code First) ve ASP.NET Core Identity ile geliştirilmiş N-katmanlı JSON Web API arka ucu.

## 1. Gereksinimler

- **.NET 10 SDK** (`net10.0`)
- **MS SQL Server** veya **SQL Server LocalDB** (varsayılan sağlayıcı `SqlServer`; yoksa aşağıda belirtilen SQLite seçeneğiyle hızlıca çalıştırılabilir)

## 2. Kurulum ve Çalıştırma

Komutlar `Proje/backend` klasöründen çalıştırılır.

### 2.1. Geliştirme Ortamı (SQL Server / LocalDB)

Geliştirme ortamında örnek verilerin (`Seed:SampleData = true`) yüklenebilmesi için parola yalnızca `user-secrets` veya ortam değişkeni üzerinden verilir:

```powershell
dotnet user-secrets set "Seed:DefaultPassword" "<güçlü parola>" --project src/StudentCommunity.WebAPI
dotnet run --project src/StudentCommunity.WebAPI
```

> **Not:** `Seed:DefaultPassword` tanımlı değilse uygulama uyarı loglar ve örnek kullanıcıları oluşturmaz. Parola politika gereği en az 8 karakter, büyük harf, küçük harf, rakam ve özel karakter içermelidir.

### 2.2. SQL Server Olmadan Hızlı Deneme (SQLite)

SQL Server kurulu değilse ortam değişkenleriyle SQLite sağlayıcısına geçilebilir:

```powershell
$env:Database__Provider = "Sqlite"
$env:ConnectionStrings__DefaultConnection = "Data Source=otys-dev.db"
$env:Seed__DefaultPassword = "<güçlü parola>"
dotnet run --project src/StudentCommunity.WebAPI
```

### 2.3. Örnek Kullanıcılar (Kurgusal)

`Seed:SampleData = true` ve `Seed:DefaultPassword` tanımlı olduğunda oluşturulan kurgusal hesaplar (alan adı `Seed:EmailDomain`, varsayılan `universite.example`):

| Rol | Örnek E-posta / Kullanıcı Adı | Not |
|---|---|---|
| Süper Admin | `admin@universite.example` | 1 hesap |
| Topluluk Başkanı | `2026000001@universite.example` … `2026000010@universite.example` | İlk 10 aktif topluluğun başkanı (aynı zamanda `Ogrenci` rolünde) |
| Öğrenci (Aktif) | `2026000011@universite.example` … `2026000028@universite.example` | İlk girişte KVKK onayı istenir |
| Öğrenci (Pasif) | `2026000029@universite.example`, `2026000030@universite.example` | Giriş yapamaz |

Tüm örnek hesaplar `Seed:DefaultPassword` ile yapılandırılan parolayı kullanır; parola kaynak kodda veya yapılandırma dosyalarında tutulmaz.

### 2.4. Veritabanı Migration İşlemleri

Yerel `dotnet-ef` aracı manifest üzerinden yapılandırılmıştır:

```powershell
dotnet tool restore
dotnet ef migrations add <MigrationAdi> --project src/StudentCommunity.DataAccess --startup-project src/StudentCommunity.WebAPI
```

## 3. Testleri Çalıştırma

Tüm birim ve entegrasyon testleri SQLite bellek içi veritabanı ve `FakeTimeProvider` kullanır; dış veritabanı kurulumu gerektirmez:

```powershell
dotnet test
```

## 4. Özellik Bayrakları (`Features:*` — AK-16)

Özellik bayrakları **kurulum zamanı kararıdır** (`appsettings.json` veya ortam değişkeni ile belirlenir; kullanıcı arayüzünden açılıp kapatılamaz):

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `Features:EventApprovalEnabled` | `false` | `true` ise başkanın oluşturduğu etkinlikler `PendingApproval` olarak başlar ve Süper Admin onayı gerekir (FR-24). |
| `Features:ApplicationLimitEnabled` | `false` | `true` ise öğrencinin toplam bekleyen başvuru + aktif üyelik sayısı üst sınırla kısıtlanır (FR-21). |
| `Features:ApplicationLimitInitialValue` | `3` | Üst sınır etkinleştirildiğinde ilk kurulumda `SystemSettings` tablosuna yazılan başlangıç değeri. |

Diğer önemli yapılandırmalar: `Database:Provider` (`SqlServer`|`Sqlite`), `Database:ApplyMigrationsOnStartup`, `Kvkk:Version`, `Kvkk:Text`, `Events:BackgroundCompletionEnabled`, `Events:CompletionIntervalSeconds`, `Auth:CookieSameSite`, `Cors:AllowedOrigins`.

## 5. Mimari Özeti

```
Proje/backend/
  src/
    StudentCommunity.Entities/     # Domain varlıkları, enum'lar, rol ve ayar sabitleri
    StudentCommunity.DataAccess/   # AppDbContext, Fluent API konfigürasyonları, Migrations, DbInitializer, SampleDataSeeder
    StudentCommunity.Business/     # Servis arayüzleri ve uygulamaları, DTO'lar, iş kuralları, istisna modeli, Options
    StudentCommunity.WebAPI/       # Program.cs, API Controller'ları, GlobalExceptionHandler, cookie auth, arka plan servisi
  tests/
    StudentCommunity.Business.Tests/  # Servis, iş kuralı ve veri bütünlüğü testleri
    StudentCommunity.WebAPI.Tests/    # Yetkilendirme, güvenlik, hata yönetimi, uçtan uca ve örnek veri testleri
```

- **Kimlik doğrulama:** Cookie tabanlı ASP.NET Core Identity (`otys.auth`, `HttpOnly`, `SecurePolicy = Always`), fallback policy ile tüm uç noktalar varsayılan olarak kimlik doğrulaması ister.
- **Veri koruma (BR-07):** Domain varlıkları fiziksel olarak silinmez; `AuditLog` kayıtları değiştirilemez.
- **Zaman yönetimi:** Tüm servisler `TimeProvider` kullanır; tarih/saatler UTC ISO-8601 formatında saklanır ve döner.

## 6. Uç Nokta Özeti

Tüm uç noktaların tam sözleşmesi (istek/yanıt DTO'ları ve HTTP durum kodları), uygulama Development ortamında çalışırken `/openapi/v1.json` adresinden alınabilir.

| Grup | Taban Yol | Roller |
|---|---|---|
| Kimlik & KVKK | `/api/auth` | Anonim (`kvkk`, `login`), Oturum (`me`, `logout`, `change-password`) |
| Topluluk / Etkinlik / Duyuru | `/api/communities`, `/api/events`, `/api/announcements` | Oturum (`POST /communities/{id}/applications` yalnızca `Ogrenci`) |
| Öğrenci Kişisel | `/api/me/applications`, `/api/me/memberships` | Oturum |
| Topluluk Başkanı | `/api/president/...` | `ToplulukBaskani` (+ aktif atama doğrulaması) |
| Süper Admin | `/api/admin/...` | `SuperAdmin` |

## 7. Gereksinim → Kod / Test İzlenebilirlik Tablosu

| Gereksinim / Kural | İlgili Servis / Bileşen | Test Sınıfı |
|---|---|---|
| FR-01 (Giriş, ilk girişte KVKK onayı, çıkış) | `AuthService`, `AuthController` | `AuthServiceTests`, `AuthEndpointsTests`, `StartupTests` |
| FR-22 (Kendi parolasını değiştirme) | `PasswordService`, `PasswordController` | `PasswordServiceTests`, `PasswordEndpointsTests` |
| NFR-02 (HTTPS, parola hashing, cookie oturumu) | `IdentityConfiguration`, `SecurityExtensions` | `SecurityTests`, `PasswordHashingTests` |
| NFR-04 (Doğrulama katmanı soyutlaması / Proliz hazırlığı) | `IStudentVerificationService`, `LocalStudentVerificationService` | `StudentVerificationServiceTests`, `VerificationAbstractionTests` |
| FR-09, NFR-03, BR-09 (Rol ve başkan ataması bazlı yetki, başkan paneli) | `PresidentAccessService`, `PresidentDashboardService`, `PresidentPanelController` | `PresidentAccessServiceTests`, `PresidentDashboardServiceTests`, `AuthorizationTests` |
| NFR-07 (Kritik işlem günlüğü) | `AuditLogger` | `AuditLoggerTests` |
| NFR-08 (Standart hata modeli, güvenli 500 yanıtı) | `GlobalExceptionHandler`, `ErrorHandlingExtensions` | `ErrorHandlingTests` |
| FR-02 (Aktif toplulukları listeleme) | `CommunityQueryService`, `CommunitiesController` | `CommunityListTests` |
| FR-03 (Topluluk detayı) | `CommunityDetailService`, `CommunityDetailController` | `CommunityDetailTests` |
| FR-25, BR-08 (Otomatik "Tamamlandı", yayımlanmış etkinlikler) | `EventService`, `EventQueryService`, `EventCompletionBackgroundService`, `EventsController` | `EventLifecycleTests` |
| FR-16 (Topluluk oluşturma/güncelleme, yönetim listesi) | `CommunityAdminService`, `AdminCommunitiesController`, `AdminDashboardController` | `CommunityAdminServiceTests`, `AdminCommunitiesEndpointsTests` |
| FR-15, BR-10 (Başkan atama/görevden alma) | `CommunityAdminService.Presidents` | `PresidentAssignmentTests` |
| FR-17, BR-06, BR-11 (Pasife alma/aktifleştirme) | `CommunityAdminService.Status` | `CommunityStatusTests`, `AdminCommunityLifecycleEndpointsTests`, `EndToEndCommunityStatusFlowTests` |
| FR-04, BR-01 (Üyelik başvurusu, üst sınır kontrolü) | `ApplicationService`, `CommunityApplicationsController` | `ApplyTests` |
| FR-05 (Başvurularım) | `ApplicationService.Mine`, `MyApplicationsController` | `MyApplicationsTests` |
| FR-10 (Bekleyen başvurular) | `ApplicationService.Review`, `PresidentApplicationsController` | `PendingApplicationsTests` |
| FR-11, BR-04 (Kabul / gerekçeli ret) | `ApplicationService.Decision` | `ApplicationDecisionTests`, `ApplicationEndpointsTests`, `EndToEndApplicationFlowTests` |
| NFR-11 (Başvuru ve karar zamanları) | DR-03 zaman alanları | `ApplicationTimingTests` |
| FR-12 (Aktif üye listesi) | `MembershipService`, `PresidentMembersController`, `AdminCommunityMembersController` | `MemberListTests` |
| FR-13 (Yönetim ekibi) | `ManagementTeamService`, `PresidentTeamController` | `ManagementTeamTests` |
| FR-06 (Üyelik geçmişi ve önceki görevler) | `MembershipService.History`, `MyMembershipsController` | `MyMembershipsTests` |
| FR-21, BR-01 (Başvuru üst sınırı kuralı ve ayarı) | `SettingsService`, `AdminSettingsController` | `ApplicationLimitRuleTests`, `ApplicationLimitSettingTests` |
| FR-23 (Etkinlik oluşturma ve görüntüleme) | `EventService.President`, `EventValidator`, `PresidentEventsController` | `EventCreationTests`, `EventEndpointsTests`, `EndToEndEventFlowTests` |
| FR-24, BR-03 (Süper Admin onay/ret akışı) | `AdminEventService`, `EventService.Resubmit`, `AdminEventsController` | `EventApprovalTests`, `EventApprovalEndpointsTests` |
| FR-26 (Temel duyuru paylaşımı) | `AnnouncementService`, `PresidentAnnouncementsController`, `AnnouncementsController` | `AnnouncementServiceTests` |
| FR-31 (Etkinlik sonuç raporu) | `EventService.Results` | `EventResultTests` |
| FR-19, BR-07 (Hatalı kayıt düzeltme/iptal, fiziksel silme yok) | `AdminEventService.Corrections`, `MembershipService.Cancellation`, `AppDbContext` | `EventCorrectionTests`, `MembershipCancellationTests`, `DataIntegrityTests` |
| DR-10 (Akademik dönem çözümleme) | `AcademicTermResolver` | `AcademicTermResolverTests` |
| NFR-01, NFR-10, Bölüm 5.3 (Örnek veri, performans, T.C. kimlik yokluğu) | `DbInitializer`, `SampleDataSeeder` | `SampleDataTests`, `AuthServiceTests` |

## 8. Frontend ve Veritabanı Ekipleri İçin Entegrasyon Notları

### Frontend (React)
- Tüm uç noktalar `/api` altındadır; JSON alan adları camelCase, tarihler **UTC** (`...Z`), durumlar metin (`"Pending"`) +
  Türkçe gösterim alanı (`statusText`).
- Oturum **cookie** ile tutulur (`otys.auth`, HttpOnly). Token saklanmaz; her istek çerezle gönderilmelidir:
  `fetch(url, { credentials: "include" })` veya axios `withCredentials: true`.
- Giriş iki adımlıdır: `POST /api/auth/login` yanıtı `status: "KvkkConsentRequired"` ise `kvkk.text` gösterilir, kullanıcı
  onaylayınca aynı istek `kvkkAccepted: true, kvkkVersion: kvkk.version` ile tekrar gönderilir. Rol bilgisi yanıttaki `user.roles`'tadır.
- Hata gövdesi her zaman `{ status, code, message, errors? }`; kullanıcıya `message`, alan altına `errors[alan]` gösterilir.
  401 → giriş ekranına yönlendir, 403 → yetki uyarısı.
- Geliştirmede en kolayı Vite proxy'sidir (`/api` → `https://localhost:7270`, `secure: false`); böylece istekler aynı
  kökenden gider ve çerez sorunsuz çalışır. Proxy kullanılmazsa ön yüz adresi `Cors:AllowedOrigins`'e eklenmeli ve ön yüz
  de HTTPS'te çalışmalıdır (çerez `Secure`). Canlı ortamda ön yüz ve API **aynı site** üzerinden yayınlanmalıdır (ör. ters vekil ile `/api` → backend); çerez ayarı varsayılan `Lax` kalır. `Auth:CookieSameSite=None` CSRF riskini açtığı için backend ekibine danışmadan kullanılmamalıdır.
- Uç nokta sözleşmesi Development ortamında `/openapi/v1.json` adresindedir.

### Veritabanı (MS SQL Server)
- Şema **EF Core Code First** ile üretilir: tablolar `src/StudentCommunity.DataAccess/Migrations` altındaki migration'lardan
  oluşur; tablolar elle oluşturulmaz/değiştirilmez, şema değişikliği backend'de yeni migration ile yapılır.
- Bağlantı dizesi koda yazılmaz; ortam değişkeniyle verilir: `ConnectionStrings__DefaultConnection`.
- Şemayı kurmanın iki yolu:
  1. Uygulama açılışta migration'ları kendisi uygular (`Database:ApplyMigrationsOnStartup = true`, varsayılan).
  2. DBA için SQL betiği: `dotnet tool restore` →
     `dotnet ef migrations script --idempotent -o schema.sql --project src/StudentCommunity.DataAccess --startup-project src/StudentCommunity.WebAPI`
     (veya doğrudan uygulamak için `dotnet ef database update --connection "<bağlantı dizesi>" ...`).
- Kayıtlar fiziksel olarak silinmez (BR-07), `AuditLogs` tablosu değiştirilmez; veritabanında **cascade delete** veya
  silme tetikleyicisi eklenmemelidir.
- Günlük otomatik yedekleme ve geri yükleme (NFR-06) veritabanı tarafının sorumluluğundadır; backend yedek almaz.
- Örnek veri yalnızca test ortamı içindir (`Seed:SampleData = true` ve `Seed:DefaultPassword`); canlı ortamda `false` kalır.

### Ekran taslağı (Balsamiq) ile farklar — bu sürümde backend'de olmayanlar
Taslaktaki bazı öğeler Gereksinim Raporu v1.16'da kapsam dışıdır veya veri modelinde yoktur; ön yüz bunları göstermemeli
ya da aşağıdaki şekilde uyarlamalıdır:

| Taslaktaki öğe | Durum |
|---|---|
| Giriş ekranında "Kayıt Ol" | Yok. Hesaplar kurulumda tanımlanır (Rapor 1.3, FR-14 sonraki sürüm). |
| Kulüp listesinde "Kulüp ara" ve "Kategori" filtresi | Arama sonraki sürümde (FR-02 notu); kategori alanı veri modelinde yok (DR-02). Liste tek seferde döner, ön yüz istemci tarafında ada göre süzebilir. |
| Kulüp kapak/logo görseli, etkinlik afişi | Veri modelinde yok. |
| Kulüp detayında "Başkan Yardımcısı" (yönetim kurulu) | Detayda yalnızca başkan adı (`presidentName`) döner (FR-03). Yönetim ekibi başkan panelindedir (FR-13). |
| Etkinlikte "Kontenjan", "Konuşmacılar", "Etkinliğe Katıl / Bilet Al", QR bilet, "PDF İndir", "Katıldığım Etkinlikler & Biletlerim" | Yok. Etkinlik kaydı / QR yoklama sonraki sürümde (Rapor 1.3). |
| Üyelik başvuru formundaki "Sınıf" ve "Motivasyon mektubu" | Yok (DR-01/DR-03, KVKK veri en azlığı, AK-09). Başvuru tek istekle yapılır; ad, öğrenci no, bölüm hesaptan gelir (`/api/auth/me`). |
| Yeni etkinlikte tek "Etkinlik Tarihi" | **Başlangıç ve bitiş zamanı** ikisi de zorunludur (FR-23); bitiş başlangıçtan sonra olmalı. |
| "Etkinlik onay için topluluk danışmanına iletildi" | Onayı **Süper Admin** verir (FR-24) ve yalnızca `Features:EventApprovalEnabled = true` iken; kapalıysa etkinlik doğrudan yayımlanır. |
| Başvuru reddetme | Taslakta gerekçe alanı yok; **ret gerekçesi zorunludur** (BR-04), ön yüz gerekçe kutusu eklemeli. |
| "Başvuru Reddedildi" ekranındaki "onaylanmıştır" metni | Taslaktaki metin hatası; ret ekranı ret gerekçesini göstermeli. |
| Topluluk yönetim listesinde sayfalama | API tüm listeyi döner (50 topluluk); sayfalama ön yüzde yapılır. |

Taslakta ekranı olmayan ama backend'de hazır olanlar: Süper Admin etkinlik onay kuyruğu (`/api/admin/events/pending`),
duyuru oluşturma, yönetim ekibi, başvuru üst sınırı ayarı, etkinlik sonuç raporu, hatalı kayıt düzeltme/iptal, parola değiştirme.
