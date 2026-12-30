using System.Globalization;

namespace Durak.Client.UI.Widgets
{
    public static class AmountFormat
    {
        public static string Grouped(long amount) =>
            amount.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '\u00A0');
    }
}
