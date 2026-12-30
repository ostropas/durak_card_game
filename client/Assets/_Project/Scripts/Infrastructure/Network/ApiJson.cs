using Newtonsoft.Json;

namespace Durak.Client.Infrastructure.Network
{
    public static class ApiJson
    {
        public static T Read<T>(string body) => JsonConvert.DeserializeObject<T>(body);
    }
}
