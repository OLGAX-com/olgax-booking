using OlgaxBook.Domain.Common;

namespace OlgaxBook.Domain.Modules.Platform.Entities;

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid TokenFamilyId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedByTokenId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public RefreshToken? ReplacedByToken { get; set; }
}

