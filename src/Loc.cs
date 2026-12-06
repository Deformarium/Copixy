using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace Copixy
{
    /// <summary>
    /// UI translations. The English text in the code is the key: <c>L.T("Save")</c> returns the translation for the
    /// current language, or the English text when there is none. Translations are embedded text files
    /// <c>resources\lang\&lt;code&gt;.txt</c> (resource "lang.&lt;code&gt;.txt"), pairs of lines:
    /// <code>
    /// @ English text
    /// = Translated text
    /// </code>
    /// Lines starting with # are comments; "\n" in a line stands for a line break.
    /// </summary>
    static class L
    {
        /// <summary>Languages offered in Settings, in menu order (code, name in that language).</summary>
        public static readonly string[] Codes = { "en", "de", "es", "fr", "it", "pl", "pt", "ru", "tr", "uk" };
        public static readonly string[] Names = { "English", "Deutsch", "Español", "Français", "Italiano", "Polski", "Português (Brasil)", "Русский", "Türkçe", "Українська" };

        static Dictionary<string, string> map = new Dictionary<string, string>();

        /// <summary>The language in use ("en", "de", …).</summary>
        public static string Code { get; private set; }

        static L() { Code = "en"; }

        /// <summary>Picks the language: <paramref name="setting"/> is a code from <see cref="Codes"/>, or "" for the Windows language.</summary>
        public static void Init(string setting)
        {
            string code = string.IsNullOrEmpty(setting) ? FromWindows() : setting;
            if (Array.IndexOf(Codes, code) < 0) code = "en";
            Code = code;
            map = code == "en" ? new Dictionary<string, string>() : Load(code);
        }

        static string FromWindows()
        {
            try { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant(); }
            catch { return "en"; }
        }

        static Dictionary<string, string> Load(string code)
        {
            var d = new Dictionary<string, string>();
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("lang." + code + ".txt"))
                {
                    if (s == null) return d;
                    using (var r = new StreamReader(s, Encoding.UTF8))
                    {
                        string key = null, line;
                        while ((line = r.ReadLine()) != null)
                        {
                            if (line.StartsWith("@ ")) key = Unescape(line.Substring(2));
                            else if (line.StartsWith("= ") && key != null) { d[key] = Unescape(line.Substring(2)); key = null; }
                        }
                    }
                }
            }
            catch { }
            return d;
        }

        static string Unescape(string s) { return s.Replace("\\n", "\n"); }

        /// <summary>
        /// Translation by a key with context, for English words with two meanings ("Font weight: Light" vs the
        /// "Light" theme): the key's translation, or <paramref name="fallback"/> when there is none.
        /// </summary>
        public static string T(string key, string fallback)
        {
            string v;
            return map.TryGetValue(key, out v) && v.Length > 0 ? v : fallback;
        }

        /// <summary>Translation of an English format string ("Copixy {0} is available"), then string.Format.</summary>
        public static string F(string en, params object[] args) { return string.Format(T(en), args); }

        /// <summary>Translation of an English UI text.</summary>
        public static string T(string en)
        {
            string v;
            return en != null && map.TryGetValue(en, out v) && v.Length > 0 ? v : en;
        }
    }
}
