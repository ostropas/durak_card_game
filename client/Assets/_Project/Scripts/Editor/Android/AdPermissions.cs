using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor.Android;

namespace Durak.Client.Editor.Android
{
    // Google Analytics comes with the Firebase SDK and declares these. The game shows no ads.
    public sealed class AdPermissions : IPostGenerateGradleAndroidProject
    {
        public static readonly IReadOnlyList<string> Removed = new[]
        {
            "com.google.android.gms.permission.AD_ID",
            "android.permission.ACCESS_ADSERVICES_AD_ID",
            "android.permission.ACCESS_ADSERVICES_ATTRIBUTION"
        };

        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        private const string ToolsNamespace = "http://schemas.android.com/tools";

        public int callbackOrder => 0;

        // The application's own manifest wins over every library, so the removal belongs in the launcher module.
        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            var manifestPath = Path.Combine(unityLibraryPath, "..", "launcher", "src", "main", "AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(manifestPath);
            RemoveFrom(manifest);
            manifest.Save(manifestPath);
        }

        public static void RemoveFrom(XmlDocument manifest)
        {
            foreach (var permission in Removed)
            {
                var element = Find(manifest, permission) ?? Declare(manifest, permission);
                var node = manifest.CreateAttribute("tools", "node", ToolsNamespace);
                node.Value = "remove";
                element.SetAttributeNode(node);
            }
        }

        private static XmlElement Find(XmlDocument manifest, string permission) =>
            manifest.GetElementsByTagName("uses-permission")
                .Cast<XmlElement>()
                .FirstOrDefault(element => element.GetAttribute("name", AndroidNamespace) == permission);

        private static XmlElement Declare(XmlDocument manifest, string permission)
        {
            var element = manifest.CreateElement("uses-permission");
            element.SetAttribute("name", AndroidNamespace, permission);
            manifest.DocumentElement.AppendChild(element);
            return element;
        }
    }
}
