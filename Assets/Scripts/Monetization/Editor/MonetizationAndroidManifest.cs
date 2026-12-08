#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

/// <summary>
/// Android derlemesinde (Gradle projesi uretildikten sonra) AndroidManifest'e AD_ID iznini ekler.
/// Android 13+ (API 33) cihazlarda reklam kimligi bu izin olmadan okunamaz.
/// Projedeki ozel manifest dosyalarina dokunmaz; sadece uretilen kopyayi duzenler.
/// </summary>
public sealed class MonetizationAndroidManifest : IPostGenerateGradleAndroidProject
{
    private const string AndroidNs = "http://schemas.android.com/apk/res/android";
    private const string Permission = "com.google.android.gms.permission.AD_ID";

    public int callbackOrder => 999;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifestPath)) return;

        XmlDocument doc = new XmlDocument();
        doc.Load(manifestPath);
        XmlElement root = doc.DocumentElement;
        if (root == null) return;

        foreach (XmlNode n in root.SelectNodes("uses-permission"))
        {
            XmlAttribute a = n.Attributes != null ? n.Attributes["android:name"] : null;
            if (a != null && a.Value == Permission) return;
        }

        XmlElement perm = doc.CreateElement("uses-permission");
        perm.SetAttribute("name", AndroidNs, Permission);
        root.PrependChild(perm);
        doc.Save(manifestPath);
        UnityEngine.Debug.Log("[Ads] Android: AD_ID izni manifeste eklendi");
    }
}
#endif
