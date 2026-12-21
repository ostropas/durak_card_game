using System;

namespace Durak.Client.Core.Randomness
{
    public sealed class SystemRandom : IRandom
    {
        private readonly Random _random = new();

        public int Next(int maxExclusive) => _random.Next(maxExclusive);
    }
}
