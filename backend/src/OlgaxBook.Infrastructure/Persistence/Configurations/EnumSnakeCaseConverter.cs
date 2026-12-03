using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

/// <summary>
/// Converts C# PascalCase enum names to lowercase snake_case database values.
/// Example: PublicBooking -> public_booking.
/// </summary>
public sealed class EnumSnakeCaseConverter<TEnum>
    : ValueConverter<TEnum, string>
    where TEnum : struct, Enum
{
    public EnumSnakeCaseConverter()
        : base(
            value => ToSnakeCase(value.ToString()),
            value => FromSnakeCase(value))
    {
    }

    private static string ToSnakeCase(string value)
    {
        var result = new StringBuilder();

        for (var i = 0; i < value.Length; i++)
        {
            var current = value[i];

            if (char.IsUpper(current) && i > 0)
            {
                result.Append('_');
            }

            result.Append(char.ToLowerInvariant(current));
        }

        return result.ToString();
    }

    private static TEnum FromSnakeCase(string value)
    {
        var pascalCase = string.Concat(
            value.Split('_', StringSplitOptions.RemoveEmptyEntries)
                .Select(part =>
                    char.ToUpperInvariant(part[0]) +
                    part[1..].ToLowerInvariant()));

        if (Enum.TryParse<TEnum>(pascalCase, out var result) &&
            Enum.IsDefined(result))
        {
            return result;
        }

        throw new InvalidOperationException(
            $"Unknown {typeof(TEnum).Name} database value: '{value}'.");
    }
}
