using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace DustHunters.Editor
{
    public sealed class ManifestPrivacy : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        const string Tools = "http://schemas.android.com/tools";

        static readonly string[] ForbiddenPermissions =
        {
            "android.permission.INTERNET",
            "android.permission.ACCESS_NETWORK_STATE",
            "android.permission.RECORD_AUDIO",
            "android.permission.READ_EXTERNAL_STORAGE",
            "android.permission.WRITE_EXTERNAL_STORAGE",
            "android.permission.READ_PHONE_STATE"
        };

        public int callbackOrder => int.MaxValue;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var document = new XmlDocument();
            document.Load(file);
            var root = document.DocumentElement;
            root.SetAttribute("xmlns:tools", Tools);
            foreach (var permission in ForbiddenPermissions)
            {
                foreach (XmlElement existing in root.SelectNodes("uses-permission"))
                    if (existing.GetAttribute("name", Android) == permission)
                        root.RemoveChild(existing);
                var element = document.CreateElement("uses-permission");
                element.SetAttribute("name", Android, permission);
                element.SetAttribute("node", Tools, "remove");
                root.AppendChild(element);
            }
            document.Save(file);
        }
    }
}
