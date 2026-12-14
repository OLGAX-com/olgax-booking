namespace OlgaxBook.Domain.BusinessManagement;

/// <summary>
/// Business-scoped operational setting key-value record (<c>M5-F04</c>).
/// Unique per <c>(BusinessId, SettingKey)</c>.
/// </summary>
public sealed class BusinessSetting
{
    private BusinessSetting()
    {
    }

    private BusinessSetting(
        Guid id,
        Guid businessId,
        string settingKey,
        string settingValue,
        DateTimeOffset updatedAt)
    {
        Id = id;
        BusinessId = businessId;
        SettingKey = settingKey;
        SettingValue = settingValue;
        UpdatedAt = updatedAt;
    }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string SettingKey { get; private set; } = string.Empty;
    public string SettingValue { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; private set; }

    public static BusinessSetting Create(
        Guid businessId,
        string settingKey,
        string settingValue,
        DateTimeOffset updatedAtUtc)
    {
        if (businessId == Guid.Empty)
        {
            throw new ArgumentException(
                "BusinessId cannot be empty.",
                nameof(businessId));
        }

        if (!BusinessSettingKeys.IsValid(settingKey))
        {
            throw new ArgumentException(
                $"SettingKey '{settingKey}' is not an approved business setting key.",
                nameof(settingKey));
        }

        ArgumentNullException.ThrowIfNull(settingValue);

        return new BusinessSetting(
            Guid.NewGuid(),
            businessId,
            settingKey,
            settingValue,
            updatedAtUtc.ToUniversalTime());
    }

    public bool UpdateValue(string settingValue, DateTimeOffset updatedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(settingValue);

        if (string.Equals(SettingValue, settingValue, StringComparison.Ordinal))
        {
            return false;
        }

        SettingValue = settingValue;
        UpdatedAt = updatedAtUtc.ToUniversalTime();
        return true;
    }
}
