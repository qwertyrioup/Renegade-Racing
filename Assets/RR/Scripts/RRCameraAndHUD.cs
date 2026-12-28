using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Preview HUD and camera for the Unity conversion, not the original Flash menu.
public class RRCameraAndHUD : MonoBehaviour
{
    public Transform followTarget;
    public string levelName;
    public float levelGravity = 20f;
    public int levelIndex = 1;
    public int coinTotal = 31;
    public int positionMissionTarget = 6;
    public int flipMissionTarget = 5;
    public bool backflipMission;
    public bool boxMission;
    public bool backWheelieMission;
    public string missionType, missionLabel;
    private readonly System.Collections.Generic.Dictionary<string, int> missionEvents = new();
    private int propMoney;
    private RRCampaignProp[] campaignProps;
    private RRTrafficCone[] campaignCones;
    public int BoxesSmashed { get; private set; }
    public int coins;
    public bool finished;
    public bool externalFinishMenu;
    public int FinishPosition => position;
    public int RacerCount => totalRacers;
    public float FinishTime => finishedAt;
    private const int CoinsPerPickup = 3;
    private const int MaxPropCoinEarnings = 10;
    public int RaceCoinEarnings => coins * CoinsPerPickup + Mathf.Clamp(BoxesSmashed + propMoney, 0, MaxPropCoinEarnings);
    public AudioSource pickupSound;
    public AudioSource music;
    public AudioClip finishMusic;
    public Texture2D[] rankArt, musicArt, soundArt, pauseArt;
    public Texture2D helpArt, restartArt, turboBack, turboFill, turboFront, minimapArt;
    public Font flashFont;
    public Texture2D homeArt, moneyArt, vignetteArt;
    public float vignetteOpacity = .6f;
    private static readonly int[] TurboBorderOn = { 3, 4, 5, 5, 5, 5, 5, 4, 3 };
    private static readonly int[] TurboBorderRed = { 0, 0x22, 0x55, 0x77, 0x99, 0xbb };
    private float borderFrame;
    private bool borderTurbo;
    private float stormBorderRed;
    public Texture2D[] startArt;
    public AudioClip startTick, startGo;
    public AudioSource hudSounds;
    private int countdownPhase = -1;
    private bool playedGoCue;
    private bool home;
    private Texture2D tutorialArt;
    private Rect tutorialRect;
    private float tutorialUntil;
    private float finishedAt;
    private float finishCrossedAt, finishMusicVolume;
    private GUIStyle hudText, stuntText;
    private bool snapToCar;
    private const float RaceZoom = .88f;
    public float minimapLength;
    private RRReplayGhost[] rivals;
    private RRParkBox[] parkBoxes;
    private Vector2 badgePosition;
    private bool badgeReady;
    private int pendingRank, rankSamples;
    private string stuntLabel;
    private float stuntUntil;
    private float flashUntil, shakeUntil, shakeIntensity;
    private Vector3 shakeOffset;
    private bool paused, help;
    private bool muted;
    private Camera raceCamera;
    private RRVehicleController player;
    private const float StageAspect = 700f / 400f;
    private float zoom = .6f;
    public float ReplayZoom => zoom;
    private float maxZoomInRate = .01f;
    private int position = 7;
    private int totalRacers = 7;
    private float nextPositionCheck;
    private Rigidbody2D followedBody;
    private GUIStyle titleStyle;
    private GUIStyle normalStyle;
    private GUIStyle largeStyle;

