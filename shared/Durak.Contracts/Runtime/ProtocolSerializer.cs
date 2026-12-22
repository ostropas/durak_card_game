using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>
    /// Serializes protocol messages the same way on both sides. Only generated formatters are used, on the server too,
    /// so a type that IL2CPP could not serialize already fails there.
    /// </summary>
    public static class ProtocolSerializer
    {
        /// <summary>Writes a message as MessagePack.</summary>
        public static byte[] Serialize<T>(T message) =>
            MessagePackSerializer.Serialize(message, MessagePackSerializerOptions.DefaultAot);

        /// <summary>Reads a message.</summary>
        /// <exception cref="MessagePackSerializationException">The bytes are not a valid <typeparamref name="T"/>.</exception>
        public static T Deserialize<T>(ReadOnlySpan<byte> bytes)
        {
            var message = MessagePackSerializer.Deserialize<T>(bytes, MessagePackSerializerOptions.DefaultAot);
            if (message is null)
            {
                throw new MessagePackSerializationException($"Expected {typeof(T).Name}, got nil.");
            }

            return message;
        }
    }
}
