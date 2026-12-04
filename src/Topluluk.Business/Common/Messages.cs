namespace Topluluk.Business.Common;

/// <summary>Kullanıcıya dönen tüm mesajlar. Kabul ölçütü metinleri rapordaki ilgili FR ile birebir aynıdır.</summary>
public static class Messages
{
    // FR-04 / UC-01
    public const string ApplicationReceived = "Üyelik başvurunuz alınmıştır";
    public const string DuplicateApplication = "Bu toplulukta zaten başvurunuz/üyeliğiniz bulunuyor";
    public const string CommunityNotAcceptingApplications = "Bu topluluk şu anda aktif olmadığı için yeni üyelik başvurusu kabul etmemektedir";
    public const string ApplicationTechnicalError = "Başvurunuz teknik bir hata nedeniyle tamamlanamadı, lütfen tekrar deneyiniz";

    // FR-05
    public const string NoApplicationsYet = "Henüz herhangi bir topluluğa üyelik başvurunuz bulunmamaktadır";

    // FR-10
    public const string NoPendingApplications = "Bekleyen başvuru bulunmamaktadır";

    // FR-11
    public const string RejectionReasonRequired = "Ret gerekçesi zorunludur";
    public const string ApplicationAlreadyDecided = "Bu başvuru zaten sonuçlandırılmış";
    public const string CommunityPassiveCannotDecide = "Topluluk pasif durumda olduğundan başvuru değerlendirilemez";

    // FR-12
    public const string NoOtherActiveMembers = "Topluluğun henüz başka aktif üyesi bulunmamaktadır";

    // Raporda birebir metni olmayan, ekip önerisi mesajlar
    public const string RejectionReasonTooLong = "Ret gerekçesi en fazla 500 karakter olabilir";
    public const string ApplicationApproved = "Başvuru onaylandı";
    public const string ApplicationRejected = "Başvuru reddedildi";
    public const string Forbidden = "Bu işlem için yetkiniz bulunmamaktadır";
    public const string CommunityNotFound = "Topluluk bulunamadı";
    public const string ApplicationNotFound = "Başvuru bulunamadı";
    public const string NoAcademicTerm = "Tanımlı akademik dönem bulunmadığından üyelik oluşturulamadı";
    public const string TechnicalError = "İşleminiz teknik bir hata nedeniyle tamamlanamadı, lütfen tekrar deneyiniz";
}

/// <summary>GEÇİCİ — Rol adları Abidin'in kimlik modülüyle eşleştirilecek.</summary>
public static class Roles
{
    public const string Student = "Öğrenci";
    public const string President = "Topluluk Başkanı";
    public const string SuperAdmin = "Süper Admin";
}
