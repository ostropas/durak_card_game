using System;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class ApiRefusalException : Exception
    {
        public ApiRefusalException(string message, Exception innerException = null) : base(message, innerException)
        {
        }
    }
}
