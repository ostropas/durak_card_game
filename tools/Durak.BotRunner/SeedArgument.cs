using Durak.Domain;

namespace Durak.BotRunner;

internal static class SeedArgument
{
    private const string Option = "--seed";

    public static bool TryParse(string[] args, out byte[]? seed)
    {
        seed = null;
        if (args.Length == 0)
        {
            return true;
        }

        if (args is not [Option, var text] || text.Length != SeededRandomSource.SeedLength * 2 || !text.All(char.IsAsciiHexDigit))
        {
            return false;
        }

        seed = Convert.FromHexString(text);
        return true;
    }
}