    private void Awake()
    {
        Physics2D.gravity = new Vector2(0f,-Mathf.Abs(levelGravity));
        raceCamera = GetComponent<Camera>();
        foreach(var backdrop in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if(!backdrop.sprite||backdrop.sprite.name!="originalSkyGradient")continue;
            var coverage=backdrop.GetComponent<RRViewportBackdrop>();
            if(!coverage)coverage=backdrop.gameObject.AddComponent<RRViewportBackdrop>();
            coverage.view=raceCamera;
        }
        rivals = FindObjectsByType<RRReplayGhost>();
        if (boxMission) parkBoxes = FindObjectsByType<RRParkBox>();
        campaignProps = FindObjectsByType<RRCampaignProp>();
        campaignCones = FindObjectsByType<RRTrafficCone>();
        if (followTarget)
        {
            followedBody = followTarget.GetComponent<Rigidbody2D>();
            player = followTarget.GetComponentInParent<RRVehicleController>();
        }
    }
    private void LateUpdate()
    {
        if (!followTarget) return;
        // Flash's camera reads the sprite velocity in half-metres per second.
        Vector2 velocity = followedBody ? followedBody.linearVelocity / (2 * RRVehicleController.Scale) : Vector2.zero;
        float dt = Time.deltaTime;
        float zoomRate = (RaceZoom - velocity.magnitude / 28f - zoom) / 3f;
        zoom = Mathf.Clamp(zoom + Mathf.Min(zoomRate, maxZoomInRate) * dt, .5f, RaceZoom);
        maxZoomInRate = Mathf.Min(.05f, maxZoomInRate + .0005f * 30f * dt);
        raceCamera.orthographicSize = 3.2f / zoom; // 400 Flash pixels at 100 pixels per Unity unit.

        Vector3 centre = snapToCar && followedBody ? (Vector3)followedBody.position : followTarget.position;
        Vector3 target = centre + new Vector3(
            (int)velocity.x * .84f,
            Mathf.Clamp((int)velocity.y * .55f, -raceCamera.orthographicSize * .55f,
                raceCamera.orthographicSize * .55f) + (player && player.Grounded ? .5f : 0),
            0f);
        target.z = -10f;
        Vector3 cameraPosition = snapToCar ? target : Vector3.Lerp(transform.position - shakeOffset, target, dt);
        snapToCar = false;
        float halfWidth = raceCamera.orthographicSize * raceCamera.aspect;
        cameraPosition.x = Mathf.Clamp(cameraPosition.x, halfWidth + .32f, 655.34f - halfWidth - .32f);
        if (player) cameraPosition.y = Mathf.Max(cameraPosition.y, player.levelBottom + raceCamera.orthographicSize + .32f);
        shakeOffset = Vector3.zero;
        if (Time.time < shakeUntil)
        {
            shakeIntensity /= 1 + dt;
            shakeOffset = new Vector3(Random.Range(-7f, 7f), Random.Range(-4f, 4f), 0) * shakeIntensity;
        }
        if (levelIndex >= 2)
        {
            // During a long fall, the smoothed camera and its world bounds can lag
            // behind the chassis. Keep the car inside the viewport before applying shake.
            Vector2 margin = new Vector2(halfWidth, raceCamera.orthographicSize) * .75f;
            cameraPosition.x = Mathf.Clamp(cameraPosition.x, centre.x - margin.x, centre.x + margin.x);
            cameraPosition.y = Mathf.Clamp(cameraPosition.y, centre.y - margin.y, centre.y + margin.y);
            shakeOffset.x = Mathf.Clamp(shakeOffset.x, centre.x - margin.x - cameraPosition.x,
                centre.x + margin.x - cameraPosition.x);
            shakeOffset.y = Mathf.Clamp(shakeOffset.y, centre.y - margin.y - cameraPosition.y,
                centre.y + margin.y - cameraPosition.y);
        }
        transform.position = cameraPosition + shakeOffset;
        Vector3 marker = raceCamera.WorldToScreenPoint(followTarget.position +
            Vector3.up * (1 + (player ? player.car.height / 200 : 0)));
        Rect stage = HudRect(raceCamera);
        Vector2 desired = new Vector2((marker.x - stage.x) * 700 / Mathf.Max(1, stage.width),
            (stage.yMax - marker.y) * 400 / Mathf.Max(1, stage.height));
        badgePosition = badgeReady ? Vector2.Lerp(badgePosition, desired, 1 - Mathf.Exp(-14 * dt)) : desired;
        badgeReady = true;
        if (Time.time < nextPositionCheck || player && player.RaceFinished) return;
        nextPositionCheck = Time.time + .15f;
        totalRacers = rivals.Length + 1;
        int measured = 1;
        foreach (var rival in rivals)
            if (rival && rival.ProgressX > followTarget.position.x + .2f) measured++;
        if (measured != pendingRank)
        {
            pendingRank = measured;
            rankSamples = 1;
        }
        else if (++rankSamples >= 2) position = pendingRank;
    }

