namespace StudentCommunity.Business.Exceptions;

public static class ErrorMessages
{
    public const string ValidationFailed = "Girilen bilgiler geçersiz.";
    public const string InvalidCredentials = "Kullanıcı bilgileri hatalı veya hesabınız aktif değil.";
    public const string Unauthorized = "Bu işlem için oturum açmanız gerekiyor.";
    public const string Forbidden = "Bu işlem için yetkiniz bulunmamaktadır.";
    public const string FeatureDisabled = "Bu özellik bu kurulumda etkin değil.";
    public const string CommunityNotFound = "Topluluk bulunamadı.";
    public const string CommunityNotActive = "Bu topluluk şu anda aktif değildir.";
    public const string ApplicationNotFound = "Başvuru bulunamadı.";
    public const string EventNotFound = "Etkinlik bulunamadı.";
    public const string UserNotFound = "Kullanıcı bulunamadı.";
    public const string MembershipNotFound = "Üyelik bulunamadı.";
    public const string TeamRoleNotFound = "Yönetim ekibi görevi bulunamadı.";
    public const string NoManagedCommunity = "Yönettiğiniz aktif bir topluluk bulunmamaktadır.";
    public const string CommunityNotAccepting = "Bu topluluk şu anda aktif olmadığı için yeni üyelik başvurusu kabul etmemektedir.";
    public const string DuplicateApplication = "Bu toplulukta zaten bekleyen bir başvurunuz veya aktif üyeliğiniz bulunmaktadır.";
    public const string ApplicationLimitReached = "Maksimum başvuru/üyelik sınırına ulaşıldı.";
    public const string CommunityPassiveCannotEvaluate = "Topluluk pasif durumda olduğundan başvuru değerlendirilemez.";
    public const string ApplicationAlreadyDecided = "Bu başvuru zaten sonuçlandırılmış.";
    public const string CommunityPassive = "Topluluk pasif durumda olduğundan bu işlem yapılamaz.";
    public const string CommunityNameExists = "Bu adla kayıtlı bir topluluk zaten bulunmaktadır.";
    public const string CommunityAlreadyPassive = "Topluluk zaten pasif durumda.";
    public const string CommunityAlreadyActive = "Topluluk zaten aktif durumda.";
    public const string PresidentNotEligible = "Seçilen kullanıcı başkan olarak atanamaz: hesap aktif değil veya öğrenci rolüne sahip değil.";
    public const string PresidentAlreadyAssigned = "Seçilen öğrenci başka bir topluluğun aktif başkanıdır.";
    public const string PresidentNotMember = "Seçilen öğrenci topluluğun aktif üyesi değil.";
    public const string AlreadyPresident = "Seçilen öğrenci zaten bu topluluğun başkanı.";
    public const string NoActivePresident = "Topluluğun aktif bir başkanı bulunmamaktadır.";
    public const string OnlyActiveMembers = "Sadece aktif üyeler eklenebilir.";
    public const string AlreadyInTeam = "Bu üye zaten yönetim ekibinde görevli.";
    public const string TeamRoleAlreadyEnded = "Bu görev zaten sona ermiş.";
    public const string MembershipNotActive = "Üyelik aktif değil.";
    public const string MembershipIsPresident = "Başkanın üyeliği ancak görevden alındıktan sonra iptal edilebilir.";
    public const string EventNotPending = "Etkinlik onay beklemiyor.";
    public const string EventNotRejected = "Yalnızca reddedilen etkinlik düzenlenip yeniden onaya gönderilebilir.";
    public const string EventNotCompleted = "Sonuç raporu yalnızca tamamlanan etkinlikler için kaydedilebilir.";
    public const string ResultAlreadyRecorded = "Bu etkinlik için sonuç raporu zaten kaydedilmiş.";
    public const string EventNotCorrectable = "Yalnızca yayımlanmış veya onay bekleyen etkinlik düzeltilebilir/iptal edilebilir.";
    public const string ConcurrencyConflict = "Kayıt başka bir işlem tarafından değiştirildi. Lütfen sayfayı yenileyiniz.";
    public const string RejectionReasonRequired = "Ret gerekçesi zorunludur.";
    public const string ReasonRequired = "Gerekçe zorunludur.";
    public const string TitleRequired = "Görev unvanı zorunludur.";
    public const string EventStartInPast = "Etkinlik başlangıç zamanı geçmiş bir tarih olamaz.";
    public const string EventEndBeforeStart = "Bitiş zamanı başlangıç zamanından sonra olmalıdır.";
    public const string AnnouncementEndBeforeStart = "Yayım bitiş tarihi başlangıç tarihinden sonra olmalıdır.";
    public const string InvalidLimit = "Sınır değeri 1 veya daha büyük bir tam sayı olmalıdır.";
    public const string PasswordConfirmationMismatch = "Yeni parola ile tekrarı eşleşmiyor.";
    public const string PasswordSameAsOld = "Yeni parola mevcut parolayla aynı olamaz.";
    public const string CurrentPasswordInvalid = "Mevcut parola hatalı.";
    public const string PasswordPolicyViolation = "Yeni parola en az 8 karakter olmalı; büyük harf, küçük harf, rakam ve özel karakter içermelidir.";
    public const string InternalError = "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyiniz.";
    public const string ApplicantAlreadyMember = "Başvuru sahibi bu topluluğun zaten aktif üyesi; başvuru onaylanamaz, gerekçeyle reddedilebilir.";
    public const string DataConflict = "İşlem mevcut kayıtlarla çakıştığı için tamamlanamadı. Lütfen sayfayı yenileyip tekrar deneyiniz.";

    public static string LimitBelowCurrentUsage(int studentCount) =>
        $"Yeni sınır {studentCount} öğrencinin mevcut başvuru/üyelik toplamının altında kalıyor.";
}
