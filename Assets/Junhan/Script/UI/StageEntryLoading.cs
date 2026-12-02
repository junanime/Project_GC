using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Vampire
{
    /// <summary>Departure-only overlay: real async progress drives the route, scale and gauge.</summary>
    public sealed class StageEntryLoading : MonoBehaviour
    {
        public static StageEntryLoading Instance { get; private set; }
        public static bool IsLoading => Instance != null && Instance.running;
        public static bool IsPracticeScene => Instance != null && Instance.practiceBeforeStage;
        public static bool DefersInitialField => IsLoading && (Instance.practiceBeforeStage || Instance.entryStage != 1);
        public static string DestinationName => Instance != null && Instance.entryStage == 0 ? "구강" : Instance != null && Instance.entryStage == 2 ? "대장" : "위장";
        public static bool SkipStomachTerrain => DefersInitialField && !Instance.practiceBeforeStage;
        public float Progress { get; private set; }
        public string CharacterKey { get; private set; }
        public RectTransform RunnerRect => runner != null ? runner.rectTransform : null;
        public float RunnerAlpha => runner != null ? runner.color.a : 0;
        public bool AbsorbingEnergy { get; private set; }
        const float ReadyProgress = .94f;
        static readonly Color Ink = new Color(.055f,.09f,.14f), Cream = new Color(1,.95f,.8f);
        RectTransform surface, frame, fill, tip;
        Image runner;
        Graphic shadow;
        TextMeshProUGUI heading, percentage;
        TMP_FontAsset font;
        Sprite[] frames;
        Image[] peepers;
        Sprite[][] peeperFrames;
        Sprite[] oralPeepers;
        float elapsed, baseRunnerHeight;
        bool running, ownsPause, practiceBeforeStage;
        AsyncOperation operation;
        UnityEngine.ThreadPriority previousLoadingPriority;
        bool boostedLoading;
        void SetLoadingPriority(bool active)
        {
            if (active == boostedLoading) return;
            if (active)
            {
                previousLoadingPriority = Application.backgroundLoadingPriority;
                Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.High;
            }
            else Application.backgroundLoadingPriority = previousLoadingPriority;
            boostedLoading = active;
        }
        Action failed;
        int entryStage=1;
        float transferProgressStart;
        StageEntryLoadingArt art;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        public static bool Begin(CharacterBlueprint character, Action onFailure = null, int stage = 1, bool practice = false)
        {
            practice = practice && !GamePlatform.UsesTouchControls;
            if (GStarControlPractice.Active || IsLoading || (stage!=0&&stage!=1&&stage!=2) || (stage==2&&!StageProgression.StageTwoEnabled) || (stage==0&&!StageProgression.StageZeroEnabled)) return false;
            if (!Application.CanStreamedLevelBeLoaded(1)) { Debug.LogError("[StageEntryLoading] Level 1 is not in the build."); return false; }
            StageEntryLoading view;
            try { view = Create(character); }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Instance != null) Destroy(Instance.gameObject);
                return false;
            }
            view.failed = onFailure;
            view.entryStage=stage;
            if(!practice && stage==2)view.SetColonLabels();if(!practice && stage==0)view.SetOralLabels();
            view.practiceBeforeStage = practice;
            if (practice)
            {
                view.heading.text = "조작 연습을 준비하고 있어요…";
                foreach (var label in view.GetComponentsInChildren<TextMeshProUGUI>())
                    if (label.name == "Stage") label.text = "조작 연습  ·  위장";
            }
            view.running = true;
            DontDestroyOnLoad(view.gameObject);
            view.StartCoroutine(view.Load());
            return true;
        }

        // Shared by editor visual QA; does not start a scene load or pause gameplay.
        public static StageEntryLoading Create(CharacterBlueprint character)
        {
            var view = new GameObject("Stage entry loading", typeof(RectTransform)).AddComponent<StageEntryLoading>();
            Instance = view;
            view.CharacterKey = OctoberArt.CharacterKey(character);
            view.Build();
            view.SetProgress(0);
            return view;
        }
        public static StageEntryLoading CreateStageTransfer(CharacterBlueprint character)
        {
            var view=Create(character);view.running=true;
            view.heading.text="대장으로 이동 중…";
            foreach(var label in view.GetComponentsInChildren<TextMeshProUGUI>())
                if(label.name=="Stage")label.text="STAGE 02  ·  대장";
            return view;
        }
        public static StageEntryLoading CreateOralTransfer(CharacterBlueprint character)
        {
            var view=Create(character);view.running=true;view.SetOralLabels();return view;
        }
        public static StageEntryLoading CreateStomachTransfer(CharacterBlueprint character)
        {
            var view=Create(character);view.running=true;view.heading.text="위장으로 이동 중…";
            foreach(var label in view.GetComponentsInChildren<TextMeshProUGUI>())if(label.name=="Stage")label.text="STAGE 01  ·  위장";
            return view;
        }
        void SetOralLabels()
        {
            SetOralPeepers();
            heading.text="구강으로 이동 중…";
            foreach(var label in GetComponentsInChildren<TextMeshProUGUI>())if(label.name=="Stage")label.text="STAGE 00  ·  구강";
        }
        void SetOralPeepers()
        {
            if (oralPeepers != null) return;
            var source = Resources.Load<Texture2D>("OralMap/Monsters");
            if (source == null) return;
            oralPeepers = new Sprite[peepers.Length];
            for (int i = 0; i < peepers.Length; i++)
            {
                // Use the field's alpha-trimmed food, never an entire atlas/animation sheet.
                var sprite = oralPeepers[i] = OralMonsterRoster.CreateBody(source,i);
                peeperFrames[i] = new[] { sprite };
                var p = peepers[i];
                p.sprite = sprite;
                p.rectTransform.sizeDelta = new Vector2(64,57);
                p.rectTransform.anchoredPosition = new Vector2(0,2);
            }
        }
        void SetColonLabels()
        {
            heading.text="대장으로 이동 중…";
            foreach(var label in GetComponentsInChildren<TextMeshProUGUI>())if(label.name=="Stage")label.text="STAGE 02  ·  대장";
        }
        public void CompleteStageTransfer(){SetLoadingPriority(false);running=false;Destroy(gameObject);}
        // Keep the departure overlay and its progress when the shared scene becomes stage two.
        public void ContinueAsColonTransfer()
        {
            transferProgressStart=Progress;
            ownsPause=false;
            SetColonLabels();
        }
        public void ContinueAsOralTransfer()
        {
            transferProgressStart = Progress;
            ownsPause = false;
            SetOralLabels();
        }
        public void SetTransferProgress(float progress)
        {
            SetProgress(Mathf.Max(Progress,Mathf.Lerp(transferProgressStart,1,Mathf.Clamp01(progress))));
        }
        public IEnumerator PlayEnergyAbsorption()
        {
            if(AbsorbingEnergy)yield break;
            AbsorbingEnergy=true;
            var priorHeading=heading.text;
            var layer=Fixed("변비왕 성장 흡수",frame,new Rect(150,175,980,445));
            BoxAt("흡수 연출 배경",layer,new Rect(0,0,980,445),new Color(.08f,.035f,.12f,.94f));
            Label("흡수 안내","다음 스테이지로 가는 힘을 가로채는 변비왕!",layer,new Rect(25,385,930,40),27,Cream);
            var hero=BoxAt("흡수당하는 출전 캐릭터",layer,new Rect(115,95,195,225),Color.white);
            hero.sprite=frames[0];hero.preserveAspect=true;
            var king=BoxAt("변비왕",layer,new Rect(620,75,305,320),Color.white);
            king.sprite=ConstipationKingVisual.Get("Body");king.preserveAspect=true;
            Label("남은 출전 장비","처음 선택한 무기와 유물은 지켰어요",layer,new Rect(25,20,930,40),24,new Color(.7f,.95f,.84f));
            var badges=new TextMeshProUGUI[3];
            string[] labels={"증강","스킬 강화","추가 장비"};
            for(int i=0;i<badges.Length;i++)badges[i]=Label("흡수되는 성장 "+i,labels[i],layer,new Rect(210,175,155,34),20,new Color(.8f,.66f,1));
            var sparks=new Graphic[15];
            for(int i=0;i<sparks.Length;i++)
            {
                var dot=Fixed("흡수 빛 "+i,layer,new Rect(0,0,9+i%3*3,9+i%3*3)).gameObject.AddComponent<StageEntryShadow>();
                dot.color=new Color(.8f,.65f,1,.8f);dot.raycastTarget=false;sparks[i]=dot;
            }
            heading.text="변비왕에게 성장 에너지를 빼앗겼어요…";
            try
            {
                bool reduced=GamePreferences.Current.reducedMotion;
                for(float time=0;time<2.1f;time+=Time.unscaledDeltaTime)
                {
                    float p=Mathf.Clamp01(time/2.1f);
                    hero.color=Color.Lerp(Color.white,new Color(.65f,.72f,.8f),p);
                    if(!reduced)king.rectTransform.localScale=Vector3.one*(1+Mathf.Sin(time*5)*.018f);
                    for(int i=0;i<badges.Length;i++)
                    {
                        float q=Mathf.Clamp01((p-i*.15f)*1.7f);
                        badges[i].rectTransform.anchoredPosition=reduced?new Vector2(260,250-i*45):Vector2.Lerp(new Vector2(210,250-i*45),new Vector2(705,210),q);
                        badges[i].rectTransform.localScale=Vector3.one*(reduced?1:1-q*.65f);
                        badges[i].color=new Color(.83f,.72f,1,1-q);
                    }
                    for(int i=0;i<sparks.Length;i++)
                    {
                        float q=Mathf.Repeat(time*.65f+i/(float)sparks.Length,1);
                        sparks[i].gameObject.SetActive(!reduced);
                        sparks[i].rectTransform.anchoredPosition=Vector2.Lerp(new Vector2(260,145+i%5*20),new Vector2(750,215),q)+Vector2.up*Mathf.Sin(q*Mathf.PI)*30;
                        sparks[i].color=new Color(.8f,.65f,1,Mathf.Sin(q*Mathf.PI)*.85f);
                    }
                    yield return null;
                }
            }
            finally
            {
                AbsorbingEnergy=false;
                if(layer!=null)Destroy(layer.gameObject);
                heading.text=priorHeading;
            }
        }
        public void ReturnToMenu(string message)
        {
            running=true;
            heading.text=message;
            DontDestroyOnLoad(gameObject);
            StartCoroutine(ReturnToMenuRoutine());
        }
        IEnumerator ReturnToMenuRoutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            ownsPause=false;Time.timeScale=1;
            var back=SceneManager.LoadSceneAsync(0);
            while(back!=null&&!back.isDone)yield return null;
            CompleteStageTransfer();
        }

        IEnumerator Load()
        {
            // Let the complete overlay render before starting IO / scene deserialization.
            yield return null;
            yield return null;
            // Rehearsal uses a fresh actor; purchased items stay equipped in the lobby until departure.
            if (entryStage != 1) SetLoadingPriority(true);
            try { operation = SceneManager.LoadSceneAsync(1, LoadSceneMode.Single); }
            catch (Exception error) { Debug.LogException(error); Fail(); yield break; }
            if (operation == null) { Fail(); yield break; }
            operation.allowSceneActivation = false;
            while (operation.progress < .9f || (entryStage == 1 && Progress < ReadyProgress - .0001f))
            {
                float target = NormalizedProgress(operation.progress);
                SetProgress(entryStage == 1 ? Mathf.MoveTowards(Progress, target, Time.unscaledDeltaTime * .8f) : target * .72f);
                yield return null;
            }
            if (entryStage != 1) SetProgress(ReadyProgress * .72f);
            // Reserve the rest of the route for placement in the destination field.
            heading.text = practiceBeforeStage ? "위장 연습장을 준비하고 있어요…" : entryStage==0?"구강 진입과 필드 이벤트를 준비하고 있습니다…":entryStage==2?"대장 진입과 필드 오브젝트를 준비하고 있습니다…":"위장과 필드 오브젝트를 준비하고 있습니다…";
            ownsPause = true;
            Time.timeScale = 0; // No combat or timer elapses beneath the activation frame.
            operation.allowSceneActivation = true;
            while (!operation.isDone) yield return null;
            yield return null; // LevelManager.Start finishes while the game is still paused.
            float deadline=Time.realtimeSinceStartup+60;
            while(true)
            {
                var level=FindObjectOfType<LevelManager>();
                var layout=level!=null?level.GetComponent<FieldObjectLayout>():null;
                if(level!=null&&level.InitialFieldObjectsReady)break;
                if((layout!=null&&layout.Failed)||Time.realtimeSinceStartup>deadline)
                {
                    heading.text="필드 준비에 실패했습니다. 메인 화면으로 돌아갑니다.";
                    yield return new WaitForSecondsRealtime(1);
                    var back=SceneManager.LoadSceneAsync(0);while(back!=null&&!back.isDone)yield return null;
                    Fail();yield break;
                }
                yield return null;
            }
            if (practiceBeforeStage)
            {
                var level = FindObjectOfType<LevelManager>();
                level.SetRunFlowPaused(true);
                level.EntityManager.SetFieldMonsterRuntimeSuspended(true);
                var overlay = GetComponent<Canvas>();
                SetLoadingPriority(false);
                overlay.enabled = false;
                GStarGaugeIntro.Show(level);
                while (GStarGaugeIntro.IsOpen) yield return null;
                running = false;
                var training = GStarControlPractice.Show(level);
                RestorePause();
                while (training != null && !training.Complete) yield return null;
                if (training == null)
                {
                    overlay.enabled = true;
                    ReturnToMenu("연습을 다시 준비하려면 출전 준비로 돌아가 주세요.");
                    yield break;
                }
                training.Finish();
                GStarControlPractice.RememberDeparture(true);
                overlay.enabled = true;
                running = true;
                ownsPause = true;
                Time.timeScale = 0;
                practiceBeforeStage = false;
                CrossSceneData.StartingLobbyItems = LobbyLoadoutData.ConsumeSelectedCarryItems();
                if (entryStage == 2) SetColonLabels();
                else if (entryStage == 0) SetOralLabels();
                else
                {
                    heading.text = "위장으로 이동 중…";
                    foreach (var label in GetComponentsInChildren<TextMeshProUGUI>())
                        if (label.name == "Stage") label.text = "STAGE 01  ·  위장";
                }
                SetProgress(0);
                yield return Load();
                yield break;
            }
            if(entryStage==2||entryStage==0)
            {
                var level=FindObjectOfType<LevelManager>();
                // Hand off without exposing a playable stage-one frame. The normal
                // colon transfer owns loading, full placement and the inlet opening.
                level.SetRunFlowPaused(true);level.EntityManager.SetFieldMonsterRuntimeSuspended(true);
                RunScore.Exclude(entryStage==0?"스테이지 0 구강 직접 입장":"스테이지 2 임시 직접 입장");
                ownsPause=false;Time.timeScale=1;
                if(!(entryStage==0?StageProgression.Ensure(level).BeginDirectOral(true,this):StageProgression.Ensure(level).BeginDirectColon(this)))
                {ReturnToMenu("스테이지 진입에 실패했습니다. 메인 화면으로 돌아갑니다.");yield break;}
                yield break;
            }
            heading.text="필드 배치 완료 · 출전 준비 완료";
            while(Progress<1)
            {
                SetProgress(Mathf.MoveTowards(Progress,1,Time.unscaledDeltaTime*.2f));
                yield return null;
            }
            running = false;
            RestorePause();
            Destroy(gameObject);
        }

        void Fail()
        {
            running = false;
            var callback = failed;
            Destroy(gameObject);
            callback?.Invoke();
        }
        void RestorePause()
        {
            if (!ownsPause) return;
            // Other pause owners must not be resumed by this overlay.
            if (!TutorialGuide.IsOpen && Time.timeScale == 0) Time.timeScale = 1;
            ownsPause = false;
        }
        void OnDestroy()
        {
            SetLoadingPriority(false);
            RestorePause();
            if (Instance == this) Instance = null;
            if (oralPeepers != null)
                foreach (var sprite in oralPeepers) if (sprite != null) Destroy(sprite);

        }

        public static float NormalizedProgress(float raw) => Mathf.Clamp01(raw / .9f) * ReadyProgress;
        public static Vector2 Route(float progress)
        {
            float t = Mathf.Clamp01(progress), u = 1-t;
            return u*u*u*new Vector2(275,215) + 3*u*u*t*new Vector2(750,232)
                 + 3*u*t*t*new Vector2(977,398) + t*t*t*new Vector2(1055,478);
        }
        public static float Perspective(float progress) => Mathf.Lerp(1,.07f,Mathf.Clamp01(progress));
        public void SetProgress(float progress)
        {
            Progress = Mathf.Clamp01(progress);
            if (fill == null) return;
            fill.anchorMax = new Vector2(Progress,1);
            tip.anchorMin = tip.anchorMax = new Vector2(Progress,.5f);
            percentage.text = Mathf.FloorToInt(Progress * 100) + "%";
            DrawRunner();
        }
        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            frame.localScale = Vector3.one * Mathf.Min(surface.rect.width/1280, surface.rect.height/720);
            DrawRunner();
            for (int i=0; i<peepers.Length; i++)
            {
                var sequence=peeperFrames[i];
                if (sequence == null || sequence.Length == 0) continue;
                peepers[i].sprite=sequence[GamePreferences.Current.reducedMotion ? 0 : (int)(elapsed/.22f+i)%sequence.Length];
                // Leave the entire oral silhouette inside the crevice's 70x65 viewport.
                float baseline = oralPeepers != null ? 3f : -5f;
                float bob = GamePreferences.Current.reducedMotion ? 0 : Mathf.Sin(elapsed*1.6f+i*2) * (oralPeepers != null ? 2.5f : 5f);
                peepers[i].rectTransform.anchoredPosition = new Vector2(0,baseline+bob);
            }
        }
        void DrawRunner()
        {
            if (runner == null || frames == null || frames.Length == 0) return;
            bool reduced=GamePreferences.Current.reducedMotion;
            float frameTime=CharacterKey=="Hyuki"?.12f:.085f;
            runner.sprite=frames[reduced ? 0 : (int)(elapsed/frameTime)%frames.Length];
            float scale=Perspective(Progress);
            float hop=reduced ? 0 : Mathf.Abs(Mathf.Sin(elapsed*Mathf.PI/.34f))*4*scale;
            runner.rectTransform.anchoredPosition=Route(Progress)+Vector2.up*hop;
            runner.rectTransform.localScale=Vector3.one*scale;
            float alpha=1-Mathf.InverseLerp(.94f,1,Progress);
            runner.color=new Color(1,1,1,alpha);
            shadow.rectTransform.anchoredPosition=Route(Progress)+Vector2.up*2;
            shadow.rectTransform.localScale=new Vector3(scale*(1-hop/45),scale,1);
            shadow.color=new Color(.3f,.07f,.12f,.24f*alpha);
        }

        void Build()
        {
            art=Resources.Load<StageEntryLoadingArt>("StageEntryLoadingArt");
            if (art == null) throw new InvalidOperationException("StageEntryLoadingArt is missing.");
            frames=art.Runner(CharacterKey);
            if(frames==null || frames.Length!=8) throw new InvalidOperationException("Missing rear running frames for "+CharacterKey);
            var canvas=gameObject.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=32760;
            gameObject.AddComponent<GraphicRaycaster>();
            var scaler=gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            surface=(RectTransform)transform;
            Box("Letterbox",surface,Vector2.zero,Vector2.one,new Color(.18f,.07f,.13f)).raycastTarget=true;
            frame=Rect("1280x720 stage",surface,new Vector2(.5f,.5f),new Vector2(.5f,.5f));frame.sizeDelta=new Vector2(1280,720);
            var backdrop=Box("Soft stomach corridor",frame,Vector2.zero,Vector2.one,Color.white);backdrop.sprite=art.corridor;
            font = TrainingUITheme.Font;
            Label("Title","24시간의 사투",frame,new Rect(40,639,550,60),34,Cream,TextAlignmentOptions.Left);
            float badgeWidth = CampaignLanguage.IsEnglish ? 285 : 233;
            var badge=Plate("Stage badge",frame,new Rect(1238-badgeWidth,638,badgeWidth,53),new Color(.09f,.39f,.38f),Cream);
            Label("Stage","STAGE 01  ·  위장",badge,new Rect(0,0,badgeWidth,53),22,Ink);

            peepers=new Image[3];peeperFrames=new[]{art.bacteria,art.slime,art.bacteria};
            Vector2[] positions={new Vector2(45,434),new Vector2(549,350),new Vector2(1170,410)};
            for(int i=0;i<3;i++)
            {
                var hole=Fixed("Wall crevice "+i,frame,new Rect(positions[i].x-35,positions[i].y-24,70,65));
                hole.gameObject.AddComponent<RectMask2D>();
                var image=Box("Existing scene monster",hole,new Vector2(.5f,0),new Vector2(.5f,0),Color.white);
                image.rectTransform.pivot=new Vector2(.5f,0);image.rectTransform.sizeDelta=new Vector2(63,65);image.preserveAspect=true;peepers[i]=image;
            }
            shadow=Rect("Runner ground shadow",frame,Vector2.zero,Vector2.zero).gameObject.AddComponent<StageEntryShadow>();
            shadow.raycastTarget=false;
            shadow.rectTransform.sizeDelta=new Vector2(83,12);
            runner=Box("Selected character rear run",frame,Vector2.zero,Vector2.zero,Color.white);
            runner.rectTransform.pivot=new Vector2(.5f,0);
            baseRunnerHeight=CharacterKey=="Hyuki"?164:CharacterKey=="Ari"?128:148;
            runner.rectTransform.sizeDelta=new Vector2(baseRunnerHeight*frames[0].rect.width/frames[0].rect.height,baseRunnerHeight);
            runner.preserveAspect=true;

            var panel=Plate("Mint medicine loading panel",frame,new Rect(150,23,980,139),Ink,new Color(.075f,.27f,.29f,.97f));
            heading=Label("Loading heading","위장으로 이동 중…",panel,new Rect(64,80,852,52),28,Cream);
            var track=Plate("Gauge gold rim",panel,new Rect(110,49,760,25),new Color(.91f,.73f,.36f),new Color(.025f,.16f,.2f));
            var inner=Fixed("Gauge content",track,new Rect(5,5,750,15));
            fill=Box("Actual load fill",inner,Vector2.zero,Vector2.one,new Color(.39f,.85f,.67f)).rectTransform;
            Box("Fill highlight",fill,new Vector2(0,.67f),Vector2.one,new Color(.91f,.96f,.66f));
            var tipImage=Box("Needle progress pointer",inner,new Vector2(0,.5f),new Vector2(0,.5f),Cream);
            tip=tipImage.rectTransform;tip.sizeDelta=new Vector2(32,24);
            tipImage.sprite=Resources.Load<ApothecaryUIConfig>("ApothecaryUIConfig")?.basicNeedle;tipImage.preserveAspect=true;
            percentage=Label("Progress percent","0%",panel,new Rect(883,44,70,34),19,Cream);
            Label("Tip","TIP   캐릭터와 시작 침은 따로 선택할 수 있어요.",panel,new Rect(100,11,780,27),18,new Color(.75f,.91f,.85f));
            // Small cream/gold corner stitches; no herb clutter or large ornaments.
            foreach(float x in new[]{18f,948f})foreach(float y in new[]{18f,107f})
                BoxAt("Corner stitch",panel,new Rect(x,y,14,3),new Color(.91f,.73f,.36f));
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;return rect;
        }
        static RectTransform Fixed(string name,Transform parent,Rect bounds)
        {var r=Rect(name,parent,Vector2.zero,Vector2.zero);r.pivot=Vector2.zero;r.anchoredPosition=bounds.position;r.sizeDelta=bounds.size;return r;}
        static Image Box(string name,Transform parent,Vector2 min,Vector2 max,Color color)
        {var image=Rect(name,parent,min,max).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        static Image BoxAt(string name,Transform parent,Rect bounds,Color color)
        {var image=Fixed(name,parent,bounds).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        static RectTransform Plate(string name,Transform parent,Rect bounds,Color border,Color inside)
        {
            var root=Fixed(name,parent,bounds);float w=bounds.width,h=bounds.height;
            BoxAt("Stepped outer rim",root,new Rect(3,0,w-6,h),border);BoxAt("Stepped side rim",root,new Rect(0,3,w,h-6),border);
            BoxAt("Inset",root,new Rect(4,4,w-8,h-8),inside);return root;
        }
        TextMeshProUGUI Label(string name,string text,Transform parent,Rect bounds,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.Center)
        {
            var label=Fixed(name,parent,bounds).gameObject.AddComponent<TextMeshProUGUI>().ForCampaign();label.text=text;label.font=font;label.fontSize=size;
            label.alignment=align;label.color=color;label.raycastTarget=false;label.enableWordWrapping=false;return label;
        }
    }

    // Native UI geometry, so the contact shadow stays soft and oval at every perspective scale.
    public sealed class StageEntryShadow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;const int segments=32;
            mesh.AddVert(r.center,color,Vector2.zero);
            for(int i=0;i<=segments;i++)
            {
                float angle=i*Mathf.PI*2/segments;
                mesh.AddVert(r.center+new Vector2(Mathf.Cos(angle)*r.width*.5f,Mathf.Sin(angle)*r.height*.5f),color,Vector2.zero);
                if(i>0)mesh.AddTriangle(0,i,i+1);
            }
        }
    }
}
