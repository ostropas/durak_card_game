using System.Linq;
using System.Xml;
using Durak.Client.Editor.Android;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class AdPermissionsTests
    {
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        private const string ToolsNamespace = "http://schemas.android.com/tools";
        private const string Internet = "android.permission.INTERNET";

        [Test]
        public void RemoveFrom_MarksEachAdPermissionOnceAndLeavesOthersAlone()
        {
            var manifest = new XmlDocument();
            manifest.LoadXml(
                $"<manifest xmlns:android=\"{AndroidNamespace}\"><uses-permission android:name=\"{Internet}\" /><application /></manifest>");

            AdPermissions.RemoveFrom(manifest);
            AdPermissions.RemoveFrom(manifest);

            var permissions = manifest.GetElementsByTagName("uses-permission").Cast<XmlElement>().ToList();
            var removed = permissions
                .Where(permission => permission.GetAttribute("node", ToolsNamespace) == "remove")
                .Select(permission => permission.GetAttribute("name", AndroidNamespace));
            Assert.That(removed, Is.EquivalentTo(AdPermissions.Removed));
            Assert.That(permissions, Has.Count.EqualTo(AdPermissions.Removed.Count + 1));
        }
    }
}
