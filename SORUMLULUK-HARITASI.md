# Backend Sorumluluk Haritası

Kod katmanlara göre (`Entities → DataAccess → Business → WebAPI`) duruyor; kimin neyi yazdığı bu tabloda.
Bu depoda her kişinin dosyaları ayrı klasörde: `backend/Mahmut/`, `backend/Abidin/`, `backend/Burak/`, `backend/Yusuf/` (içlerinde aynı `src/`, `tests/` düzeni).
Bir dosyayı değiştirmek istersen: dosyayı aşağıda bul → sahibine haber ver → `main`'den dal aç → PR'ı sahibine onaylat.

**Yol kısaltmaları:** `B` = `backend/src/StudentCommunity.Business/` · `W` = `backend/src/StudentCommunity.WebAPI/` ·
`BT` = `backend/tests/StudentCommunity.Business.Tests/` · `WT` = `backend/tests/StudentCommunity.WebAPI.Tests/`

**Durum:** ✅ `main`'de · 🟢 PR açık · ⏳ henüz eklenmedi (9 Aralık 2026 itibarıyla)

---

## Abidin Işık Yılmazer — kimlik, güvenlik, yetki

| Gereksinim | Adım | Dosyalar | Durum |
|---|---|---|---|
| NFR-02 HTTPS, parola hashing | 2 | `B/IdentityConfiguration.cs`, `W/Extensions/SecurityExtensions.cs`, `BT/Infrastructure/*`, `BT/PasswordHashingTests.cs`, `WT/Infrastructure/*`, `WT/SecurityTests.cs` | ✅ |
| NFR-07 Kritik işlem loglama | 3 | `B/Services/AuditLogger.cs`, `BT/AuditLoggerTests.cs` | ✅ |
| FR-09, NFR-03, BR-09 Yetki kontrolü | 4 | `B/Services/PresidentAccessService.cs`, `B/Dtos/Common/ManagedCommunityDto.cs`, `BT/PresidentAccessServiceTests.cs` | ✅ |
| NFR-04 Doğrulama soyutlaması | 5 | `B/Services/StudentVerificationService.cs`, `BT/StudentVerificationServiceTests.cs` | ✅ |
| FR-01 Giriş ve KVKK onayı | 6 | `B/Services/AuthService.cs`, `B/Dtos/Auth/AuthDtos.cs`, `W/Controllers/AuthController.cs`, `BT/AuthServiceTests.cs`, `WT/AuthEndpointsTests.cs`, `WT/StartupTests.cs`, `WT/VerificationAbstractionTests.cs` | ⏳ |
| FR-09 Başkan paneli | 25 | `B/Services/PresidentDashboardService.cs`, `B/Dtos/President/PresidentDtos.cs`, `W/Controllers/PresidentPanelController.cs`, `BT/PresidentDashboardServiceTests.cs` | ⏳ |
| FR-31 Etkinlik sonuç raporu | 31 | `B/Services/EventService.Results.cs`, `B/Dtos/Events/EventResultRequest.cs`, `W/Controllers/PresidentEventsController.Result.cs`, `BT/EventResultTests.cs` | ⏳ |
| FR-22 Parola değiştirme | 33 | `B/Services/PasswordService.cs`, `B/Dtos/Auth/PasswordDtos.cs`, `W/Controllers/PasswordController.cs`, `BT/PasswordServiceTests.cs`, `WT/PasswordEndpointsTests.cs` | ⏳ |
| NFR-01 Performans testi (PT-01) | 34 | `WT/SampleDataTests.cs`, `BT/SampleDataSeederTests.cs` | ⏳ |
| NFR-03 Yetki testleri (ST-02) | 35 | `WT/AuthorizationTests.cs` | ⏳ |

## Ahmet Yusuf Göçer — iskelet, topluluk listesi/detayı, etkinlikler

