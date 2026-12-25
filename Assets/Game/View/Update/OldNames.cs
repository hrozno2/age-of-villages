using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace AgeOfVillages.View.Updates
{
    /// <summary>
    /// The names the game had for Unity up to 0.4.0. Unity calls the player's folder after the product, and keeps the
    /// settings by the product too (Linux) or by the app's id (Mac), so with the names of today a player's things are
    /// looked for in a new, empty place. Windows ignores capitals, in its folders and in its registry: nothing to do there.
    /// The maker is still "DefaultCompany" to Unity, which no player is shown, because a new one would move all of it again.
    /// This only reads; the old folder stays in use, and the old settings stay where they are.
    /// </summary>
    public static class OldNames
    {
        public const string Product = "age of villages", MacId = "com.Unity-Technologies.URP-Blank";

        /// <summary>The player's own folder (saves, campaign, logs, updates), which keeps its first name for ever.</summary>
        public static string Folder(string unitys)
        {
            return string.IsNullOrEmpty(unitys) ? unitys : Path.Combine(Path.GetDirectoryName(unitys), Product);
        }

        /// <summary>The settings of 0.4.0 as text: a file in its folder on Linux; a Mac is asked for them by the app's id.</summary>
        public static string SettingsText(GameSystem system, string folder, string macId = MacId)
        {
            if (system != GameSystem.Mac)
            {
                string file = Path.Combine(folder, "prefs");
                return File.Exists(file) ? File.ReadAllText(file) : "";
            }
            // It answers in UTF-8. Unsaid, an app started from Finder reads that as plain ASCII and a name loses its accents.
            var ask = new ProcessStartInfo("/usr/bin/defaults", "export " + macId + " -") { UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            using (var p = Process.Start(ask))
            {
                var text = Task.Run(p.StandardOutput.ReadToEnd);
                if (text.Wait(5000)) return text.Result;
                p.Kill();
                throw new IOException("macOS did not answer");
            }
        }

        /// <summary>
        /// The settings in such a text, each an int, a float or a string. Without Unity's own: that Mac id is shared by every
        /// game made from the same template, and there Unity's keys hold other projects' accounts.
        /// </summary>
        public static Dictionary<string, object> Settings(string text)
        {
            var all = new Dictionary<string, object>();
            if (text.Length == 0) return all;
            var xml = new XmlDocument { XmlResolver = null };
            xml.LoadXml(text);
            foreach (XmlElement e in xml.SelectNodes("/unity_prefs/pref | /plist/dict/key"))
            {
                bool linux = e.Name == "pref";
                var value = linux ? e : e.NextSibling;
                string name = linux ? e.GetAttribute("name") : e.InnerText, kind = linux ? e.GetAttribute("type") : value.Name;
                if (name.StartsWith("unity", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Screenmanager", StringComparison.Ordinal)
                    || name.Contains(".unity.services.")) continue; // the last: the sign-in of 0.3.0 and before, "<project id>.default.unity.services..."
                try
                {
                    if (kind == "int" || kind == "integer") all[name] = int.Parse(value.InnerText, CultureInfo.InvariantCulture);
                    else if (kind == "float" || kind == "real") all[name] = float.Parse(value.InnerText, CultureInfo.InvariantCulture);
                    else if (kind == "string") all[name] = linux ? Encoding.UTF8.GetString(Convert.FromBase64String(value.InnerText)) : value.InnerText;
                }
                catch (Exception e2) when (e2 is FormatException || e2 is OverflowException) { } // one odd value costs only itself
            }
            return all;
        }
    }
}