    private void Update()
    {
        if (levelIndex != 1 && player)
        {
            bool hasTurbo = player.TurboLevel > 0;
            if (hasTurbo)
            {
                borderFrame = (borderFrame + 15 * Time.deltaTime) % TurboBorderOn.Length;
                stormBorderRed = TurboBorderRed[TurboBorderOn[(int)borderFrame]] / 255f;
            }
            else
            {
                borderFrame = borderTurbo ? TurboBorderRed.Length - 1 : Mathf.Max(0, borderFrame - 5 * Time.deltaTime);
                stormBorderRed = TurboBorderRed[(int)borderFrame] / 255f;
            }
            borderTurbo = hasTurbo;
        }
        if (player && player.RaceFinished && !finished)
        {
            if (music) music.volume = finishMusicVolume * (1 - Mathf.Clamp01(Time.time - finishCrossedAt));
            if (player.RaceEndReady) ShowFinishResults();
        }
        if (startArt != null && startArt.Length > 0)
        {
            int phase = Mathf.FloorToInt(Time.timeSinceLevelLoad / 1.5f);
            if (phase != countdownPhase)
            {
                countdownPhase = phase;
                if ((phase == 1 || phase == 2) && startTick && hudSounds) hudSounds.PlayOneShot(startTick);
            }
        }
        if (!playedGoCue && player && player.RaceStarted)
        {
            playedGoCue = true;
            if (startGo && hudSounds) hudSounds.PlayOneShot(startGo);
        }
#if ENABLE_INPUT_SYSTEM
        if (finished && externalFinishMenu) return;
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.rKey.wasPressedThisFrame) RestartRace();
        if (keys.pKey.wasPressedThisFrame) TogglePause();
        if (keys.escapeKey.wasPressedThisFrame) ToggleHome();
        if (keys.nKey.wasPressedThisFrame && music) music.mute = !music.mute;
        if (keys.mKey.wasPressedThisFrame) ToggleSound();
        if (keys.hKey.wasPressedThisFrame) help = !help;
#endif
    }

    private static void RestartRace() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

    private void ToggleHome()
    {
        home = !home;
        Time.timeScale = home || paused ? 0 : 1;
    }

    public void ShowTutorial(Texture2D art, Rect rect, float duration)
    {
        tutorialArt = art;
        tutorialRect = rect;
        tutorialUntil = Mathf.Max(Time.timeSinceLevelLoad, player.startDelay) + duration;
    }

    private void TogglePause()
    {
        paused = !paused;
        Time.timeScale = paused || home ? 0 : 1;
    }

    private void ToggleSound()
    {
        muted = !muted;
        AudioListener.volume = muted ? 0 : 1;
    }

    public void ShowStunt(string label)
    {
        stuntLabel = label;
        stuntUntil = Time.time + 1;
    }

    public void Shake(float intensity, float duration)
    {
        shakeIntensity = intensity;
        shakeUntil = Time.time + duration;
    }
    public void RecoveryEffect()
    {
        flashUntil = Time.time + .2f;
        Shake(.02f, 8f);
        badgeReady = false;
        snapToCar = true;
    }

    private void OnDestroy()
    {
        if (paused || home) Time.timeScale = 1;
        if (muted) AudioListener.volume = 1;
    }

    public void BeginFinish()
    {
        finishCrossedAt = Time.time;
        finishedAt = Mathf.Max(0, Time.timeSinceLevelLoad - player.startDelay);
        finishMusicVolume = music ? music.volume : 0;
        position = 1;
        foreach (var rival in rivals)
            if (rival && rival.ProgressX > player.body.position.x) position++;
    }

    private void ShowFinishResults()
    {
        finished = true;
        if (!music || !finishMusic) return;
        music.clip = finishMusic;
        music.volume = finishMusicVolume;
        music.loop = false;
        music.Play();
    }

    public void PickUpCoin()
    {
        coins++;
        if (pickupSound && pickupSound.clip) pickupSound.PlayOneShot(pickupSound.clip);
    }

    public void SmashBox()
    {
        BoxesSmashed++;
    }

    public void RecordMissionEvent(string kind, int money)
    {
        missionEvents.TryGetValue(kind, out int count);
        missionEvents[kind] = count + 1;
        propMoney += money;
    }

    public void PlayContactSound(AudioClip clip, Vector2 point, float volume = 1)
    {
        if (!clip || !pickupSound || pickupSound.mute || muted) return;
        var emitter = new GameObject(clip.name + " contact sound", typeof(AudioSource));
        emitter.transform.position = point;
        var audio = emitter.GetComponent<AudioSource>();
        audio.clip = clip;
        audio.outputAudioMixerGroup = pickupSound.outputAudioMixerGroup;
        audio.panStereo = Mathf.Clamp(raceCamera.WorldToViewportPoint(point).x * 2f - 1f, -1f, 1f);
        audio.volume = Mathf.Clamp01(volume * pickupSound.volume);
        audio.Play();
        Destroy(emitter, clip.length);
    }

    public float MissionProgress => ProgressForMission(missionType);

    public float ProgressForMission(string type) => type switch
    {
        "position" => position,
        "backFlips" => player ? player.BackFlipTotal : 0,
        "frontFlips" => player ? player.FrontFlipTotal : 0,
        "backWheelieTotalTime" => player ? player.BackWheelieTime : 0,
        "frontWheelieTotalTime" => player ? player.FrontWheelieTime : 0,
        "comboTotal" => player ? player.ComboTotal : 0,
        "comboBest" => player ? player.ComboBest : 0,
        "invertTotal" => player ? player.InvertTotal : 0,
        "turboLevelBest" => player ? player.TurboLevelBest : 0,
        "SmashBoxes" => BoxesSmashed,
        _ => missionEvents.TryGetValue(type ?? "", out int count) ? count : 0
    };
    private void CreateStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        titleStyle.normal.textColor = new Color(.98f,.94f,.68f);
        normalStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft };
        normalStyle.normal.textColor = Color.white;
        largeStyle = new GUIStyle(titleStyle) { fontSize=36,alignment=TextAnchor.MiddleCenter, font = flashFont };
        normalStyle.font = flashFont;
        hudText = new GUIStyle(normalStyle) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        stuntText = new GUIStyle(hudText) { fontSize = 22 };
    }
    private static void Panel(Rect area,Color tint)
    {
        Color old = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(area,Texture2D.whiteTexture);
        GUI.color = old;
    }
    private bool HudButton(Rect rect, Texture2D texture, string label, bool drawLabel = false)
    {
        if (!texture) return GUI.Button(rect, label);
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill);
        if (drawLabel) OutlineLabel(rect, label, hudText, Color.white);
        return GUI.Button(rect, new GUIContent("", label), GUIStyle.none);
    }

    private static void OutlineLabel(Rect rect, string text, GUIStyle style, Color color)
    {
        Color original = GUI.color;
        GUI.color = Color.black;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) GUI.Label(new Rect(rect.x + x, rect.y + y, rect.width, rect.height), text, style);
        GUI.color = color;
        GUI.Label(rect, text, style);
        GUI.color = original;
    }

    private void DrawMapDot(float x, Color color)
    {
        float stageX = Mathf.Clamp(16 + x * 118 / minimapLength, 16, 133);
        Panel(new Rect(stageX, 377, 3, 3), color);
    }

    private void DrawMission(Rect rect, string title, string label, bool complete, float progress = 0,
        bool showCompletionImmediately = false)
    {
        if (turboBack) GUI.DrawTexture(rect, turboBack);
        if (complete || progress > 0)
            Panel(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * (complete ? 1 : Mathf.Clamp01(progress)),
                rect.height - 4), complete ? new Color(.12f, .58f, .1f, .85f) : new Color(1, .42f, 0, .85f));
        OutlineLabel(new Rect(rect.x, rect.y - 14, rect.width, 17), title, hudText, Color.white);
        OutlineLabel(rect, complete && (finished || showCompletionImmediately) ? "COMPLETED" : label, hudText, Color.white);
    }

    public static Rect HudRect(Camera camera)
    {
        Rect view = camera.pixelRect;
        float width = Mathf.Min(view.width, view.height * StageAspect);
        float height = width / StageAspect;
        return new Rect(view.center.x - width / 2, view.center.y - height / 2, width, height);
    }

    private void OnGUI()
    {
        if (finished && externalFinishMenu) return;
        CreateStyles();
        Rect stage = HudRect(raceCamera);
        if (stage.width < 1 || stage.height < 1) return;
        float sc = stage.width / 700f;
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(stage.x, Screen.height - stage.yMax, 0),
            Quaternion.identity, new Vector3(sc, sc, 1));
        const float w = 700;
        if (vignetteArt)
        {
            Color original = GUI.color;
            float red = levelIndex != 1 ? stormBorderRed :
                player ? Mathf.Min(.73f, Mathf.Ceil(player.TurboLevel) * .13f) : 0;
            GUI.color = new Color(red, 0, 0, vignetteOpacity);
            Matrix4x4 stageMatrix = GUI.matrix;
            GUI.matrix = oldMatrix;
            Rect view = raceCamera.pixelRect;
            GUI.DrawTexture(new Rect(view.x, Screen.height - view.yMax, view.width, view.height), vignetteArt);
            GUI.matrix = stageMatrix;
            GUI.color = original;
        }
        if (HudButton(new Rect(12, 12, 40, 20), homeArt, "Esc")) ToggleHome();
        OutlineLabel(new Rect(33, 12, 18, 20), "Esc", hudText, Color.white);
        if (HudButton(new Rect(58, 12, 40, 20), restartArt, "R")) RestartRace();
        OutlineLabel(new Rect(81, 12, 16, 20), "R", hudText, Color.white);
        if (HudButton(new Rect(104, 12, 40, 20), musicArt[music && music.mute ? 1 : 0], "Music") && music) music.mute = !music.mute;
        OutlineLabel(new Rect(128, 12, 16, 20), "N", hudText, Color.white);
        if (HudButton(new Rect(150, 12, 40, 20), soundArt[muted ? 1 : 0], "Sound")) ToggleSound();
        OutlineLabel(new Rect(174, 12, 16, 20), "M", hudText, Color.white);
        if (HudButton(new Rect(520, 12, 40, 20), pauseArt[paused ? 1 : 0], paused ? "Play" : "Pause")) TogglePause();
        if (HudButton(new Rect(566, 12, 50, 20), helpArt, "Help", true)) help = !help;
        OutlineLabel(new Rect(543, 12, 16, 20), "P", hudText, Color.white);
        if (moneyArt) GUI.DrawTexture(new Rect(616, 12, 72, 20), moneyArt);
        OutlineLabel(new Rect(640, 12, 46, 20), RaceCoinEarnings.ToString(), hudText, Color.white);
        if (countdownPhase >= 0 && countdownPhase < 4 && startArt != null && startArt.Length > countdownPhase)
            GUI.DrawTexture(new Rect(534, 82, 72, 134), startArt[countdownPhase], ScaleMode.ScaleToFit);
        if (tutorialArt && Time.timeSinceLevelLoad < tutorialUntil && !finished)
            GUI.DrawTexture(tutorialRect, tutorialArt, ScaleMode.ScaleToFit);

        float placeProgress = backWheelieMission
            ? (totalRacers - position) / (float)(totalRacers - positionMissionTarget) : 0;
        DrawMission(new Rect(426, 368, 128, 20), "Mission one", "POSITION",
            position <= positionMissionTarget, placeProgress);
        int flips = !player ? 0 : backflipMission ? player.BackFlipTotal : player.FrontFlipTotal;
        string mission = boxMission ? "SMASH BOXES" : backWheelieMission ? "BACK WHEELIES" :
            backflipMission ? "BACK FLIPS" : "FRONT FLIPS";
        float progress = boxMission ? BoxesSmashed : backWheelieMission && player ? player.BackWheelieTime : flips;
        bool hasCampaignMission = !string.IsNullOrEmpty(missionType);
        if (hasCampaignMission)
        {
            progress = MissionProgress;
            mission = missionLabel.ToUpperInvariant();
        }
        bool missionComplete = missionType == "position" ? progress <= flipMissionTarget : progress >= flipMissionTarget;
        DrawMission(new Rect(560, 368, 128, 20), "Mission two", mission,
            missionComplete, backWheelieMission || hasCampaignMission ? progress / flipMissionTarget : 0,
            backWheelieMission || hasCampaignMission);

        if (player)
        {
            float markerX = badgePosition.x;
            float markerY = badgePosition.y;
            int frame = position == totalRacers ? rankArt.Length - 1 : Mathf.Clamp(position - 1, 0, rankArt.Length - 2);
            float size = 48 * zoom;
            if (rankArt[frame])
                GUI.DrawTexture(new Rect(markerX - size / 2, markerY - size / 2, size, size),
                    rankArt[frame], ScaleMode.ScaleToFit);
        }
        if (player)
        {
            var meter = new Rect(286, 12, 128, 20);
            if (turboBack) GUI.DrawTexture(meter, turboBack);
            float fill = Mathf.Clamp01(Mathf.Max(player.TurboCharge, player.TurboLevel % 1));
            if (turboFill && levelIndex != 1)
            {
                DrawTurboFill(meter, player.TurboCharge, new Color32(255, 153, 0, 255));
                DrawTurboFill(meter, player.TurboLevel % 1, new Color32(170, 0, 0, 255));
            }
            else if (turboFill && fill > 0)
            {
                Color original = GUI.color;
                GUI.color = player.TurboLevel > 0 ? new Color(.67f, 0, 0) : new Color(1, .6f, 0);
                GUI.DrawTextureWithTexCoords(new Rect(meter.x, meter.y, meter.width * fill, meter.height),
                    turboFill, new Rect(0, 0, fill, 1));
                GUI.color = original;
            }
            if (turboFront) GUI.DrawTexture(new Rect(283, 9, 134, 26), turboFront);
            OutlineLabel(meter, "TURBO x" + Mathf.CeilToInt(player.TurboLevel), hudText, Color.white);
        }
        if (Time.time < stuntUntil)
        {
            OutlineLabel(new Rect(badgePosition.x - 125, badgePosition.y + 43, 250, 40),
                stuntLabel, stuntText, stuntLabel.StartsWith("BACK WHEELIE") ? Color.white : new Color(1, .64f, .14f));
        }
        if (minimapLength > 0 && player)
        {
            if (minimapArt) GUI.DrawTexture(new Rect(12, 368, 128, 20), minimapArt);
            if (parkBoxes != null)
                foreach (var box in parkBoxes)
                    if (box && !box.Smashed) DrawMapDot(box.transform.position.x, Color.green);
            foreach (var prop in campaignProps)
                if (prop && !prop.Resolved && prop.kind == missionType) DrawMapDot(prop.transform.position.x, Color.green);
            if (missionType == "KnockOverCollidables")
                foreach (var cone in campaignCones)
                    if (cone && !cone.KnockedOver) DrawMapDot(cone.transform.position.x, Color.green);
            foreach (var rival in rivals)
                if (rival) DrawMapDot(rival.ProgressX - rival.bodyWidthPixels / 200, Color.red);
            DrawMapDot(player.body.position.x - player.car.width / 200, Color.white);
        }
        if (help)
        {
            Panel(new Rect(175, 66, 350, 56), new Color(.06f,.11f,.17f,.9f));
            GUI.Label(new Rect(188, 70, 330, 23), "Up / Down  ·  Accelerate / Brake", normalStyle);
            GUI.Label(new Rect(188, 93, 330, 23), "← / → Rotate  ·  Space Jump  ·  R Restart", normalStyle);
        }
        float flashAlpha = Mathf.Clamp01((flashUntil - Time.time) / .2f);
        if (flashAlpha > 0) Panel(new Rect(0, 0, 700, 400), new Color(1, 1, 1, flashAlpha));
        if (home)
        {
            Panel(new Rect(185, 110, 330, 172), new Color(.08f, .16f, .30f, .96f));
            OutlineLabel(new Rect(195, 127, 310, 35), "START YOUR ENGINES", stuntText, Color.white);
            if (GUI.Button(new Rect(237, 192, 108, 32), "Race again")) RestartRace();
            if (GUI.Button(new Rect(355, 192, 108, 32), "Continue")) ToggleHome();
        }
        if (finished && !home && !externalFinishMenu)
        {
            Panel(new Rect(w/2-195,120,390,115),new Color(.02f,.13f,.08f,.90f));
            GUI.Label(new Rect(w/2-190,138,380,60),"FINISH!",largeStyle);
            OutlineLabel(new Rect(185, 191, 330, 24),
                $"PLACE {position} / {totalRacers}   COINS {coins} / {coinTotal}   {finishedAt:F1}s", hudText, Color.white);
            if (GUI.Button(new Rect(298, 217, 104, 22), "Restart")) RestartRace();
        }
        GUI.matrix = oldMatrix;
    }

    private void DrawTurboFill(Rect meter, float value, Color color)
    {
        float fill = Mathf.Clamp(value, .01f, 1);
        Color original = GUI.color;
        GUI.color = color;
        GUI.DrawTextureWithTexCoords(new Rect(meter.x, meter.y, meter.width * fill, meter.height),
            turboFill, new Rect(0, 0, fill, 1));
        GUI.color = original;
    }
}
