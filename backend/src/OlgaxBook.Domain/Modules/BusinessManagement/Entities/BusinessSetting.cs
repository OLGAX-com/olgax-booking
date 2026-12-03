using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.BusinessManagement.Entities;

public class BusinessSetting : BaseEntity
{
    public Guid BusinessId { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }

    public Business Business { get; set; } = null!;
}

