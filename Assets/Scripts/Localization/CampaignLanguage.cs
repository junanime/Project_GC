using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace Vampire
{
    // Translate only the displayed text. Game logic and saved identifiers keep their original values.
    public static class CampaignLanguage
    {
        public const string PreferenceKey = "Campaign.Language";
        static readonly Dictionary<string, string> lexicon = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly List<Phrase> phrases = new List<Phrase>();
        static readonly Regex slots = new Regex(@"\{(\d+)\}");
        static readonly Regex separators = new Regex(@"(<[^<>\n]+>|[ \t]+[·•|/][ \t]+|:[ \t]+)");
        static readonly HashSet<string> lettering = new HashSet<string>(StringComparer.Ordinal)
        { "펑!", "팡!", "쏘옥!", "팅!", "파삭!", "점혈!", "꿀꺽!", "와작!", "딸꾹!", "한국어", "언어 / Language",
          "반짝!", "톡!", "딱!", "찰싹!", "후웅!", "톡! 톡!", "통!", "째깍!", "쿵!", "땡!", "딩!", "둥!", "쏙!", "슉!", "푸슉!", "촤아!" };
        static bool loaded, english, initialized;
        static CampaignLanguageDriver driver;
        static readonly Display normal = new Display(false);
        static readonly Display introduction = new Display(true);
        static readonly Literal literal = new Literal();

        public static bool IsEnglish
        {
            get
            {
                if (!initialized) { english = PlayerPrefs.GetString(PreferenceKey, "ko") == "en"; initialized = true; }
                return english;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            initialized = false;
            if (driver == null)
            {
                var owner = new GameObject("Campaign language");
                UnityEngine.Object.DontDestroyOnLoad(owner);
                driver = owner.AddComponent<CampaignLanguageDriver>();
            }
            SceneManager.sceneLoaded -= BindScene;
            SceneManager.sceneLoaded += BindScene;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            var op = LocalizationSettings.InitializationOperation;
            if (op.IsDone) ApplyLocale();
            else op.Completed += _ => ApplyLocale();
        }

        static void ApplyLocale()
        {
            var locales = LocalizationSettings.AvailableLocales;
            if (locales == null) return;
            var locale = locales.GetLocale(IsEnglish ? "en" : "ko");
            if (locale != null && LocalizationSettings.SelectedLocale != locale) LocalizationSettings.SelectedLocale = locale;
        }

        public static void SetEnglish(bool value)
        {
            english = value;
            initialized = true;
            PlayerPrefs.SetString(PreferenceKey, value ? "en" : "ko");
            PlayerPrefs.Save();
            if (LocalizationSettings.InitializationOperation.IsDone) ApplyLocale();
            foreach (var label in UnityEngine.Object.FindObjectsOfType<TMP_Text>(true))
            {
                Bind(label);
                Dirty(label);
            }
            foreach (var label in UnityEngine.Object.FindObjectsOfType<CampaignLegacyText>(true)) label.SetAllDirty();
        }

        static void BindScene(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true)) Bind(label);
        }

        static void OnTextChanged(UnityEngine.Object obj)
        {
            var label = obj as TMP_Text;
            if (label != null && label.textPreprocessor == null && driver != null && Bind(label))
                driver.Queue(label);
        }

        internal static void Dirty(TMP_Text label)
        {
            label.havePropertiesChanged = true;
            label.SetAllDirty();
        }

        public static bool Bind(TMP_Text label)
        {
            if (label == null || label.textPreprocessor != null) return false;
            var input = label.GetComponentInParent<TMP_InputField>(true);
            label.textPreprocessor = input != null && input.textComponent == label ? (ITextPreprocessor)literal : normal;
            return true;
        }

        public static T ForCampaign<T>(this T label) where T : TMP_Text
        { Bind(label); return label; }
        public static void Verbatim(TMP_Text label)
        { if (label != null) { label.textPreprocessor = literal; Dirty(label); } }
        public static void CharacterIntroduction(TMP_Text label)
        { if (label != null) { label.textPreprocessor = introduction; Dirty(label); } }

        sealed class Literal : ITextPreprocessor
        { public string PreprocessText(string text) { return text; } }
        sealed class Display : ITextPreprocessor
        {
            readonly bool showOriginal;
            public Display(bool showOriginal) { this.showOriginal = showOriginal; }
            public string PreprocessText(string text)
            {
                var result = Translate(text);
                return showOriginal && IsEnglish && result != text ? result + " · " + text : result;
            }
        }

        sealed class Phrase
        {
            internal string key, anchor, replacement;
            internal Regex match;
            internal Phrase(string source, string target)
            {
                key = source;
                replacement = target;
                var tokens = slots.Matches(source);
                int at = 0;
                var pieces = new List<string>();
                var pattern = new System.Text.StringBuilder("^");
                var seen = new HashSet<string>();
                foreach (Match token in tokens)
                {
                    string chunk = source.Substring(at, token.Index - at), group = "v" + token.Groups[1].Value;
                    pieces.Add(chunk);
                    pattern.Append(Regex.Escape(chunk));
                    pattern.Append(seen.Add(group) ? "(?<" + group + ">.*?)" : @"\k<" + group + ">");
                    at = token.Index + token.Length;
                }
                string last = source.Substring(at);
                pieces.Add(last);
                anchor = pieces.OrderByDescending(s => s.Length).First();
                match = new Regex(pattern.Append(Regex.Escape(last)).Append(@"\z").ToString(), RegexOptions.Singleline);
            }
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            foreach (var asset in Resources.LoadAll<TextAsset>("CampaignEnglish").OrderBy(a => a.name, StringComparer.Ordinal))
            {
                foreach (var row in asset.text.Split('\n'))
                {
                    int tab = row.IndexOf('\t');
                    if (tab < 1) continue;
                    string key = row.Substring(0, tab).TrimStart('\uFEFF').Replace("\\n", "\n");
                    string value = row.Substring(tab + 1).TrimEnd('\r').Replace("\\n", "\n");
                    if (value.Length > 0) lexicon[key] = value;
                }
            }
            foreach (var pair in lexicon)
                if (slots.IsMatch(pair.Key)) phrases.Add(new Phrase(pair.Key, pair.Value));
            phrases.Sort((a,b) => { int result = b.anchor.Length.CompareTo(a.anchor.Length);
                return result != 0 ? result : b.key.Length.CompareTo(a.key.Length); });
        }

        static bool HasHangul(string s)
        {
            foreach (char c in s) if (c >= '\uAC00' && c <= '\uD7A3' || c >= '\u3130' && c <= '\u318F') return true;
            return false;
        }

        public static string Translate(string source)
        {
            if (string.IsNullOrEmpty(source) || !IsEnglish || !HasHangul(source)) return source;
            if (lettering.Contains(source)) return source;
            if (cache.TryGetValue(source, out string found)) return found;
            Load();
            string result = Resolve(source, 0);
            if (cache.Count >= 4096) cache.Clear();
            cache[source] = result;
            return result;
        }

        static string Resolve(string s, int depth)
        {
            if (s.Length == 0 || depth > 7 || !HasHangul(s) || lettering.Contains(s)) return s;
            if (lexicon.TryGetValue(s, out string result)) return result;
            string core = s.Trim();
            if (core.Length != s.Length)
            {
                if (core.Length == 0) return s;
                int start = s.IndexOf(core, StringComparison.Ordinal);
                return s.Substring(0,start) + Resolve(core,depth+1) + s.Substring(start+core.Length);
            }
            bool multiline = s.IndexOf('\n') >= 0;
            foreach (var phrase in phrases)
            {
                if (multiline != (phrase.key.IndexOf('\n') >= 0)) continue;
                if (s.IndexOf(phrase.anchor, StringComparison.Ordinal) < 0) continue;
                var m = phrase.match.Match(s);
                if (!m.Success) continue;
                return slots.Replace(phrase.replacement, t => Resolve(m.Groups["v"+t.Groups[1].Value].Value, depth+1));
            }
            if (multiline) return string.Join("\n", s.Split('\n').Select(line => Resolve(line, depth+1)));
            string[] parts = separators.Split(s);
            if (parts.Length > 1)
            {
                for (int i=0; i<parts.Length; i+=2) parts[i] = Resolve(parts[i],depth+1);
                return string.Concat(parts);
            }
            int end = s.Length;
            while (end > 0 && "!?.…".IndexOf(s[end-1]) >= 0) end--;
            if (end > 0 && end < s.Length && lexicon.TryGetValue(s.Substring(0,end), out result))
                return result + s.Substring(end);
            return s;
        }
    }

    internal sealed class CampaignLanguageDriver : MonoBehaviour
    {
        readonly HashSet<TMP_Text> pending = new HashSet<TMP_Text>();
        internal void Queue(TMP_Text label) { pending.Add(label); }
        void LateUpdate()
        {
            foreach (var label in pending) if (label != null) CampaignLanguage.Dirty(label);
            pending.Clear();
        }
    }
}
