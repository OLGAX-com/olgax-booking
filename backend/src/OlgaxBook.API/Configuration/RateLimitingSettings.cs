namespace OlgaxBook.API.Configuration;

public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";
    public const string AuthPolicyName = "auth";
    public const string PublicPolicyName = "public";

    public bool Enabled { get; init; } = true;
    public int PermitLimit { get; init; } = 300;
    public int WindowSeconds { get; init; } = 60;
    public int QueueLimit { get; init; }

    public RateLimitPolicySettings Auth { get; init; } = new()
    {
        PermitLimit = 10,
        WindowSeconds = 60,
        QueueLimit = 0
    };

    public RateLimitPolicySettings Public { get; init; } = new()
    {
        PermitLimit = 60,
        WindowSeconds = 60,
        QueueLimit = 0
    };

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

        if (Auth is null)
        {
            throw new InvalidOperationException(
                "RateLimiting:Auth configuration section must not be null.");
        }

        if (Public is null)
        {
            throw new InvalidOperationException(
                "RateLimiting:Public configuration section must not be null.");
        }

        Auth.Validate($"{SectionName}:Auth");
        Public.Validate($"{SectionName}:Public");
    }
}

public sealed class RateLimitPolicySettings
{
    public int PermitLimit { get; init; } = 60;
    public int WindowSeconds { get; init; } = 60;
    public int QueueLimit { get; init; }

    public void Validate(string sectionPath)
    {
        if (PermitLimit < 1)
        {
            throw new InvalidOperationException(
                $"{sectionPath}:PermitLimit must be greater than or equal to 1.");
        }

        if (WindowSeconds < 1)
        {
            throw new InvalidOperationException(
                $"{sectionPath}:WindowSeconds must be greater than or equal to 1.");
        }

        if (QueueLimit < 0)
        {
            throw new InvalidOperationException(
                $"{sectionPath}:QueueLimit must be greater than or equal to 0.");
        }
    }
}

