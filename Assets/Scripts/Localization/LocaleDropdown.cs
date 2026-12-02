using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Vampire
{
    public class LocaleDropdown : MonoBehaviour
    {
        [SerializeField] private TMP_Dropdown dropdown;
    
        void OnEnable()
        {
            if (dropdown == null) return;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "한국어", "English" });
            dropdown.SetValueWithoutNotify(CampaignLanguage.IsEnglish ? 1 : 0);
            dropdown.onValueChanged.AddListener(LocaleSelected);
        }

        void OnDisable()
        {
            if (dropdown != null) dropdown.onValueChanged.RemoveListener(LocaleSelected);
        }

        static void LocaleSelected(int index)
        {
            CampaignLanguage.SetEnglish(index == 1);
        }
    }
}