| Gereksinim | Adım | Dosyalar | Durum |
|---|---|---|---|
| Ortak iskelet, veri modeli, NFR-08 hata modeli | 1 | `src/StudentCommunity.Entities/`, `src/StudentCommunity.DataAccess/`, `W/Program.cs`, `W/Middleware/GlobalExceptionHandler.cs`, `W/Errors/*`, `B/Exceptions/*`, `B/Options/*`, csproj/sln dosyaları | ✅ |
| NFR-08 Hata yönetimi testleri | 7 | `WT/ErrorHandlingTests.cs`, `BT/AcademicTermResolverTests.cs` | ⏳ |
| FR-02 Aktif toplulukları listeleme | 8 | `B/Services/CommunityQueryService.cs`, `B/Dtos/Communities/CommunityListItemDto.cs`, `W/Controllers/CommunitiesController.cs`, `BT/CommunityListTests.cs` | 🟢 #13 |
| FR-25, BR-08 Etkinlik otomatik "Tamamlandı" | 10 | `B/Services/EventService.cs`, `B/Services/EventQueryService.cs`, `B/Dtos/Events/EventPublicDtos.cs`, `W/BackgroundServices/EventCompletionBackgroundService.cs`, `W/Controllers/EventsController.cs`, `BT/EventLifecycleTests.cs` | ⏳ |
| FR-03 Topluluk detay sayfası | 11 | `B/Services/CommunityDetailService.cs`, `B/Dtos/Communities/CommunityDetailDtos.cs`, `B/Dtos/Announcements/AnnouncementDto.cs`, `W/Controllers/CommunityDetailController.cs`, `BT/CommunityDetailTests.cs` | ⏳ |
| FR-23 Etkinlik oluşturma | 22 | `B/Services/EventService.President.cs`, `B/Common/EventValidator.cs`, `B/Dtos/Events/PresidentEventDtos.cs`, `W/Controllers/PresidentEventsController.cs`, `BT/EventCreationTests.cs`, `WT/EventEndpointsTests.cs` | ⏳ |
| FR-24, BR-03 Etkinlik onay/ret | 23 | `B/Services/EventService.Resubmit.cs`, `B/Services/AdminEventService.cs`, `W/Controllers/PresidentEventsController.Resubmit.cs`, `W/Controllers/AdminEventsController.cs`, `BT/EventApprovalTests.cs`, `WT/EventApprovalEndpointsTests.cs` | ⏳ |
| Uçtan uca etkinlik akışı | 26 | `WT/EndToEndEventFlowTests.cs` | ⏳ |
| FR-19, BR-07 Hatalı kayıt düzeltme | 32 | `B/Services/AdminEventService.Corrections.cs`, `B/Services/MembershipService.Cancellation.cs`, `B/Dtos/Events/EventCorrectionRequest.cs`, `W/Controllers/AdminEventsController.Corrections.cs`, `W/Controllers/AdminMembershipsController.cs`, `BT/EventCorrectionTests.cs`, `BT/MembershipCancellationTests.cs`, `BT/DataIntegrityTests.cs` | ⏳ |
| README | 36 | `backend/README.md` | ⏳ |

## Burak Yıldırım — topluluk yönetimi (Süper Admin), duyurular

| Gereksinim | Adım | Dosyalar | Durum |
|---|---|---|---|
| FR-16 Topluluk oluşturma/güncelleme | 12 | `B/Services/CommunityAdminService.cs`, `B/Dtos/Admin/AdminCommunityDtos.cs`, `B/Dtos/Events/AdminEventDto.cs`, `W/Controllers/AdminCommunitiesController.cs`, `W/Controllers/AdminDashboardController.cs`, `BT/CommunityAdminServiceTests.cs`, `WT/AdminCommunitiesEndpointsTests.cs` | ⏳ |
| FR-15, BR-10 Başkan atama/görevden alma | 13 | `B/Services/CommunityAdminService.Presidents.cs`, `B/Dtos/Admin/AssignPresidentRequest.cs`, `W/Controllers/AdminCommunitiesController.Presidents.cs`, `BT/PresidentAssignmentTests.cs` | ⏳ |
| FR-17, BR-06, BR-11 Pasife alma/aktifleştirme | 14 | `B/Services/CommunityAdminService.Status.cs`, `W/Controllers/AdminCommunitiesController.Status.cs`, `BT/CommunityStatusTests.cs`, `WT/AdminCommunityLifecycleEndpointsTests.cs` | ⏳ |
| NFR-11 Başvuru/karar zaman kaydı | 19 | `BT/ApplicationTimingTests.cs` | ⏳ |
| Uçtan uca pasife alma akışı | 21 | `WT/EndToEndCommunityStatusFlowTests.cs` | ⏳ |
| FR-26 Temel duyuru paylaşımı | 24 | `B/Services/AnnouncementService.cs`, `B/Dtos/Announcements/AnnouncementDtos.cs`, `W/Controllers/PresidentAnnouncementsController.cs`, `W/Controllers/AnnouncementsController.cs`, `BT/AnnouncementServiceTests.cs` | ⏳ |
| FR-06 Üyelik geçmişi | 28 | `B/Services/MembershipService.History.cs`, `B/Dtos/Memberships/MyMembershipsDtos.cs`, `W/Controllers/MyMembershipsController.cs`, `BT/MyMembershipsTests.cs` | ⏳ |

