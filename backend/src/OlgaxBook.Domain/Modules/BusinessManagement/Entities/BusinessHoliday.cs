using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.BusinessManagement.Entities;

public class BusinessHoliday : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public DateOnly Date { get; set; }
    public string? Name { get; set; }

    public Business Business { get; set; } = null!;
}

