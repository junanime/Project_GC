using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vampire
{
    public partial class AbilitySelectionDialog
    {
        RectTransform panelContent, panelDimmer, englishTrainingBanner;
        Image koreanTrainingBanner;
        TextMeshProUGUI originalRewardNotice;
        Button skipButton;
        readonly Vector3[] panelScreenCorners = new Vector3[4];

        void InstallPanelTheme()
        {
            if (panelContent != null || abilityCardsParent == null) return;
            var root = (RectTransform)transform;
            AugmentPanelTheme.Anchors(root, Vector2.zero, Vector2.one);
            var modalCanvas = GetComponent<Canvas>();
            if (modalCanvas == null) modalCanvas = gameObject.AddComponent<Canvas>();
            modalCanvas.overrideSorting = true; modalCanvas.sortingOrder = 30000;
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            // Retire the old stretched header and title, retaining serialized gameplay references.
            foreach (Transform child in transform)
                if (child != abilityCardsParent && (rerollButton == null || child != rerollButton.transform)) child.gameObject.SetActive(false);
            var oldBackground = GetComponent<Image>(); if (oldBackground != null) oldBackground.enabled = false;
            var dimmer = AugmentPanelTheme.Fill("Training dimmer", transform, new Color(0,0,0,.70f));
            dimmer.raycastTarget = true; panelDimmer = dimmer.rectTransform; panelDimmer.SetAsFirstSibling();
            panelContent = AugmentPanelTheme.Rect("Training content", transform);
            AugmentPanelTheme.Box(panelContent, Vector2.zero, new Vector2(1280,720));
            koreanTrainingBanner=AugmentPanelTheme.Fill("Training banner",panelContent,Color.white);
            koreanTrainingBanner.sprite=OctoberArt.Get("TrainingUI/TrainingBanner");
            koreanTrainingBanner.preserveAspect=true;
            AugmentPanelTheme.Box(koreanTrainingBanner.rectTransform,new Vector2(0,283),new Vector2(392,137));
            englishTrainingBanner=CreateEnglishTrainingBanner();
            UpdateBannerLanguage();
            abilityCardsParent.SetParent(panelContent,false);
            AugmentPanelTheme.Box((RectTransform)abilityCardsParent,new Vector2(0,-14),new Vector2(890,454));
            var parentImage = abilityCardsParent.GetComponent<Image>(); if(parentImage != null) parentImage.enabled = false;
            var fitter = abilityCardsParent.GetComponent<ContentSizeFitter>(); if(fitter != null) fitter.enabled = false;
            var layout = abilityCardsParent.GetComponent<HorizontalLayoutGroup>();
            if(layout == null) layout = abilityCardsParent.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.enabled = true; layout.spacing = 22; layout.padding = new RectOffset();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            if (rerollButton != null)
            {
                rerollButton.transform.SetParent(panelContent,false);
                AugmentPanelTheme.Box((RectTransform)rerollButton.transform,new Vector2(168,-291),new Vector2(310,66));
                foreach (Transform child in rerollButton.transform) child.gameObject.SetActive(false);
                rerollButtonImage = rerollButton.GetComponent<Image>();
                rerollButtonImage.color=Color.clear;
                var visual=AugmentPanelTheme.Rect("Visual",rerollButton.transform);
                AugmentPanelTheme.Anchors(visual,Vector2.zero,Vector2.one);
                var body=visual.gameObject.AddComponent<Image>();body.sprite=OctoberArt.Button(false);body.type=Image.Type.Sliced;body.pixelsPerUnitMultiplier=4;body.raycastTarget=false;
                var light=AugmentPanelTheme.Rect("Orbiting edge light",visual).gameObject.AddComponent<TitleMenuSurface>();
                if(light.GetComponent<CanvasRenderer>()==null)light.gameObject.AddComponent<CanvasRenderer>();
                AugmentPanelTheme.Anchors(light.rectTransform,Vector2.zero,Vector2.one);
                light.button=rerollButton;light.hideIcon=true;light.decorationOnly=true;light.raycastTarget=false;
                rerollButtonText=AugmentPanelTheme.Label("Reroll label",visual,TrainingUITheme.Font,"새로고침",26);
                AugmentPanelTheme.Anchors(rerollButtonText.rectTransform,new Vector2(.22f,0),new Vector2(.95f,1));
                var refresh=AugmentPanelTheme.Rect("Refresh symbol",visual).gameObject.AddComponent<TitleMenuSurface>();
                if(refresh.GetComponent<CanvasRenderer>()==null)refresh.gameObject.AddComponent<CanvasRenderer>();
                AugmentPanelTheme.Anchors(refresh.rectTransform,new Vector2(.08f,.16f),new Vector2(.23f,.84f));
                refresh.button=rerollButton;refresh.index=1;refresh.hideIcon=false;refresh.decorationOnly=true;refresh.raycastTarget=false;
                refresh.centerIcon=true;refresh.iconColor=OctoberArt.Ink;
                if (!GamePlatform.UsesTouchControls)
                {
                    refresh.gameObject.SetActive(false);
                    rerollKey = InteractionKeycapGraphic.Create("Reroll keycap", visual, "R", 39);
                    rerollKey.Bounds.anchorMin = rerollKey.Bounds.anchorMax = new Vector2(.18f,.5f);
                }
                rerollButtonText.fontStyle=FontStyles.Bold;rerollButtonText.color=OctoberArt.Ink;
                var feedback=rerollButton.gameObject.AddComponent<ApothecaryButtonFeedback>();
                feedback.button=rerollButton;feedback.visual=visual;feedback.body=body;feedback.sparkle=light;feedback.label=rerollButtonText;
                feedback.useThemeStates=false;feedback.borderOnly=true;
                StitchPatchTheme.Button(feedback,false);
                rerollButton.targetGraphic=rerollButtonImage;rerollButton.transition=Selectable.Transition.None;
                rerollAvailableImageColor=rerollUsedImageColor=Color.clear;
                rerollAvailableTextColor=rerollUsedTextColor=OctoberArt.Ink;

            }
            var skipRoot=AugmentPanelTheme.Rect("Skip augment",panelContent);
            AugmentPanelTheme.Box(skipRoot,new Vector2(-168,-291),new Vector2(310,66));
            var hit=skipRoot.gameObject.AddComponent<Image>();hit.color=Color.clear;
            skipButton=skipRoot.gameObject.AddComponent<Button>();skipButton.targetGraphic=hit;skipButton.transition=Selectable.Transition.None;
            var skipVisual=AugmentPanelTheme.Rect("Visual",skipRoot);AugmentPanelTheme.Anchors(skipVisual,Vector2.zero,Vector2.one);
            var skipBody=skipVisual.gameObject.AddComponent<Image>();skipBody.sprite=OctoberArt.Button(true);skipBody.type=Image.Type.Sliced;skipBody.pixelsPerUnitMultiplier=4;skipBody.raycastTarget=false;
            var skipLight=AugmentPanelTheme.Rect("Orbiting edge light",skipVisual).gameObject.AddComponent<TitleMenuSurface>();
            skipLight.button=skipButton;skipLight.hideIcon=true;skipLight.decorationOnly=true;skipLight.raycastTarget=false;
            AugmentPanelTheme.Anchors(skipLight.rectTransform,Vector2.zero,Vector2.one);
            var skipText=AugmentPanelTheme.Label("Skip label",skipVisual,TrainingUITheme.Font,"건너뛰기",26);
            AugmentPanelTheme.Anchors(skipText.rectTransform,Vector2.zero,Vector2.one);skipText.fontStyle=FontStyles.Bold;skipText.color=Color.white;
            if (!GamePlatform.UsesTouchControls)
            {
                var cap = InteractionKeycapGraphic.Create("Skip keycap", skipVisual, "Esc", 39);
                cap.Bounds.anchorMin = cap.Bounds.anchorMax = new Vector2(.18f,.5f);
                cap.Bounds.anchoredPosition = Vector2.zero;
                AugmentPanelTheme.Anchors(skipText.rectTransform,new Vector2(.26f,0),new Vector2(.95f,1));
            }
            var skipFeedback=skipRoot.gameObject.AddComponent<ApothecaryButtonFeedback>();
            skipFeedback.button=skipButton;skipFeedback.visual=skipVisual;skipFeedback.body=skipBody;skipFeedback.sparkle=skipLight;skipFeedback.label=skipText;
            skipFeedback.useThemeStates=false;skipFeedback.borderOnly=true;
            StitchPatchTheme.Button(skipFeedback,true);
            skipButton.onClick.AddListener(SkipAbilities);
            UpdatePanelLayout();
        }

        internal void SkipFromKeyboard() => NumberedCardChoice.TryShortcut(skipButton, KeyCode.Escape);

        RectTransform CreateEnglishTrainingBanner()
        {
            var banner=AugmentPanelTheme.Rect("English training banner",panelContent);
            AugmentPanelTheme.Box(banner,new Vector2(0,283),new Vector2(392,137));
            var plaque=TrainingUITheme.Pill("Subtitle plaque",banner,OctoberArt.Ink,new Vector2(.10f,.07f),new Vector2(.90f,.35f));
            plaque.frame=true;plaque.radius=16;plaque.insetColor=AugmentPanelTheme.Paper;
            var subtitle=AugmentPanelTheme.Label("Training subtitle",plaque.transform,TrainingUITheme.Font,"Choose an augment to grow stronger.",16);
            AugmentPanelTheme.Anchors(subtitle.rectTransform,new Vector2(.03f,.04f),new Vector2(.97f,.89f));
            subtitle.color=OctoberArt.Ink;

            var ribbon=AugmentPanelTheme.Fill("Blank training ribbon",banner,Color.white);
            ribbon.sprite=OctoberArt.Get("OctoberUI/Banner");
            AugmentPanelTheme.Anchors(ribbon.rectTransform,new Vector2(0,.25f),new Vector2(1,.96f));
            var heading=AugmentPanelTheme.Label("Training heading",ribbon.transform,TrainingUITheme.Font,"Training",38);
            AugmentPanelTheme.Anchors(heading.rectTransform,new Vector2(.19f,.29f),new Vector2(.81f,.88f));
            heading.fontStyle=FontStyles.Bold;
            heading.color=new Color(1f,.94f,.63f);
            var shadow=heading.gameObject.AddComponent<Shadow>();
            shadow.effectColor=OctoberArt.Ink;shadow.effectDistance=new Vector2(1.5f,-2f);
            return banner;
        }

        void UpdateBannerLanguage()
        {
            bool english=CampaignLanguage.IsEnglish;
            if(englishTrainingBanner.gameObject.activeSelf!=english)
                englishTrainingBanner.gameObject.SetActive(english);
            if(koreanTrainingBanner.gameObject.activeSelf==english)
                koreanTrainingBanner.gameObject.SetActive(!english);
        }

        public void SkipAbilities()
        {
            if(!menuOpen || SelectionAnimating || practiceOwner != null)return;
            GameAudioManager.PlaySfx(GameAudioManager.GameSfxId.UiClick);
            Close(); // Consume this offer only; the normal level-up queue continues on the next frame.
        }

        void UpdateOriginalRewardNotice()
        {
            bool show=abilityManager!=null && abilityManager.OriginalRewardContext;
            if(originalRewardNotice==null && show && panelContent!=null)
            {
                originalRewardNotice=AugmentPanelTheme.Label("Overcharge reward notice",panelContent,TrainingUITheme.Font,"",18);
                AugmentPanelTheme.Box(originalRewardNotice.rectTransform,new Vector2(0,-344),new Vector2(1120,30));
                originalRewardNotice.color=new Color(1f,.92f,.65f);
                originalRewardNotice.raycastTarget=false;
            }
            if(originalRewardNotice==null)return;
            originalRewardNotice.gameObject.SetActive(show);
            originalRewardNotice.text=show && abilityManager.Ver4!=null && abilityManager.Ver4.HasEligibleOriginal
                ? "과충전 추가 보상 · 오리지날 증강 최소 1개 보장 · 새로고침 후에도 유지"
                : "과충전 추가 보상 · 오리지날 강화 완료 · 일반 보상 3개 중 선택";
        }

        void LateUpdate()
        {
            if (panelContent != null) UpdatePanelLayout();
            if (menuOpen) NumberedCardChoice.TryShortcut(rerollButton, KeyCode.R);
        }

        void UpdatePanelLayout()
        {
            UpdateBannerLanguage();
            bool noble = false;
            foreach (Transform child in abilityCardsParent)
            {
                var card = child.GetComponent<AbilityCard>();
                if (child.gameObject.activeSelf && card != null && card.UsesNoblePanel) { noble=true; break; }
            }
            AugmentPanelTheme.Box((RectTransform)abilityCardsParent,
                noble ? new Vector2(0,-48) : new Vector2(0,-14),
                noble ? new Vector2(1124,540) : new Vector2(890,454));
            // Taller noble cards need a separate footer row, including the existing skip action.
            float footerY = noble ? -331 : -291;
            var footerSize = new Vector2(310, noble ? 50 : 66);
            if (rerollButton != null) AugmentPanelTheme.Box((RectTransform)rerollButton.transform,new Vector2(168,footerY),footerSize);
            if (skipButton != null) AugmentPanelTheme.Box((RectTransform)skipButton.transform,new Vector2(-168,footerY),footerSize);
            var root = (RectTransform)transform;
            float scale = Mathf.Min(root.rect.width/1280f, root.rect.height/720f);
            panelContent.localScale = Vector3.one * Mathf.Max(.01f,scale);
            // The modal content follows the scene safe area, but the black scrim covers the whole screen.
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var screen = (RectTransform)canvas.rootCanvas.transform;
            screen.GetWorldCorners(panelScreenCorners);
            Vector2 min = root.InverseTransformPoint(panelScreenCorners[0]), max = root.InverseTransformPoint(panelScreenCorners[2]);
            AugmentPanelTheme.Box(panelDimmer,(min+max)*.5f,max-min);
        }

    }
}