## Mahmut Karakuzu — üyelik başvuruları, üyeler, yönetim ekibi

| Gereksinim | Adım | Dosyalar | Durum |
|---|---|---|---|
| FR-21, BR-01 Başvuru üst sınırı kuralı | 9 | `B/Services/SettingsService.cs`, `B/Dtos/Settings/ApplicationLimitDto.cs`, `BT/ApplicationLimitRuleTests.cs` | ✅ #12 |
| FR-04 Üyelik başvurusu | 15 | `B/Services/ApplicationService.cs`, `B/Dtos/Applications/MyApplicationDto.cs`, `W/Controllers/CommunityApplicationsController.cs`, `BT/ApplyTests.cs` | ⏳ |
| FR-05 "Başvurularım" | 16 | `B/Services/ApplicationService.Mine.cs`, `W/Controllers/MyApplicationsController.cs`, `BT/MyApplicationsTests.cs` | ⏳ |
| FR-10 Bekleyen başvurular | 17 | `B/Services/ApplicationService.Review.cs`, `B/Dtos/Applications/ApplicationReviewDtos.cs`, `W/Controllers/PresidentApplicationsController.cs`, `BT/PendingApplicationsTests.cs` | ⏳ |
| FR-11, BR-04 Kabul / gerekçeli ret | 18 | `B/Services/ApplicationService.Decision.cs`, `W/Controllers/PresidentApplicationsController.Decision.cs`, `BT/ApplicationDecisionTests.cs`, `WT/ApplicationEndpointsTests.cs` | ⏳ |
| FR-12 Aktif üye listesi | 20 | `B/Services/MembershipService.cs`, `B/Dtos/Memberships/MemberDto.cs`, `W/Controllers/PresidentMembersController.cs`, `W/Controllers/AdminCommunityMembersController.cs`, `BT/MemberListTests.cs` | ✅ #14 |
| FR-13 Yönetim ekibi | 27 | `B/Services/ManagementTeamService.cs`, `B/Dtos/Memberships/ManagementTeamDtos.cs`, `W/Controllers/PresidentTeamController.cs`, `BT/ManagementTeamTests.cs` | 🟢 #15 |
| Uçtan uca başvuru akışı | 29 | `WT/EndToEndApplicationFlowTests.cs` | ⏳ |
| FR-21 Üst sınır ayarı (Süper Admin) | 30 | `B/Services/SettingsService.Admin.cs`, `B/Dtos/Settings/UpdateApplicationLimitRequest.cs`, `W/Controllers/AdminSettingsController.cs`, `BT/ApplicationLimitSettingTests.cs` | ⏳ |

---

### Dikkat: paylaşılan sınıflar

Bazı servisler birden fazla dosyaya bölünmüş (`partial class`). Dosya kimin, o kısım onun:

- `MembershipService` → `MembershipService.cs` **Mahmut** · `.History.cs` **Burak** · `.Cancellation.cs` **Ahmet**
- `EventService` → `EventService.cs`, `.President.cs`, `.Resubmit.cs` **Ahmet** · `.Results.cs` **Abidin**
- `PresidentEventsController` → ana dosya ve `.Resubmit.cs` **Ahmet** · `.Result.cs` **Abidin**
- `AdminEventService` / `AdminEventsController` → ana dosyalar ve `.Corrections.cs` **Ahmet**
