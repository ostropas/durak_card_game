#if UNITY_EDITOR
using UnityEditor;

namespace Durak.Client.Infrastructure.Network
{
    public static class EditorServerChoice
    {
        private const string UsesCloudKey = "Durak.Server.UsesCloud";

        public static bool UsesCloud
        {
            get => EditorPrefs.GetBool(UsesCloudKey, false);
            set => EditorPrefs.SetBool(UsesCloudKey, value);
        }
    }
}
#endif
