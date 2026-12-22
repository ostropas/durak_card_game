using System.Security.Cryptography;
using Durak.BotRunner;
using Durak.Domain;

if (!SeedArgument.TryParse(args, out var seed))
{
    Console.Error.WriteLine("Usage: Durak.BotRunner [--seed <64 hex characters>]");
    return 2;
}

BotMatch.Play(seed ?? RandomNumberGenerator.GetBytes(SeededRandomSource.SeedLength), Console.Out);
return 0;
