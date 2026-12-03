using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.BusinessManagement.Entities;

public class BusinessOperatingHours : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public Business Business { get; set; } = null!;
}

