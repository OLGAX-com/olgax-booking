namespace OlgaxBook.API.Configuration;

public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; init; } = true;
    public int PermitLimit { get; init; } = 300;
    public int WindowSeconds { get; init; } = 60;
    public int QueueLimit { get; init; }

    public void Validate()
    {
        if (PermitLimit < 1)
        {
            throw new InvalidOperationException(
                "RateLimiting:PermitLimit must be greater than or equal to 1.");
        }

        if (WindowSeconds < 1)
        {
            throw new InvalidOperationException(
                "RateLimiting:WindowSeconds must be greater than or equal to 1.");
        }

        if (QueueLimit < 0)
        {
            throw new InvalidOperationException(
                "RateLimiting:QueueLimit must be greater than or equal to 0.");
        }
    }
}

