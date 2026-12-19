using System.Text;

namespace Diva.Zengin.Converters;

internal static class ShiftJis
{
    static ShiftJis()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding = Encoding.GetEncoding("shift_jis");
    }

    public static Encoding Encoding { get; }
}
