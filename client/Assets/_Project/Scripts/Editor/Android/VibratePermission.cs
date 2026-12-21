using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Durak.Client.Editor.Android
{
    public sealed class VibratePermission : IPostGenerateGradleAndroidProject
    {
        public const string Permission = "android.permission.VIBRATE";

        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            var manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(manifestPath);
            AddTo(manifest);
            manifest.Save(manifestPath);
        }

        public static void AddTo(XmlDocument manifest)
        {
            var root = manifest.DocumentElement;
            foreach (XmlElement declared in root.GetElementsByTagName("uses-permission"))
            {
                if (declared.GetAttribute("name", AndroidNamespace) == Permission)
                {
                    return;
                }
            }

            var permission = manifest.CreateElement("uses-permission");
            permission.SetAttribute("name", AndroidNamespace, Permission);
            root.AppendChild(permission);
        }
    }
}
