namespace Topluluk.Business.Common;

// HTTP eşlemesi Ahmet Yusuf'un genel hata katmanındadır (NFR-08):
// NotFound → 404, Forbidden → 403, Validation → 400, BusinessRule → 409, Technical → 500.
public abstract class AppException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class NotFoundException(string message) : AppException(message);

public sealed class ForbiddenException(string message = Messages.Forbidden) : AppException(message);

public sealed class ValidationException(string message) : AppException(message);

public sealed class BusinessRuleException(string message) : AppException(message);

/// <summary>Kayıt hatası: kullanıcıya teknik ayrıntısız Türkçe mesaj gider, asıl hata InnerException'da günlüğe yazılır.</summary>
public sealed class TechnicalException(string message, Exception inner) : AppException(message, inner);
