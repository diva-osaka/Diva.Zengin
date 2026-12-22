using System.Text;

namespace Diva.Zengin.Converters;

internal static class ShiftJis
{
    static ShiftJis()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding = Encoding.GetEncoding("shift_jis");
        StrictEncoding = Encoding.GetEncoding("shift_jis", EncoderFallback.ExceptionFallback,
            DecoderFallback.ExceptionFallback);
    }

    public static Encoding Encoding { get; }

    /// <summary>
    /// 不正なバイト列（途中で切れた2バイト文字など）を代替文字にせず、例外とする Shift_JIS。
    /// </summary>
    public static Encoding StrictEncoding { get; }
}
