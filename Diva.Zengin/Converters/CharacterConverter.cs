namespace Diva.Zengin.Converters;

internal static class CharacterConverter
{
    public static string? ConvertFromString(string? text, bool nullable = false)
    {
        // 空白/null 以外の場合は、TrimEnd() して返す。
        var value = text?.TrimEnd();
        if (!string.IsNullOrWhiteSpace(value))
            return value;

        // null 許容の場合は、 null を返す（任意項目を想定）。それ以外の場合は "" を返す。
        return nullable ? null : "";
    }

    /// <summary>
    /// 左詰め・残りスペースの C(count) 文字列に変換する。
    /// 桁数は Shift_JIS のバイト数で数える。
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">桁数を超える場合</exception>
    public static string ConvertToString(object? value, int count = 1)
    {
        var text = value?.ToString() ?? "";
        var byteCount = ShiftJis.Encoding.GetByteCount(text);
        if (byteCount > count)
            throw new ArgumentOutOfRangeException(nameof(value), text,
                $"The value '{text}' is {byteCount} bytes in Shift_JIS, which exceeds the field length of {count}.");

        return text + new string(' ', count - byteCount);
    }
}
