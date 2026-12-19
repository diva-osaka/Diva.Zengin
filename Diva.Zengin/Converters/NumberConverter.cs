using System.Globalization;
using System.Text.RegularExpressions;

namespace Diva.Zengin.Converters;

internal static class NumberConverter
{
    public static T? ConvertFromString<T>(string? text, int count = 1)
    {
        var isNullable = Nullable.GetUnderlyingType(typeof(T)) != null;
        var underlyingType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

        if (string.IsNullOrWhiteSpace(text))
        {
            return isNullable ? default : default(T);
        }

        object convertedValue;
        if (underlyingType.IsEnum)
        {
            convertedValue = int.TryParse(text, out var intValue)
                ? Enum.ToObject(underlyingType, intValue)
                : Enum.Parse(underlyingType, text, true);
        }
        else
        {
            convertedValue = Convert.ChangeType(text, underlyingType, CultureInfo.InvariantCulture);
        }

        return (T?)(isNullable ? Activator.CreateInstance(typeof(T), convertedValue) : convertedValue);
    }

    /// <summary>
    /// 右詰め・残り前「0」の N(count) 文字列に変換する。null の場合は空白を返す。
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">負数、小数、または桁数を超える場合</exception>
    public static string ConvertToString(object? value, int count = 1)
    {
        if (value == null)
            return new string(' ', count);

        var number = value.GetType().IsEnum
            ? Convert.ToDecimal(Convert.ToInt64(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)
            : Convert.ToDecimal(value, CultureInfo.InvariantCulture);

        if (number < 0)
            throw new ArgumentOutOfRangeException(nameof(value), value,
                $"Negative value {value} cannot be represented in an N({count}) field.");

        if (number != decimal.Truncate(number))
            throw new ArgumentOutOfRangeException(nameof(value), value,
                $"Fractional value {value} cannot be represented in an N({count}) field.");

        var result = number.ToString("0", CultureInfo.InvariantCulture);
        if (result.Length > count)
            throw new ArgumentOutOfRangeException(nameof(value), value,
                $"The value {value} exceeds the field length of N({count}).");

        return result.PadLeft(count, '0');
    }

    private static readonly Regex ThousandsSeparatedNumber =
        new(@"^\s*[+-]?[0-9]{1,3}(,[0-9]{3})+\s*$", RegexOptions.CultureInvariant);

    /// <summary>
    /// 文字列版セッター用に、3桁区切りのカンマを検証して取り除く。
    /// カンマを含む場合は正しい3桁区切り（例: "1,000"）のみ許容する。
    /// </summary>
    /// <exception cref="FormatException">カンマの位置が不正な場合（例: "12,34", "1,,2", "123,"）</exception>
    public static string RemoveThousandsSeparators(string value)
    {
        if (!value.Contains(','))
            return value;

        if (!ThousandsSeparatedNumber.IsMatch(value))
            throw new FormatException($"The value '{value}' has invalid thousands separators.");

        return value.Replace(",", "");
    }
}
