using System.Xml;
using Durak.Client.Editor.Android;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class VibratePermissionTests
    {
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        [Test]
        public void AddTo_DeclaresThePermissionOnce()
        {
            var manifest = Manifest("<application />");

            VibratePermission.AddTo(manifest);
            VibratePermission.AddTo(manifest);

            var declared = manifest.GetElementsByTagName("uses-permission");
            Assert.That(declared.Count, Is.EqualTo(1));
            Assert.That(((XmlElement)declared[0]).GetAttribute("name", AndroidNamespace), Is.EqualTo(VibratePermission.Permission));
        }

        [Test]
        public void AddTo_KeepsOtherPermissions()
        {
            var manifest = Manifest("<uses-permission android:name=\"android.permission.INTERNET\" /><application />");

            VibratePermission.AddTo(manifest);

            Assert.That(manifest.GetElementsByTagName("uses-permission").Count, Is.EqualTo(2));
        }

        private static XmlDocument Manifest(string body)
        {
            var manifest = new XmlDocument();
            manifest.LoadXml($"<manifest xmlns:android=\"{AndroidNamespace}\" package=\"com.example\">{body}</manifest>");
            return manifest;
        }
    }
}
