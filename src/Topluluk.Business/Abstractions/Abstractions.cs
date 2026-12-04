namespace Topluluk.Business.Abstractions;

/// <summary>Oturumdaki kullanıcı (Abidin). Controller [Authorize] ile korunduğundan servislerde UserId doludur.</summary>
public interface ICurrentUser
{
    int? UserId { get; }
    bool IsInRole(string role);
}

/// <summary>BR-09: kullanıcı "Topluluk Başkanı" rolünde VE bu toplulukta DR-11 aktif atamasına sahip mi? (Abidin)</summary>
public interface ICommunityAccessGuard
{
    Task<bool> IsActivePresidentAsync(int communityId, CancellationToken ct = default);
}

/// <summary>
/// NFR-07 / DR-08 işlem günlüğü (Abidin). Sözleşme: Add yalnızca kaydı bağlama ekler, SaveChanges ÇAĞIRMAZ;
/// böylece günlük, işlemin kendisiyle aynı SaveChanges içinde yazılır.
/// </summary>
public interface IAuditLogger
{
    void Add(int userId, string action, string targetEntity, int targetId, string result, string? reason = null);
}

/// <summary>FR-21 (Olsa İyi) genişleme noktası. Sınır aşılırsa BusinessRuleException atar.</summary>
public interface IApplicationLimitPolicy
{
    Task EnsureCanApplyAsync(int userId, CancellationToken ct = default);
}
