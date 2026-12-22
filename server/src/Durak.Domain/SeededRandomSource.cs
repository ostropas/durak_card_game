using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Durak.Domain;

// System.Random would not do here: its sequence can be predicted from its output and may change between .NET versions.
public sealed class SeededRandomSource : IRandomSource
{
    public const int SeedLength = 32;

    private const ulong UInt32Range = 1UL << 32;

    private readonly byte[] _seedAndCounter = new byte[SeedLength + sizeof(ulong)];
    private readonly byte[] _block = new byte[SHA256.HashSizeInBytes];
    private ulong _counter;
    private int _position = SHA256.HashSizeInBytes;

    public SeededRandomSource(ReadOnlySpan<byte> seed)
    {
        if (seed.Length != SeedLength)
        {
            throw new ArgumentException($"A seed is {SeedLength} bytes long.", nameof(seed));
        }

        seed.CopyTo(_seedAndCounter);
    }

    public int NextBelow(int exclusiveMax)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMax);

        var bound = (uint)exclusiveMax;
        var unbiasedRange = UInt32Range / bound * bound;

        uint value;
        do
        {
            value = NextUInt32();
        }
        while (value >= unbiasedRange);

        return (int)(value % bound);
    }

    private uint NextUInt32()
    {
        if (_position == _block.Length)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(_seedAndCounter.AsSpan(SeedLength), _counter++);
            SHA256.HashData(_seedAndCounter, _block);
            _position = 0;
        }

        var value = BinaryPrimitives.ReadUInt32LittleEndian(_block.AsSpan(_position));
        _position += sizeof(uint);
        return value;
    }
}
