using Durak.Client.Infrastructure.Network;
using UnityEditor;

namespace Durak.Client.Editor.Network
{
    public static class ServerMenu
    {
        private const string LocalPath = "Durak/Server/Local";
        private const string CloudPath = "Durak/Server/Cloud";

        [MenuItem(LocalPath)]
        private static void UseLocal() => EditorServerChoice.UsesCloud = false;

        [MenuItem(CloudPath)]
        private static void UseCloud() => EditorServerChoice.UsesCloud = true;

        [MenuItem(LocalPath, true)]
        private static bool ValidateLocal() => Validate(LocalPath, !EditorServerChoice.UsesCloud);

        [MenuItem(CloudPath, true)]
        private static bool ValidateCloud() => Validate(CloudPath, EditorServerChoice.UsesCloud);

        private static bool Validate(string path, bool chosen)
        {
            Menu.SetChecked(path, chosen);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
