using System;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class ApiRefusalException : Exception
    {
        public ApiRefusalException(long statusCode, string message, Exception innerException = null) : base(message, innerException)
        {
            StatusCode = statusCode;
        }

        public long StatusCode { get; }
    }
}
