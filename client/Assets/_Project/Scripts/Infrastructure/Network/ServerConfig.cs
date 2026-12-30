using System;
using UnityEngine;

namespace Durak.Client.Infrastructure.Network
{
    [CreateAssetMenu(menuName = "Durak/Server Config", fileName = "ServerConfig")]
    public sealed class ServerConfig : ScriptableObject
    {
        [SerializeField] private string _localRealtimeUrl;
        [SerializeField] private string _cloudRealtimeUrl;

        public Uri RealtimeUrl => new(UsesCloud ? _cloudRealtimeUrl : _localRealtimeUrl);

#if UNITY_EDITOR
        private static bool UsesCloud => EditorServerChoice.UsesCloud;
#else
        private static bool UsesCloud => !Debug.isDebugBuild;
#endif

        public Uri ApiUrl(string path)
        {
            var realtime = RealtimeUrl;
            var scheme = realtime.Scheme == "wss" ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
            return new Uri($"{scheme}://{realtime.Authority}{path}");
        }
    }
}
