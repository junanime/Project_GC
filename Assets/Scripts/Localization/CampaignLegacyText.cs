using UnityEngine.UI;

namespace Vampire
{
    public sealed class CampaignLegacyText : Text
    {
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            var source = m_Text;
            try { m_Text = CampaignLanguage.Translate(source); base.OnPopulateMesh(helper); }
            finally { m_Text = source; }
        }

        public override float preferredWidth
        {
            get { var source = m_Text; try { m_Text = CampaignLanguage.Translate(source); return base.preferredWidth; } finally { m_Text = source; } }
        }
        public override float preferredHeight
        {
            get { var source = m_Text; try { m_Text = CampaignLanguage.Translate(source); return base.preferredHeight; } finally { m_Text = source; } }
        }
    }
}
