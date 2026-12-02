using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vampire
{
    public class StageEventToastUI : MonoBehaviour
    {
        // Retained serialized references disable the old scene panel without editing scene data.
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private float visibleDuration = 2f;
        [SerializeField] private float fadeInDuration = .15f;
        [SerializeField] private float fadeOutDuration = .35f;
        [SerializeField] private bool debugLog;
        private bool encounterNotice;
        private readonly struct Notice
        {
            public readonly string text;
            public readonly StageEventVisualKind? kind;
            public Notice(string text, StageEventVisualKind? kind = null)
            {
                this.text = text;
                this.kind = kind;
            }
        }
        private readonly Queue<Notice> pending = new Queue<Notice>();
        private RectTransform root, titleRect;
        private CanvasGroup bannerGroup;
        private Text title, instruction;
        private Image icon, underline;
        private StageEventCornerArt art;
        private LevelManager level;
        private float age;
        private bool showing;
        private bool emergency;
        public const string AcidEmergencyText = "위산이 분비되고 있습니다!";
        public void ResetForStage(){pending.Clear();showing=false;age=0;if(bannerGroup!=null)bannerGroup.alpha=0;}
        public void ShowAcidEmergency()
        {
            HideLegacyPanel(); EnsureBanner();
            var queued=pending.ToArray();pending.Clear();pending.Enqueue(new Notice(AcidEmergencyText));
            foreach(var entry in queued)pending.Enqueue(entry);
            Next();
        }

        private void Awake() => HideLegacyPanel();
        private void HideLegacyPanel()
        {
            if (canvasGroup == null && panelRoot != null) canvasGroup = panelRoot.GetComponent<CanvasGroup>();
            if (canvasGroup != null) { canvasGroup.alpha = 0; canvasGroup.blocksRaycasts = false; canvasGroup.interactable = false; }
            if (messageText != null) messageText.enabled = false;
            if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(false);
        }

        public void Show(string message) => Enqueue(message, null);
        public void ShowField(StageEventVisualKind kind, string message) => Enqueue(message, kind);
        private void Enqueue(string message, StageEventVisualKind? kind)
        {
            HideLegacyPanel();
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(message)) return;
            EnsureBanner();
            pending.Enqueue(new Notice(message.Replace(" 이벤트가 시작됐습니다!", "").Trim(), kind));
            if (!showing) Next();
            if (debugLog) Debug.Log("[StageEventToastUI] " + message, this);
        }

        public void ShowImmediateEncounter(string message)
        {
            // A current attack warning must not wait behind an earlier reward notice.
            ResetForStage();
            Show(message);
        }

        public void ShowSupply(string message)
        {
            EnsureBanner();
            if(showing && emergency){pending.Enqueue(new Notice(message));return;}
            // Supply timing must not wait behind a long field-event queue.
            var queued=pending.ToArray();pending.Clear();pending.Enqueue(new Notice(message));
            foreach(var entry in queued)pending.Enqueue(entry);
            Next();
        }

        private void Next()
        {
            if (pending.Count == 0) { showing = false; bannerGroup.alpha = 0; return; }
            var notice = pending.Dequeue();
            string text = notice.text;
            emergency=text==AcidEmergencyText;encounterNotice=text.Contains("|");
            titleRect.sizeDelta=new Vector2(emergency?1120:760,105);
            title.rectTransform.anchoredPosition=new Vector2(emergency?560:408,72);
            title.rectTransform.sizeDelta=new Vector2(emergency?1080:610,emergency?76:58);
            title.fontSize=emergency?62:42;title.resizeTextMinSize=emergency?57:37;title.resizeTextMaxSize=emergency?62:42;
            title.color=emergency?new Color(.69f,1,.04f):new Color(1,.96f,.81f);
            instruction.rectTransform.anchoredPosition=new Vector2(emergency?560:400,17);
            underline.rectTransform.anchoredPosition=new Vector2(emergency?560:404,43);
            underline.rectTransform.sizeDelta=new Vector2(emergency?1000:590,emergency?5:3);
            title.text = text;
            instruction.text = string.Empty;
            icon.enabled = false;
            underline.color = new Color(.55f,.88f,.7f);
            if (notice.kind.HasValue)
            {
                var kind = notice.kind.Value;
                instruction.text = text == "제산 반응 발생" ? "곧 나타나는 거품 속으로 들어가세요." : StageEventCornerArt.Instruction(kind);
                var frames = art != null ? art.Frames(kind) : null;
                icon.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
                icon.enabled = icon.sprite != null;
                underline.color = StageEventCornerArt.Accent(kind);
            }
            if(text.Contains("보급 캡슐"))
            {
                instruction.text=text.StartsWith("잠시")?"10초 후 착지할 보급 캡슐의 위치를 확인하세요.":"지도에서 캡슐을 찾아 상호작용하세요.";
                icon.sprite=SupplyCapsuleArt.Closed;icon.enabled=icon.sprite!=null;
                underline.color=new Color(.45f,.84f,.72f);
            }
            if(emergency)
            {
                icon.enabled=false;
                instruction.text="위로 이동해 차오르는 위산을 피하세요.";
                underline.color=new Color(.69f,1,.04f);
            }
            if(text.Contains("|")){var parts=text.Split('|');title.text=parts[0].Trim();instruction.text=parts[1].Trim();icon.enabled=false;underline.color=new Color(.55f,.88f,.7f);}
            age = 0; showing = true;
        }

        private void Update()
        {
            if (root == null) return;
            if (level == null) level = FindObjectOfType<LevelManager>();
            if (level != null && level.IsLevelEnded) { pending.Clear(); showing = false; bannerGroup.alpha = 0; return; }
            if (MiniStageRuntimeState.IsInsideMiniStage) { bannerGroup.alpha = 0; return; }
            if (!showing) return;
            bool oralCombat=OralStageRuntime.Instance!=null&&OralStageRuntime.Instance.OnCeiling;
            bool kingSummon=level!=null&&level.GetComponent<ConstipationKingDirector>()?.Summoning==true;
            if (level == null || !level.IsRunFlowPaused || oralCombat || kingSummon) age += Time.deltaTime;
            float enter = Mathf.Max(.01f, fadeInDuration), leave = Mathf.Max(.01f, fadeOutDuration);
            float hold = emergency ? 7f : encounterNotice ? 4f : Mathf.Max(1.6f, visibleDuration);
            if (!emergency) hold = Mathf.Clamp(hold, 3.4f, 4.8f);
            float end = enter + hold + leave;
            bannerGroup.alpha = Mathf.Min(Mathf.Clamp01(age / enter), Mathf.Clamp01((end - age) / leave));
            titleRect.localScale = Vector3.one * Mathf.Lerp(.94f, 1, Mathf.SmoothStep(0,1,age / enter));
            if (age >= end) Next();
        }

        private void EnsureBanner()
        {
            if (root != null) return;
            root = StageEventCornerUI.CreateCanvas("Stage event title (no translucent box)", 65);
            bannerGroup = root.GetComponent<CanvasGroup>();
            art = Resources.Load<StageEventCornerArt>("StageEventCornerArt");
            titleRect = StageEventCornerUI.Rect("Event heading", root, new Vector2(.5f,1), new Vector2(0,-151), new Vector2(760,105));
            icon = StageEventCornerUI.Picture("Event icon",titleRect,new Vector2(70,67),new Vector2(74,74),null);
            title = Label("Title",titleRect,new Vector2(408,72),new Vector2(610,58),42);
            title.color = new Color(1,.96f,.81f);
            instruction = Label("Action hint",titleRect,new Vector2(400,17),new Vector2(700,35),25);
            instruction.color = new Color(1,.97f,.88f);
            var line = StageEventCornerUI.Rect("Accent underline",titleRect,Vector2.zero,new Vector2(404,43),new Vector2(590,3));
            underline = line.gameObject.AddComponent<Image>(); underline.raycastTarget = false;
        }

        private static Text Label(string name, Transform parent, Vector2 position, Vector2 size, int fontSize)
        {
            var rect = StageEventCornerUI.Rect(name,parent,Vector2.zero,position,size);
            var text = rect.gameObject.AddComponent<Vampire.CampaignLegacyText>();
            text.font = Resources.Load<Font>("TrainingUI/Cafe24Ssurround");
            text.fontSize = fontSize; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = fontSize-5; text.resizeTextMaxSize = fontSize;
            var outline = rect.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(.16f,.075f,.055f,1);
            outline.effectDistance = new Vector2(2,-2); outline.useGraphicAlpha = true;
            return text;
        }

        private void OnDisable() { pending.Clear(); showing = false; if (bannerGroup != null) bannerGroup.alpha = 0; }
        private void OnDestroy() { if (root != null) Destroy(root.gameObject); }
    }
}
