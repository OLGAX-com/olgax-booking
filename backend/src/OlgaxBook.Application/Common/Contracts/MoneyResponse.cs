namespace OlgaxBook.Application.Common.Contracts;

public sealed record MoneyResponse
{
    public decimal Amount { get; }
    public string Currency { get; }

    public MoneyResponse(decimal amount, string currency)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        var normalizedCurrency = currency.Trim().ToUpperInvariant();
        if (normalizedCurrency.Length != 3 || !IsAsciiLetters(normalizedCurrency))
        {
            throw new ArgumentException(
                "Currency must be a valid 3-letter ISO 4217 code.",
                nameof(currency));
        }

        Amount = amount;
        Currency = normalizedCurrency;
    }

    private static bool IsAsciiLetters(string value)
    {
        foreach (var ch in value)
        {
            if (!char.IsAsciiLetter(ch))
            {
                return false;
            }
        }

        return true;
    }
}

