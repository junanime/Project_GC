using System.Linq;

namespace Vampire
{
    public static class ExplorerNickname
    {
        public const string Key = "Campaign.PlayerNickname.v1";
        public const int MaxLength = 12;
        public static string Current => ProgressPrefs.GetString(Key);

        public static bool IsValid(string value)
        {
            return value != null && value.Length >= 2 && value.Length <= MaxLength &&
                   value.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-');
        }

        public static bool TrySave(string value)
        {
            string name = (value ?? "").Trim();
            if (!IsValid(name) || ProgressPrefs.Error != null || ProgressPrefs.NeedsImportChoice) return false;
            ProgressPrefs.SetString(Key, name);
            ProgressPrefs.Save();
            return ProgressPrefs.Error == null && Current == name;
        }
    }
}
