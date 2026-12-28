using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace RR.Frontend
{
    public partial class GarageFrontend : MonoBehaviour
    {
        public GarageService Service { get; private set; }
        public string ScreenName { get; private set; } = "main";
        public static GarageFrontend Instance { get; private set; }
        private GarageAssets assets;
        private RectTransform page, safe;
        private Canvas canvas;
        private string filter = "all", tab = "cars", message = "";
        private int carIndex;
        private bool sandbox;
        private GarageService liveService;
        private GarageMockBilling mock;
        private AudioSource menuMusic;
        private string returnScreen = "main";
        private int selectedLevel;
        private bool loadingRace;
        public delegate bool SaveRaceResult(out int award, out string error);
        private CampaignStage resultStage;
        private int resultPlace, resultRacers, resultCoins, resultCoinTotal, resultAward;
        private float resultSeconds, resultBonusProgress;
        private bool resultBonus, resultBonusPreviouslyCompleted, resultSaved;
        private bool resultAdDue, resultNavigationPending;
        private SaveRaceResult saveResult;
        private readonly Color ink = new Color(.035f,.045f,.06f), steel = new Color(.12f,.16f,.21f), orange = new Color(.95f,.29f,.045f);
        private void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            assets = Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
            var verifier = new GarageEntitlementVerifier("", "", "", Application.identifier);
            try
            {
                Service = new GarageService(GarageCatalog.Load(), GarageSettings.Load(),
                    new GarageFileStore(Path.Combine(Application.persistentDataPath, "rr-garage-v1.json")),
                    (car, skin) => assets && assets.PreviewSkin(car, skin), verifier.Verify, requireAccountForUnlocks: true);
            }
            catch (Exception e) { Debug.LogException(e); enabled = false; return; }
            liveService = Service;
            menuMusic=gameObject.AddComponent<AudioSource>();menuMusic.clip=assets.titleMusic;menuMusic.loop=true;menuMusic.volume=.45f;if(menuMusic.clip)menuMusic.Play();
            var root = new GameObject("Garage Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false); canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280,720); scaler.matchWidthOrHeight = 1;
            safe = Panel(root.transform, "Safe area", Vector2.zero, Vector2.one, Color.clear);
            EnsureEvents(); SceneManager.sceneLoaded += Loaded;
            GarageGoogleIdentity.Changed += RefreshGoogleAccount;
            Draw();
        }
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= Loaded;
            GarageGoogleIdentity.Changed -= RefreshGoogleAccount;
            if (Instance == this) Instance = null;
        }
        private void Update()
        {
            if (!safe || Service==null) return;
            if(menuMusic)menuMusic.mute=!Service.Profile.music||!canvas.gameObject.activeSelf||ScreenName=="results";
            if(canvas.gameObject.activeSelf&&ScreenName!="main"&&ScreenName!="results"&&Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)Navigate(BackScreen());
            var area = UnityEngine.Screen.safeArea;
            safe.anchorMin = new Vector2(area.xMin / UnityEngine.Screen.width, area.yMin / UnityEngine.Screen.height);
            safe.anchorMax = new Vector2(area.xMax / UnityEngine.Screen.width, area.yMax / UnityEngine.Screen.height);
        }
        private void Loaded(Scene scene, LoadSceneMode mode)
        {
            EnsureEvents();
            loadingRace = false;
            if (scene.name == "MainMenu") { canvas.gameObject.SetActive(true); var screen = returnScreen; returnScreen = "main"; Navigate(screen); }
            else if (GarageRaceSession.Active) { canvas.gameObject.SetActive(false); saveResult = null; GarageRaceSession.Install(scene, Service, assets); }
        }
        private void EnsureEvents()
        {
            if (FindFirstObjectByType<EventSystem>()) return;
            var events = new GameObject("Garage input", typeof(EventSystem), typeof(InputSystemUIInputModule)); events.transform.SetParent(transform, false);
        }
        private string garageBack = "main";
        private string BackScreen() => ScreenName switch
        {
            "garage" => garageBack,
            "briefing" => "levels",
            "coins" => "store",
            _ => "main"
        };
        public void Navigate(string screen)
        {
            if (screen == "store" && ScreenName != "store")
            {
                filter = "original";
                tab = "cars";
                carIndex = 0;
                previewSkin = null;
            }
            if (screen == "garage" && ScreenName != "garage")
            {
                garageBack = ScreenName is "briefing" or "results" ? "briefing" : ScreenName == "levels" ? "levels" : "main";
                tab = "cars";
                previewSkin = null;
                carIndex = Array.FindIndex(GridCars(), car => car.id == Service.Profile.selectedCar);
                if (carIndex < 0)
                {
                    filter = "all";
                    carIndex = Math.Max(0, Array.FindIndex(GridCars(), car => car.id == Service.Profile.selectedCar));
                }
            }
            transitioning = ScreenName != screen;
            ScreenName = screen;
            message = "";
            Draw();
        }
        private RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color; return rt;
        }
        private TextMeshProUGUI Label(Transform parent, string text, Vector2 min, Vector2 max, int size = 20, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>(); rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = new Vector2(3,1); rt.offsetMax = new Vector2(-3,-1);
            var label = go.GetComponent<TextMeshProUGUI>();label.text=text;label.font=assets.titleFont;
            label.fontSize=size/Mathf.Min(1,Mathf.Max(.5f,canvas?canvas.scaleFactor:1));label.enableAutoSizing=false;label.color=Color.white;label.raycastTarget=false;
            label.alignment=align==TextAnchor.MiddleCenter?TextAlignmentOptions.Center:align==TextAnchor.MiddleRight?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Ellipsis;
            return label;
        }
        private Button Button(string title, Vector2 min, Vector2 max, Action action, bool interactable = true, Transform parent = null)
        {
            var rt = Panel(parent ? parent : page, title, min, max, ink);
            var face = Panel(rt, "Face", new Vector2(.015f,.045f), new Vector2(.985f,.955f), orange);
            if(assets.buttonFace){face.GetComponent<Image>().sprite=assets.buttonFace;face.GetComponent<Image>().color=Color.white;}
            var text = Label(face, title, Vector2.zero, Vector2.one, title.Contains("\n") ? 18 : 22, TextAnchor.MiddleCenter);
            text.raycastTarget = false; face.GetComponent<Image>().raycastTarget = false;
            var button = rt.gameObject.AddComponent<Button>(); button.targetGraphic = rt.GetComponent<Image>(); button.interactable = interactable;
            if(assets.buttonFace){rt.GetComponent<Image>().color=Color.clear;button.targetGraphic=face.GetComponent<Image>();}
            var colors=button.colors;colors.highlightedColor=new Color(1,.32f,.20f);colors.pressedColor=new Color(.85f,.16f,.10f);colors.fadeDuration=.08f;button.colors=colors;
            if (!interactable) { face.GetComponent<Image>().color = new Color(.23f,.26f,.29f); text.color = new Color(.65f,.68f,.72f); }
            button.onClick.AddListener(() => action()); return button;
        }
        public void Draw()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
                if (transitionPage) Destroy(transitionPage.gameObject);
                if (fadePanel) Destroy(fadePanel.gameObject);
            }
            if (page)
            {
                if (transitioning) transitionPage = page;
                else { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            }
            page = Panel(safe, "Page " + ScreenName, Vector2.zero, Vector2.one, ink);
            bool customChrome = ScreenName is "main" or "settings" or "store" or "coins" or "garage" or "levels" or "briefing" or "results";
            if(!customChrome && assets.blueBackdrop)
            {
                var wall=new GameObject("Original blue checkered flag",typeof(RectTransform),typeof(Image));wall.transform.SetParent(page,false);
                var rt=wall.GetComponent<RectTransform>();rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
                var image=wall.GetComponent<Image>();image.sprite=assets.blueBackdrop;image.color=ScreenName=="results"?new Color(.29f,.32f,.52f,1):new Color(.73f,.76f,.88f,1);image.raycastTarget=false;
            }
            if(!customChrome && ScreenName!="results")Label(page, (ScreenName=="garage"||ScreenName=="store")?"THE RENEGADE GARAGE":ScreenName=="levels"?"SELECT A LEVEL":ScreenName=="briefing"?GarageCampaign.Stage(selectedLevel)?.Title.ToUpperInvariant() ?? "RACE BRIEFING":ScreenName.ToUpper(),new Vector2(.25f,.91f),new Vector2(.75f,.99f),32,TextAnchor.MiddleCenter);
            if (!customChrome) CoinAmount(page,Service.Profile.coins,new Vector2(.025f,.92f),new Vector2(.23f,.985f),24,"Coin balance");
            if (!customChrome && ScreenName!="results") Button("‹ BACK", new Vector2(.035f,.035f), new Vector2(.17f,.11f), () => Navigate(BackScreen()));
            if (!customChrome) Label(page, message, new Vector2(.19f,.001f), new Vector2(.97f,.055f), 17, TextAnchor.MiddleRight);
            switch (ScreenName)
            {
                case "main": Main(); break;
                case "levels": Levels(); break;
                case "briefing": Briefing(); break;
                case "results": RaceResults(); break;
                case "settings": Settings(); break;
                case "store": Store(); break;
                case "coins": CoinShop(); break;
                default: Garage(); break;
            }
            if (transitioning)
            {
                transitioning = false;
                fadeRoutine = StartCoroutine(FadeMenu());
            }
        }

        private System.Collections.IEnumerator FadeMenu()
        {
            if (transitionPage) transitionPage.SetAsLastSibling();
            fadePanel = Panel(safe,"Menu fade",Vector2.zero,Vector2.one,Color.clear);
            var veil = fadePanel.GetComponent<Image>();
            veil.raycastTarget = false;
            float elapsed = 0;
            while (elapsed < .32f)
            {
                elapsed += Time.unscaledDeltaTime;
                veil.color = new Color(0,0,0,elapsed < .12f ? elapsed/.12f : 1-(elapsed-.12f)/.20f);
                if (elapsed >= .12f && transitionPage) transitionPage.gameObject.SetActive(false);
                yield return null;
            }
            if (transitionPage) Destroy(transitionPage.gameObject);
            if (fadePanel) Destroy(fadePanel.gameObject);
            fadeRoutine = null;
        }
        private bool CanRace(int level) => level <= GarageCampaign.OriginalCount && GarageCampaign.Stage(level) != null &&
            level <= Service.Profile.highestLevel && GarageRaceSession.ScenePath(level) != null;

        private TextMeshProUGUI mapTitle, mapSubtitle, mapMissionOne, mapMissionTwo, mapRecord, mapPlayCaption;
        private Button mapPlay;
        private readonly System.Collections.Generic.Dictionary<int, AtlasTab> mapFaces = new();
        private bool transitioning;
        private RectTransform transitionPage, fadePanel;
        private Coroutine fadeRoutine;
        private static readonly int[] MapOrder =
        {
            1, 2, 7, 8, 11, 14,
            6, 12, 16, 3, 9, 15,
            4, 13, 17, 5, 10, 18
        };

        // The tab bounds match the painted buttons on the 1672 × 941 atlas.
        private static readonly int[,] AtlasTabLeft =
        {
            { 203, 378, 554, 926, 1103, 1281 },
            { 194, 371, 550, 922, 1100, 1279 },
            { 186, 365, 548, 923, 1100, 1279 }
        };
        private static readonly int[] AtlasTabTop = { 271, 488, 714 };
        private static readonly int[] AtlasTabBottom = { 320, 539, 767 };

        private void Levels()
        {
            mapFaces.Clear();
            if (GarageCampaign.Stage(selectedLevel) == null || selectedLevel > GarageCampaign.OriginalCount)
                selectedLevel = Mathf.Clamp(Service.Profile.highestLevel, 1, GarageCampaign.OriginalCount);

            var artwork = Resources.Load<Texture2D>("RRFrontend/DesertRouteAtlas");
            var frame = Panel(page, "Desert Route Atlas", Vector2.zero, Vector2.one, ComicInk);
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1672f / 941f;
            if (artwork)
                MainMenuArtwork(frame, "Illustrated route atlas", artwork, Vector2.zero, Vector2.one);
            else
                StoreCaption(frame, "SELECT A LEVEL", new Vector2(.24f,.895f), new Vector2(.76f,.99f), 58, ComicCream);

            var balance = StorePlate(frame, "Coin balance", new Vector2(.815f,.918f), new Vector2(.968f,.98f), ComicInk,
                accent: ComicCream);
            StoreCredits(balance, Service.Profile.coins, 37, ComicCream, .02f, .97f);

            for (int index = 0; index < MapOrder.Length; index++)
            {
                int row = index / 6;
                int x = AtlasTabLeft[row, index % 6];
                MapCard(frame, MapOrder[index], new Vector2(x / 1672f, 1 - AtlasTabBottom[row] / 941f),
                    new Vector2((x + 183) / 1672f, 1 - AtlasTabTop[row] / 941f), artwork != null);
            }

            var footer = Panel(frame, "Selected level details", new Vector2(.023f,.019f), new Vector2(.974f,.154f),
                artwork ? Color.clear : ComicCream);
            footer.GetComponent<Image>().raycastTarget = false;
            StoreButton(footer, "‹ BACK", new Vector2(.002f,.18f), new Vector2(.136f,.81f),
                ComicTeal, () => Navigate(BackScreen()), 40, lightText: true);
            ComicShape(footer, "Title divider", new Vector2(.153f,.24f), new Vector2(.155f,.89f), ComicInk);
            ComicShape(footer, "Play divider", new Vector2(.769f,.16f), new Vector2(.771f,.89f), ComicInk);
            mapTitle = AtlasCaption(footer, new Vector2(.169f,.54f), new Vector2(.455f,.92f), 44);
            mapSubtitle = AtlasCaption(footer, new Vector2(.169f,.27f), new Vector2(.455f,.55f), 30);
            mapMissionOne = AtlasCaption(footer, new Vector2(.465f,.595f), new Vector2(.755f,.91f), 28);
            mapMissionTwo = AtlasCaption(footer, new Vector2(.465f,.27f), new Vector2(.755f,.58f), 28);
            mapRecord = AtlasCaption(footer, new Vector2(.169f,.012f), new Vector2(.752f,.26f), 23);
            var play = StorePlate(footer, "Play selected level", new Vector2(.789f,.12f), new Vector2(.998f,.875f),
                StoreOrange, () => { if (CanRace(selectedLevel)) Navigate("briefing"); });
            mapPlay = play.parent.GetComponent<Button>();
            mapPlayCaption = StoreCaption(play, "PLAY", Vector2.zero, Vector2.one, 64, ComicCream);
            PreviewLevel(selectedLevel);
            if (Service.Profile.campaignComplete)
                StoreCaption(frame, "CAMPAIGN COMPLETE", new Vector2(.024f,.923f), new Vector2(.206f,.98f), 28, ComicCream);
        }

        private TextMeshProUGUI AtlasCaption(Transform parent, Vector2 min, Vector2 max, int size)
        {
            var caption = StoreCaption(parent, "", min, max, size, ComicInk, TextAnchor.MiddleLeft);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.richText = true;
            return caption;
        }

        private void MapCard(Transform parent, int level, Vector2 min, Vector2 max, bool paintedTabs)
        {
            bool open = CanRace(level);
            var card = new GameObject($"Level {level}", typeof(RectTransform), typeof(CanvasRenderer), typeof(AtlasTab), typeof(Button));
            card.transform.SetParent(parent, false);
            var face = card.GetComponent<AtlasTab>();
            face.rectTransform.anchorMin = min;
            face.rectTransform.anchorMax = max;
            face.rectTransform.offsetMin = face.rectTransform.offsetMax = Vector2.zero;
            face.IdleColor = open ? (paintedTabs ? Color.clear : ComicTeal) : new Color(.08f,.13f,.17f,.80f);
            mapFaces[level] = face;

            var button = card.GetComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { selectedLevel = level; PreviewLevel(level); });
            StoreCaption(card.transform, level.ToString(), new Vector2(.145f,.01f), new Vector2(.46f,.99f), 68, ComicCream);
            if (!open)
            {
                var locked = Art(card.transform, Resources.Load<Sprite>("RRFrontend/Map/lock"),
                    new Vector2(.52f,.23f), new Vector2(.83f,.77f));
                locked.preserveAspect = true;
                return;
            }

            int completed = (Service.MissionCleared(level, false) ? 1 : 0) +
                (Service.MissionCleared(level, true) ? 1 : 0);
            var counter = ComicShape(card.transform, "Missions completed", new Vector2(.46f,.26f),
                new Vector2(.85f,.84f), ComicInk, .14f);
            StoreCaption(counter.rectTransform, $"{completed} / 2", new Vector2(.04f,.12f),
                new Vector2(.96f,.98f), 39, ComicCream);
        }

        private void PreviewLevel(int level)
        {
            var stage = GarageCampaign.Stage(level);
            if (stage == null) return;

            foreach (var entry in mapFaces)
            {
                if (entry.Value)
                    entry.Value.color = entry.Key == level ? StoreOrange : entry.Value.IdleColor;
            }

            bool open = CanRace(level);
            mapPlay.interactable = open;
            mapPlay.targetGraphic.color = open ? StoreOrange : StoreMuted;
            mapPlayCaption.text = open ? "PLAY" : "LOCKED";
            mapPlayCaption.color = open ? ComicCream : ComicInk;
            mapTitle.text = $"LEVEL {level}";
            mapSubtitle.text = stage.Title.ToUpperInvariant();
            mapMissionOne.text = AtlasMission(stage.Requirement, Service.MissionCleared(level, false));
            mapMissionTwo.text = AtlasMission(stage.BonusRequirement, Service.MissionCleared(level, true));
            mapRecord.text = open ? RecordSummary(level) :
                $"Unlock in Level {level - 1} · {GarageCampaign.Stage(level - 1)?.Requirement}";
        }

        private static string AtlasMission(string goal, bool complete) =>
            complete ? $"<color=#007068>DONE</color>   {goal}" : $"<color=#9E4723>TO DO</color>   {goal}";

        private sealed class AtlasTab : MaskableGraphic
        {
            public Color IdleColor { get; set; }

            protected override void OnPopulateMesh(VertexHelper mesh)
            {
                mesh.Clear();
                var rect = GetPixelAdjustedRect();
                mesh.AddVert(new Vector2(rect.xMin, rect.yMin), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMin + rect.width * .15f, rect.yMax), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax - rect.width * .055f, rect.yMax), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax, rect.yMin + rect.height * .62f), color, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax - rect.width * .085f, rect.yMin), color, Vector2.zero);
                mesh.AddTriangle(0, 1, 2);
                mesh.AddTriangle(0, 2, 3);
                mesh.AddTriangle(0, 3, 4);
            }
        }

        private string RecordSummary(int level)
        {
            var record = Service.RecordFor(level);
            string place = record != null && record.bestPlace > 0 ? GarageCampaign.Ordinal(record.bestPlace) : "—";
            string time = record != null && record.bestSeconds > 0
                ? TimeSpan.FromSeconds(record.bestSeconds).ToString(@"m\:ss\.ff") : "—";
            string coins = record != null && record.coinTotal > 0 ? $"{record.bestCoins}/{record.coinTotal}" : "—";
            return $"Best place  {place}     Best time  {time}     Coins  {coins}     Best earnings  {record?.bestEarnings ?? 0:N0}";
        }

        private void Briefing()
        {
            var stage = GarageCampaign.Stage(selectedLevel);
            if (stage == null) return;

            var frame = Panel(page, "Pit Lane Briefing", Vector2.zero, Vector2.one, ComicTeal);
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1672f / 941f;
            var artwork = Resources.Load<Texture2D>("RRFrontend/PitLaneBriefing");
            if (artwork)
                MainMenuArtwork(frame, "Illustrated briefing backdrop", artwork, Vector2.zero, Vector2.one).raycastTarget = false;
            else
            {
                ComicShape(frame, "Title backing", new Vector2(.18f,.894f), new Vector2(.82f,1f), ComicInk);
                ComicShape(frame, "Level backing", new Vector2(.397f,.861f), new Vector2(.604f,.915f), StoreOrange);
            }

            BriefingText(frame, stage.Title.ToUpperInvariant(), new Vector2(.291f,.913f), new Vector2(.795f,.992f), 77, ComicCream);
            BriefingText(frame, $"LEVEL {stage.Level}", new Vector2(.449f,.859f), new Vector2(.593f,.907f), 43, ComicInk);
            var balance = StorePlate(frame, "Coin balance", new Vector2(.024f,.930f), new Vector2(.162f,.971f), ComicInk,
                accent: ComicCream);
            StoreCredits(balance, Service.Profile.coins, 32, ComicCream, .02f, .97f);

            var car = Service.Catalog.Car(Service.Profile.selectedCar);
            if (car != null)
            {
                BriefingText(frame, car.display_name.ToUpperInvariant(), new Vector2(.212f,.771f), new Vector2(.383f,.838f), 53, ComicCream);
                VehicleArt(frame, car, new Vector2(.139f,.509f), new Vector2(.426f,.749f), Service.SelectedSkin(car.id));
                var stats = Panel(frame, "Vehicle ratings", new Vector2(.095f,.272f), new Vector2(.438f,.488f), Color.clear);
                stats.GetComponent<Image>().raycastTarget = false;
                BriefingVehicleStats(stats, car);
            }

            bool open = CanRace(stage.Level);
            string introduction = open ? GarageCampaign.Briefing(stage.Level) :
                $"Unlock in Level {stage.Level - 1} · {GarageCampaign.Stage(stage.Level - 1)?.Requirement}";
            BriefingRecords(frame, stage.Level);
            BriefingText(frame, introduction, new Vector2(.531f,.294f), new Vector2(.943f,.322f), 24, ComicInk,
                TextAnchor.MiddleLeft);

            string unlock = stage.Next == 0 ? "Complete campaign · Unlock Legendary" : $"Unlock Level {stage.Next}";
            BriefingMission(frame, stage, .606f, .801f, "MISSION ONE", stage.Requirement, unlock, true);
            BriefingMission(frame, stage, .344f, .557f, "MISSION TWO", stage.BonusRequirement,
                BonusReward(stage).TrimStart(' ', '·'), false);

            if (!string.IsNullOrEmpty(message))
                BriefingText(frame, message, new Vector2(.245f,.034f), new Vector2(.354f,.139f), 23, ComicCream).textWrappingMode =
                    TextWrappingModes.Normal;
            StoreButton(frame, "‹ BACK", new Vector2(.019f,.030f), new Vector2(.242f,.136f), ComicTeal,
                () => Navigate(BackScreen()), 47, lightText: true);
            StoreButton(frame, "GARAGE", new Vector2(.366f,.030f), new Vector2(.605f,.136f), ComicTeal,
                () => Navigate("garage"), 53, lightText: true);
            StoreButton(frame, open ? "RACE" : "LOCKED", new Vector2(.637f,.024f), new Vector2(.977f,.143f), StoreOrange,
                () => StartRace(stage.Level), 84, enabled: open, lightText: open);
        }

        private TextMeshProUGUI BriefingText(Transform parent, string value, Vector2 min, Vector2 max, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var text = StoreCaption(parent, value, min, max, size, color, align);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontSizeMin = text.fontSizeMax * .35f;
            return text;
        }

        private void BriefingVehicleStats(Transform parent, GarageCar car)
        {
            var ratings = car.original_flash_stats;
            var stats = car.Premium
                ? new (string Label, float Value)[] { ("SPEED", car.speed), ("ACCELERATION", car.acceleration),
                    ("HANDLING", car.handling), ("DURABILITY", car.durability) }
                : new (string Label, float Value)[] { ("SPEED", ratings?.statsTopSpeed ?? 0),
                    ("ACCELERATION", ratings?.statsAcceleration ?? 0), ("TURBO", ratings?.statsTurbo ?? 0),
                    ("BRAKES", ratings?.statsBrakes ?? 0), ("GRIP", ratings?.statsGrip ?? 0),
                    ("SPIN", ratings?.statsSpinSpeed ?? 0), ("JUMP", ratings?.statsJumpPower ?? 0) };

            const float rowHeight = 1f / 7f;
            for (int i = 0; i < stats.Length; i++)
            {
                var (label, value) = stats[i];
                float y = .5f + (stats.Length * .5f - i - 1) * rowHeight;
                BriefingText(parent, label, new Vector2(.025f,y), new Vector2(.324f,y+rowHeight), 27, ComicCream,
                    TextAnchor.MiddleRight);
                var track = Panel(parent, label + " rating", new Vector2(.356f,y+rowHeight*.19f),
                    new Vector2(.887f,y+rowHeight*.81f), ComicInk);
                track.GetComponent<Image>().raycastTarget = false;
                var fill = Art(track, assets.statGradient, Vector2.zero, new Vector2(Mathf.Clamp01(value / 10f),1));
                fill.enabled = value > 0;
                for (int segment = 1; segment < 10; segment++)
                {
                    float x = segment / 10f;
                    ComicShape(track, "Rating tick", new Vector2(x-.004f,0), new Vector2(x+.004f,1), ComicInk);
                }
                BriefingText(parent, value.ToString("0.#"), new Vector2(.912f,y), new Vector2(.99f,y+rowHeight), 28, ComicCream);
            }
        }

        private (string Title, string Value)[] RaceRecordValues(int level)
        {
            var record = Service.RecordFor(level);
            return new (string Title, string Value)[]
            {
                ("BEST PLACE", record?.bestPlace > 0 ? GarageCampaign.Ordinal(record.bestPlace).ToUpperInvariant() : "—"),
                ("BEST TIME", record?.bestSeconds > 0 ? TimeSpan.FromSeconds(record.bestSeconds).ToString(@"m\:ss\.ff") : "—"),
                ("COINS", record?.coinTotal > 0 ? $"{record.bestCoins}/{record.coinTotal}" : "—"),
                ("EARNINGS", (record?.bestEarnings ?? 0).ToString("N0"))
            };
        }

        private void BriefingRecords(Transform frame, int level)
        {
            var values = RaceRecordValues(level);
            for (int i = 0; i < values.Length; i++)
            {
                float x = .142f + i * .182f;
                BriefingText(frame, values[i].Title, new Vector2(x,.169f), new Vector2(x+.099f,.234f), 30, ComicCream);
                BriefingText(frame, values[i].Value, new Vector2(x+.099f,.169f), new Vector2(x+.174f,.234f), 43,
                    new Color(1f,.69f,.13f));
                if (i < values.Length - 1)
                    ComicShape(frame, "Record divider", new Vector2(x+.178f,.181f), new Vector2(x+.180f,.222f), ComicCream);
            }
        }

        private void BriefingMission(Transform frame, CampaignStage stage, float bottom, float top, string title, string goal,
            string reward, bool primary)
        {
            var card = Panel(frame, title, new Vector2(.531f,bottom), new Vector2(.949f,top), Color.clear);
            card.GetComponent<Image>().raycastTarget = false;
            BriefingText(card, title, new Vector2(0,.664f), new Vector2(.61f,.99f), 63, ComicInk, TextAnchor.MiddleLeft);
            var goalText = BriefingText(card, goal, new Vector2(0,.343f), new Vector2(.684f,.667f), 43, ComicInk,
                TextAnchor.MiddleLeft);
            goalText.textWrappingMode = TextWrappingModes.Normal;
            var rewardPlate = ComicShape(card, "Reward label", new Vector2(0,.052f), new Vector2(.628f,.318f),
                new Color(1f,.66f,.14f), .20f);
            BriefingText(rewardPlate.rectTransform, reward, new Vector2(.043f,0), new Vector2(.976f,1), 37, ComicInk,
                TextAnchor.MiddleLeft);

            bool complete = Service.MissionCleared(stage.Level, !primary);
            var status = ComicShape(card, title + " status", new Vector2(.702f,.720f), new Vector2(.991f,.978f),
                complete ? new Color(.09f,.36f,.23f) : new Color(.72f,.22f,.06f), .21f);
            BriefingText(status.rectTransform, complete ? "COMPLETE" : "TO DO", Vector2.zero, Vector2.one, 36, ComicCream);

            var iconMin = new Vector2(.696f,.03f);
            var iconMax = new Vector2(.989f,.681f);
            var rewardCar = Service.Catalog.Car(primary && stage.Next == 0 ? "legendary" : primary ? "" : stage.BonusCar);
            if (rewardCar != null)
            {
                VehicleArt(card, rewardCar, iconMin, iconMax, "default");
                return;
            }

            Sprite rewardArt = primary ? Resources.Load<Sprite>("RRFrontend/Map/reward-level" + stage.Next) :
                stage.BonusCoins > 0 ? Resources.Load<Sprite>("RRFrontend/Map/cash") : null;
            if (!rewardArt && primary && stage.Next > 0)
                rewardArt = Resources.Load<Sprite>("RRFrontend/Map/region" + (Array.IndexOf(MapOrder, stage.Next) / 3 + 1));
            if (rewardArt)
                Art(card, rewardArt, iconMin, iconMax).preserveAspect = true;
        }

        private void StartRace(int level)
        {
            if (loadingRace) return;
            if (sandbox) { message = "Leave billing sandbox before starting a race."; Draw(); return; }
            if (!CanRace(level)) { message = "Complete the qualifying race to unlock this level."; Draw(); return; }
            var art = assets.Car(Service.Profile.selectedCar);
            if (art?.racePrefab == null || !Service.OwnsCar(Service.Profile.selectedCar))
            { message = "Equip an owned car with a race configuration."; Draw(); return; }
            selectedLevel = level;
            loadingRace = true;
            Time.timeScale = 1;
            GarageRaceSession.Active = true;
            SceneManager.LoadScene(GarageRaceSession.ScenePath(level));
        }

        public void ReturnFromRace(string screen)
        {
            returnScreen = screen;
            GarageRaceSession.Active = false;
            Time.timeScale = 1;
            SceneManager.LoadScene("MainMenu");
        }

        public void ShowRaceResults(CampaignStage stage, int place, int racers, float seconds, int coins, int coinTotal,
            float bonusProgress, bool bonusPreviouslyCompleted, bool saved, int award, string failure, SaveRaceResult save)
        {
            resultStage = stage;
            resultPlace = place;
            resultRacers = racers;
            resultSeconds = seconds;
            resultCoins = coins;
            resultCoinTotal = coinTotal;
            resultBonusProgress = bonusProgress;
            resultBonus = stage.BonusQualifies(bonusProgress);
            resultBonusPreviouslyCompleted = bonusPreviouslyCompleted;
            resultSaved = saved;
            resultAdDue = saved && Service.Profile.completedRacesInAdCycle == 0;
            resultNavigationPending = false;
            resultAward = award;
            saveResult = save;
            selectedLevel = saved && stage.Qualifies(place) && stage.Next > 0 ? stage.Next : stage.Level;
            message = failure;
            ScreenName = "results";
            canvas.gameObject.SetActive(true);
            Draw();
        }

        private void RaceResults()
        {
            var stage = resultStage;
            bool qualified = stage.Qualifies(resultPlace);
            var frame = Panel(page, "Pit Lane Report", Vector2.zero, Vector2.one, ComicTeal);
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1672f / 941f;
            var artwork = Resources.Load<Texture2D>("RRFrontend/PitLaneBriefing");
            if (artwork)
                MainMenuArtwork(frame, "Illustrated pit lane", artwork, Vector2.zero, Vector2.one).raycastTarget = false;
            else
            {
                ComicShape(frame, "Title backing", new Vector2(.23f,.89f), new Vector2(.87f,1f), ComicInk);
                ComicShape(frame, "Notebook backing", new Vector2(.49f,.27f), new Vector2(.97f,.84f), ComicCream);
                ComicShape(frame, "Records backing", new Vector2(.07f,.26f), new Vector2(.45f,.48f), ComicInk);
            }

            BriefingText(frame, $"LEVEL {stage.Level:00} · {stage.Title.ToUpperInvariant()}",
                new Vector2(.303f,.916f), new Vector2(.781f,.982f), 48, ComicCream);
            var title = StorePlate(frame, "Results title plate", new Vector2(.342f,.846f), new Vector2(.696f,.915f),
                StoreOrange, accent: ComicCream);
            BriefingText(title, resultSaved && qualified && stage.Next == 0 ? "CAMPAIGN COMPLETE" : "RACE RESULTS",
                new Vector2(.05f,0), new Vector2(.95f,1), 56, ComicInk);

            var balance = StorePlate(frame, "Coin balance", new Vector2(.024f,.930f), new Vector2(.162f,.977f), ComicInk,
                accent: ComicCream);
            StoreCredits(balance, Service.Profile.coins, 32, ComicCream, .02f, .97f);

            ResultStat(frame, .773f, "PLACE", $"{GarageCampaign.Ordinal(resultPlace)} / {resultRacers}");
            ResultStat(frame, .649f, "TIME", $"{resultSeconds:F1} s");
            ResultStat(frame, .525f, "COINS COLLECTED", $"{resultCoins} / {resultCoinTotal}");
            ResultRecords(frame, stage.Level);

            ResultRow(frame, .602f, .804f, "MISSION ONE", stage.Requirement, qualified
                ? stage.Next == 0 ? "CAMPAIGN GOAL MET" : resultSaved ? $"LEVEL {stage.Next} UNLOCKED" : "TARGET MET"
                : "TARGET MISSED", qualified);
            if (stage.BonusTarget > 0)
            {
                string progress = stage.BonusType == "position" ? GarageCampaign.Ordinal(resultPlace) :
                    $"{resultBonusProgress:0.#}/{stage.BonusTarget}";
                ResultRow(frame, .379f, .566f, "MISSION TWO", stage.BonusRequirement + " (" + progress + ")", resultBonusPreviouslyCompleted ? "PREVIOUSLY COMPLETED" :
                    resultBonus ? "COMPLETED" + BonusReward(stage) : "TARGET MISSED", resultBonus || resultBonusPreviouslyCompleted);
            }
            var reward = StorePlate(frame, "Race reward", new Vector2(.555f,.329f), new Vector2(.928f,.377f), StoreOrange);
            BriefingText(reward, resultSaved ? $"+{resultAward:N0} COINS SAVED" : "RESULT PENDING · RETRY SAVING",
                new Vector2(.04f,0), new Vector2(.96f,1), 36, ComicInk);
            if (!resultSaved && !string.IsNullOrEmpty(message))
                BriefingText(frame, message, new Vector2(.52f,.275f), new Vector2(.96f,.321f), 28, ComicInk)
                    .textWrappingMode = TextWrappingModes.Normal;

            ResultButton(frame, "RETRY RACE", .065f, .256f, () => LeaveResults(() => StartRace(stage.Level)), resultSaved);
            ResultButton(frame, "GARAGE", .274f, .463f, () => LeaveResults(() => ReturnFromRace("garage")), resultSaved);
            ResultButton(frame, "LEVELS", .481f, .670f, () => LeaveResults(() => ReturnFromRace("levels")), resultSaved);
            if (!resultSaved)
                ResultButton(frame, "RETRY SAVE", .688f, .933f, () =>
                {
                    resultSaved = saveResult(out resultAward, out message);
                    resultAdDue = resultSaved && Service.Profile.completedRacesInAdCycle == 0;
                    if (resultSaved && qualified && stage.Next > 0) selectedLevel = stage.Next;
                    Draw();
                }, true, primary: true);
            else if (stage.Next > 0)
                ResultButton(frame, "NEXT RACE", .688f, .933f, () => LeaveResults(() => StartRace(stage.Next)),
                    CanRace(stage.Next), primary: true);
        }

        private void LeaveResults(Action navigate)
        {
            if (resultNavigationPending) return;
            resultNavigationPending = true;
            bool eligible = resultAdDue && !sandbox && !Service.OwnsNoAds;
            resultAdDue = false;
            bool continued = false;
            void Continue()
            {
                if (continued) return;
                continued = true;
                navigate();
                if (ScreenName == "results" && GarageRaceSession.Active && !loadingRace)
                    resultNavigationPending = false;
            }
            if (eligible)
            {
                try { if (GarageRaceInterstitials.ShowIfReady?.Invoke(Continue) == true) return; }
                catch (Exception exception) { Debug.LogWarning("Skipped race interstitial: " + exception.GetType().Name); }
            }
            Continue();
        }

        private void ResultButton(Transform frame, string label, float left, float right, Action action,
            bool enabled, bool primary = false)
        {
            var fill = !enabled ? StoreMuted : primary ? StoreOrange : ComicTeal;
            var face = StorePlate(frame, label, new Vector2(left,.146f), new Vector2(right,.246f), fill,
                action, ComicCream);
            face.GetComponentInParent<Button>().interactable = enabled;
            BriefingText(face, label, new Vector2(.06f,0), new Vector2(.94f,1), 44,
                enabled && !primary ? ComicCream : ComicInk);
        }

        private void ResultRecords(Transform frame, int level)
        {
            BriefingText(frame, "PERSONAL BESTS", new Vector2(.102f,.423f), new Vector2(.437f,.475f), 35, ComicCream);
            var records = RaceRecordValues(level);
            for (int i = 0; i < records.Length; i++)
            {
                float x = .104f + (i % 2) * .168f;
                float y = .355f - (i / 2) * .067f;
                BriefingText(frame, records[i].Title, new Vector2(x,y+.033f), new Vector2(x+.159f,y+.066f), 25, ComicCream);
                BriefingText(frame, records[i].Value, new Vector2(x,y), new Vector2(x+.159f,y+.038f), 36, StoreOrange);
            }
        }

        private void ResultStat(Transform frame, float y, string caption, string value)
        {
            var card = StorePlate(frame, caption + " card", new Vector2(.189f,y-.043f), new Vector2(.421f,y+.067f),
                ComicTeal, accent: ComicCream);
            BriefingText(card, value, new Vector2(.08f,.35f), new Vector2(.92f,.99f), 61, ComicCream);
            BriefingText(card, caption, new Vector2(.08f,.03f), new Vector2(.92f,.40f), 26, ComicCream);
        }

        private string BonusReward(CampaignStage stage) => stage.BonusCoins > 0 ? $" · +{stage.BonusCoins:N0} coins" :
            !string.IsNullOrEmpty(stage.BonusCar) ? $" · {Service.Catalog.Car(stage.BonusCar)?.display_name}" : "";

        private void ResultRow(Transform frame, float bottom, float top, string title, string condition, string status,
            bool successful)
        {
            var row = Panel(frame, title, new Vector2(.545f,bottom), new Vector2(.94f,top), Color.clear);
            row.GetComponent<Image>().raycastTarget = false;
            BriefingText(row, title, new Vector2(0,.68f), new Vector2(1,1), 35, ComicInk, TextAnchor.MiddleLeft);
            BriefingText(row, condition, new Vector2(0,.33f), new Vector2(1,.70f), 46, ComicInk, TextAnchor.MiddleLeft)
                .textWrappingMode = TextWrappingModes.Normal;
            var stamp = ComicShape(row, "Mission status", new Vector2(0,.04f), new Vector2(.86f,.34f),
                successful ? new Color(.09f,.36f,.23f) : new Color(.62f,.19f,.10f), .16f);
            BriefingText(stamp.rectTransform, status, new Vector2(.04f,0), new Vector2(.96f,1), 34, ComicCream);
        }

        private GarageCar[] VisibleCars() => Service.Catalog.Cars.Where(c => filter=="all" || (filter=="premium" ? c.Premium : !c.Premium)).ToArray();
        private bool Paid(string product)
        {
            if (!sandbox)
            {
                var billing = GetComponent<GarageGooglePlayBilling>();
                bool started = billing && billing.Purchase(product);
                message = started ? billing.Status : "Live purchases are not available.";
                Draw();
                return started;
            }
            bool ok = mock.Purchase(Service, product, GaragePurchaseState.Purchased, Guid.NewGuid().ToString("N"), out message);
            if (ok)
            {
                var pack = Service.Catalog.CoinPack(product);
                message = product == Service.Catalog.no_ads?.iap_product_id ? "TEST NO ADS UNLOCKED" :
                    pack == null ? "TEST entitlement saved in sandbox only." : $"TEST PURCHASE  ·  +{pack.coins:N0} COINS";
            }
            Draw();
            return ok;
        }
    }
}
