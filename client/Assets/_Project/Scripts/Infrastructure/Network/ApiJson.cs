using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Durak.Client.Infrastructure.Network
{
    public static class ApiJson
    {
        private static readonly JsonSerializerSettings CamelCase = new() { ContractResolver = new CamelCasePropertyNamesContractResolver() };

        public static T Read<T>(string body) => JsonConvert.DeserializeObject<T>(body);

        public static string Write<T>(T value) => JsonConvert.SerializeObject(value, CamelCase);
    }
}
