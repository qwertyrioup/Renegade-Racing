#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RRProjectBuilder
{
    private const int DEFAULT_CAR_INDEX = 3; // Registry.as fresh save
    private const float PPU = 100f;
    private const string Root = "Assets/RR";
    private const string LevelOneXml = "OriginalFlash/Extracted/binaryData/1756_Game.Registry__level_1.bin";
    private static int currentCampaignLevel;

    // The original Level 1 is primarily waterForeground, including the
    // very first piece of road. The layer name indicates the original
    // Flash rendering group, not that the geometry is liquid/non-solid.
    // v0.5 ignored these polygons and the player fell through visible ground.
    private static bool IsSolidRoadLayer(string layer)
    {
        return string.Equals(layer, "terrainForeground", StringComparison.OrdinalIgnoreCase)
            || string.Equals(layer, "waterForeground", StringComparison.OrdinalIgnoreCase);
    }

    [MenuItem("Renegade Racing/Build LEVEL 1 (Play)")]
    public static void BuildLevelOne()
    {
        Prepare();
        MakeScene(1);
        EditorBuildSettings.scenes = new[] {
            new EditorBuildSettingsScene(Root + "/Scenes/Level01.unity", true)
        };
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Root + "/Scenes/Level01.unity");
        Debug.Log("Renegade Racing: Level 1 scene built for player physics validation. Click Game, press Play. Arrows/WASD to drive.");
    }

    [MenuItem("Renegade Racing/Diagnostics/Check Level 1 Ground")]
    public static void CheckLevelOneGround()
    {
        RRLevelData level = LoadLevel(1);
        RRCarData car = LoadCars().cars[DEFAULT_CAR_INDEX];
        int importedRoadPolygons = 0;
        foreach (RRTerrain t in level.terrain)
            if (IsSolidRoadLayer(t.layer) && t.points != null && t.points.Length >= 3)
                importedRoadPolygons++;
        int sceneEdgeColliders = UnityEngine.Object.FindObjectsByType<PolygonCollider2D>(FindObjectsSortMode.None).Length;
        float x = (level.spawn.x + PlayerStartOffset + car.width * .5f) / PPU;
        float surfaceY = FindSurfaceY(level, x, level.spawn.y);
        string status = importedRoadPolygons == 0 || sceneEdgeColliders == 0 || float.IsNegativeInfinity(surfaceY)
            ? "ERROR - rebuild the scene or check terrain" : "OK";
        Debug.Log("[RR GROUND TEST] " + status + " | Level 1 road shapes in original data: " +
            importedRoadPolygons + " | PolygonCollider2D objects in open scene: " + sceneEdgeColliders +
            " | Spawn X: " + x.ToString("F2") + "m | Road height: " + surfaceY.ToString("F2") + "m");
        if (status != "OK") Debug.LogError("Level 1 collision is still missing. Use Renegade Racing > Build LEVEL 1 (Play) to regenerate the scene.");
    }

    [MenuItem("Renegade Racing/Generate Level/Level 01 (open checkpoint)")]
    private static void OpenVerifiedLevelOne() => GenerateLevel(1);

    [MenuItem("Renegade Racing/Generate Level/Level 02")]
    public static void GenerateLevelTwo() => GenerateLevel(2);

    [MenuItem("Renegade Racing/Generate Level/Level 03")]
    public static void GenerateLevelThree() => GenerateLevel(3);

    [MenuItem("Renegade Racing/Generate Level/Level 04")]
    public static void GenerateLevelFour() => GenerateLevel(4);

    public static void GenerateLevel(int level)
    {
        if (level is < 1 or > 18) throw new ArgumentOutOfRangeException(nameof(level));
        string path = Root + "/Scenes/Level" + level.ToString("00") + ".unity";
        if (level == 1)
        {
            EditorSceneManager.OpenScene(path);
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        MakeScene(level);
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(scene => scene.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Renegade Racing/Generate All Levels")]
    public static void BuildAll()
    {
        for (int level = 2; level <= 18; level++) GenerateLevel(level);
    }

    private static void Prepare()
    {
        Directory.CreateDirectory(Root + "/Scenes");
        Directory.CreateDirectory(Root + "/Generated");
        AssetDatabase.Refresh();
        string[] assetGuids = AssetDatabase.FindAssets("t:Texture2D", new [] { Root + "/Art" });
        foreach (string guid in assetGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter t = AssetImporter.GetAtPath(p) as TextureImporter;
            bool isSurfaceTexture = p.Contains("/Textures/");
            bool shouldUpdate = t != null && (isSurfaceTexture ?
                (t.textureType != TextureImporterType.Default || t.wrapMode != TextureWrapMode.Repeat) :
                (t.textureType != TextureImporterType.Sprite || t.spritePixelsPerUnit != 200f));
            if (shouldUpdate)
            {
                t.textureType = isSurfaceTexture ? TextureImporterType.Default : TextureImporterType.Sprite;
                t.wrapMode = isSurfaceTexture ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                t.spriteImportMode = SpriteImportMode.Single;
                // CairoSVG exported frames at 2x, so 200 pixels = 100 original Flash pixels.
                t.spritePixelsPerUnit = 200f;
                t.alphaIsTransparency = true;
                t.filterMode = FilterMode.Bilinear;
                t.SaveAndReimport();
            }
        }
    }

    private static RRLevelData LoadLevel(int number)
    {
        TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/level_" + number.ToString("00") + ".json");
        if (!json) throw new Exception("Missing level JSON " + number);
        var data = JsonUtility.FromJson<RRLevelData>(json.text);
        if (number == 1)
        {
            var xml = XDocument.Load(LevelOneXml);
            var vectors = xml.Root.Element("objects").Elements("vectorTerrain");
            int index = 0;
            foreach (var vector in vectors)
            {
                var points = new List<RRPoint> { ReadPoint(vector) };
                foreach (var node in vector.Elements("node")) points.Add(ReadPoint(node));
                if (points[0].x == points[points.Count - 1].x && points[0].y == points[points.Count - 1].y)
                    points.RemoveAt(points.Count - 1);
                var terrain = data.terrain[index++];
                terrain.points = points.ToArray();
                terrain.lineSize = (float)vector.Attribute("lineSize");
                terrain.lineTextures = ((string)vector.Attribute("lineTextures")).Split(',');
            }
            if (index != data.terrain.Length) throw new InvalidDataException("Level 1 vector count differs from original");
            var visual = xml.Root.Element("sprites").Elements("vectorSprite").Select(vector =>
            {
                var points = new List<RRPoint> { ReadPoint(vector) };
                points.AddRange(vector.Elements("node").Select(ReadPoint));
                if (points[0].x == points[points.Count - 1].x && points[0].y == points[points.Count - 1].y)
                    points.RemoveAt(points.Count - 1);
                return new RRTerrain { points = points.ToArray(), gfx = (string)vector.Attribute("gfx"),
                    layer = (string)vector.Attribute("layer") };
            });
            data.terrain = data.terrain.Concat(visual).ToArray();
        }
        return data;
    }
    private static RRPoint ReadPoint(XElement element) =>
        new RRPoint { x = (float)element.Attribute("x"), y = (float)element.Attribute("y") };

    private static RRCarList LoadCars()
    {
        TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/cars.json");
        if (!json) throw new Exception("Missing car JSON");
        return JsonUtility.FromJson<RRCarList>(json.text);
    }
    private static Vector2 World(RRPoint p, float originY)
    {
        return new Vector2(p.x / PPU, (originY - p.y) / PPU);
    }

    private static void MakeScene(int number)
    {
        currentCampaignLevel = number;
        XElement original = number == 1 ? null : RRFlashLevelSource.Open(number);
        RRLevelData data = number == 1 ? LoadLevel(number) : RRFlashLevelSource.Read(number, original);
        int selectedCar = number == 11 ? 2 : number == 15 ? 5 : DEFAULT_CAR_INDEX;
        RRCarData car = LoadCars().cars[selectedCar];
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Physics2D.gravity = Vector2.down * data.gravity * RRVehicleController.Scale;
        float originY = data.spawn.y;
        var visualSource = original ?? RRFlashLevelSource.Open(number);
        var sourcePolygons = visualSource.Element("objects").Elements("vectorTerrain")
            .Concat(visualSource.Element("sprites").Elements("vectorSprite")).ToArray();

        var terrainParent = new GameObject("Terrain - ALL solid original road polygons");
        int roadColliderCount = 0;
        for (int i = 0; i < data.terrain.Length; i++)
        {
            RRTerrain t = data.terrain[i];
            if (t.points == null || t.points.Length < 3) continue;
            GameObject tile = new GameObject("Terrain_" + (i + 1).ToString("000") + " (" + t.layer + ")");
            tile.transform.parent = terrainParent.transform;
            tile.transform.position = new Vector3(0f, 0f, 1f);
            Vector2[] path = new Vector2[t.points.Length];
            for (int j = 0; j < t.points.Length; j++) path[j] = World(t.points[j], originY);
            // Both original Flash *Foreground terrain categories form the driveable
            // ground. In particular, waterForeground includes the entire starting road!
            // Do NOT interpret "waterForeground" as a non-colliding water overlay.
            bool drivingSurface = !t.visualOnly && IsSolidRoadLayer(t.layer);
            if (drivingSurface)
            {
                var collider = tile.AddComponent<PolygonCollider2D>();
                collider.points = path;
                collider.sharedMaterial = number >= 4
                    ? GetPhysicsMaterial("Campaign-" + t.gfx + "-" + t.friction.ToString(CultureInfo.InvariantCulture), t.friction)
                    : GetPhysicsMaterial("RacingGround", .5f);
                roadColliderCount++;
            }

            // Visible polygon mesh (ear clipping triangulation). This is a basic rendering pass,
            // not a replacement for the game's original textured Flash renderer.
            List<int> indices = Triangulate(path);
            if (indices.Count >= 3)
            {
                var mesh = new Mesh();
                mesh.name = "terrain_" + number + "_" + i;
                Vector3[] vertices = new Vector3[path.Length];
                Vector2[] uv = new Vector2[path.Length];
                for (int j = 0; j < path.Length; j++)
                {
                    vertices[j] = path[j];
                    uv[j] = path[j] * (t.gfx == "meshFence" ? PPU / 128 : .55f);
                }
                mesh.vertices = vertices;
                mesh.uv = uv;
                mesh.triangles = indices.ToArray();
                if (drivingSurface && !TerrainFillMatches(path, mesh))
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                    mesh = tile.GetComponent<PolygonCollider2D>().CreateMesh(false, false);
                    if (!mesh) throw new InvalidDataException("Cannot render original road " + tile.name);
                    mesh.name = "terrain_" + number + "_" + i;
                    mesh.uv = mesh.vertices.Select(v => new Vector2(v.x, v.y) * .55f).ToArray();
                    Debug.Log("Repaired incomplete road triangulation for Level " + number + " " + tile.name);
                }
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                mesh.hideFlags = HideFlags.None;
                string meshPath = Root + "/Generated/terrain_L" + number.ToString("00") + "_" + i + ".asset";
                Mesh current = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (current)
                {
                    EditorUtility.CopySerialized(mesh, current);
                    current.hideFlags = HideFlags.None;
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
                else AssetDatabase.CreateAsset(mesh, meshPath);
                var mf = tile.AddComponent<MeshFilter>();
                mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                var mr = tile.AddComponent<MeshRenderer>();
                mr.sharedMaterial = GetGroundMaterial(t.gfx);
                mr.sortingOrder = t.layer == "waterForeground" ? 80 : drivingSurface ? 60 : -10;
                if (original != null) mr.sharedMaterial = GetImportedTerrainMaterial(mr.sharedMaterial, t.tint);
                else if (t.layer == "terrainBackground") mr.sharedMaterial = GetTerrainBackdrop(mr.sharedMaterial);
                RRFlashVisuals.Terrain(mf.sharedMesh, mr, sourcePolygons[i], originY);
                // RRFlashVisuals also creates the authored directional edge strokes.
            }
        }

        GameObject cameraObj = new GameObject("Main Camera");
        cameraObj.tag = "MainCamera";
        Camera camera = cameraObj.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 2f / .6f;
        camera.backgroundColor = new Color(0.49f, 0.75f, 0.93f);
        if (original != null && (bool?)original.Attribute("daytime") == false)
            camera.backgroundColor = new Color(.14f, .14f, .14f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        cameraObj.AddComponent<AudioListener>();
        // Flash-style background art follows the camera with parallax.
        CreateBackgrounds(camera, originY, original, number >= 3 && !string.IsNullOrEmpty((string)original.Attribute("backgroundColors")));
        var hud = cameraObj.AddComponent<RRCameraAndHUD>();
        hud.levelIndex = number;
        hud.levelName = data.title;
        hud.levelGravity = data.gravity * RRVehicleController.Scale;
        if (original != null)
        {
            hud.coinTotal = data.coins.Length;
            hud.positionMissionTarget = (int)original.Attribute("missionOneTask");
            hud.flipMissionTarget = (int)original.Attribute("missionTwoTask");
            hud.backflipMission = (string)original.Attribute("missionTwoTaskType") == "backFlips";
            hud.boxMission = (string)original.Attribute("missionTwoTaskType") == "SmashBoxes";
            hud.backWheelieMission = (string)original.Attribute("missionTwoTaskType") == "backWheelieTotalTime";
            if (number >= 5)
            {
                hud.missionType = (string)original.Attribute("missionTwoTaskType");
                hud.missionLabel = (string)original.Attribute("missionTwoTaskTypeLabel");
            }
        }
        hud.rankArt = LoadHudFrames("racePosition", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        hud.musicArt = LoadHudFrames("muteMusic", 1, 3);
        hud.soundArt = LoadHudFrames("muteSound", 1, 3);
        hud.pauseArt = LoadHudFrames("pause", 1, 2);
        hud.helpArt = LoadHudFrames("textHudNarrow", 1)[0];
        hud.restartArt = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/restart.png");
        hud.turboBack = LoadHudFrames("turboDisplayBackground", 1)[0];
        hud.turboFill = LoadHudFrames("turboDisplay", 1)[0];
        hud.turboFront = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/turboDisplayForeground-0.png");
        hud.minimapArt = LoadHudFrames("miniMap", 1)[0];
        hud.flashFont = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/FlashFrames/FlashHUD.ttf");

        GameObject controls = new GameObject("Mobile Touch Controls");
        var touch = controls.AddComponent<RRMobileControls>();
        if (number <= 18)
        {
            touch.raceCamera = camera;
            touch.arrows = Enumerable.Range(1, 4).Select(i => AssetDatabase.LoadAssetAtPath<Texture2D>(
                Root + "/Art/FlashFrames/control-" + i + ".png")).ToArray();
            touch.jumpArt = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/control-jump.png");
            touch.labelFont = hud.flashFont;
        }
        // Use the actual wheel midpoint (not the top-left sprite X) for surface
        // sampling. These values are in Flash top-left coordinates, Y-down.
        float playerCentreX = (data.spawn.x + PlayerStartOffset + car.width * 0.5f) / PPU;
        float playerSurface = FindSurfaceY(data, playerCentreX, originY);
        if (roadColliderCount == 0 || float.IsNegativeInfinity(playerSurface))
            throw new Exception("Level " + number + " has no collidable road at spawn. Terrain-layer import is broken.");
        var player = BuildPlayer(car, data.spawn, originY, number == 1 ? 65556f : (float)original.Element("height"));
        player.trackBackWheelies = hud.backWheelieMission;
        player.trackCampaignStunts = number >= 5;
        if (original != null)
            foreach (var renderer in player.GetComponentsInChildren<SpriteRenderer>())
                renderer.color = RRFlashLevelSource.Tint(original.Element("objects").Element("playerCar"));
        Debug.Log("RR Level " + number + ": " + roadColliderCount + " original road colliders, spawn road Y=" + playerSurface.ToString("F2") + "m; car=" + car.name);
        hud.followTarget = player.body.transform;
        hud.minimapLength = (data.finish.x - data.spawn.x) / PPU;
        cameraObj.transform.position = new Vector3(player.body.position.x, player.body.position.y + .5f, -10f);

        CreateScenery(data, originY, number == 1 || number >= 4);
        if (number == 1)
        {
            CreateLevelOneFeatures(originY, player, hud);
            CreateVehicleEffects(player, hud);
            foreach (var water in player.waterVolumes) water.effects = player.GetComponent<RRVehicleEffects>();
            CreateBirds(originY, cameraObj.transform);
            CreateLevelOnePresentation(originY, player, hud);
            CreateOpponents(data, originY);
        }
        else
        {
            CreateRaceFeatures(original, originY, player, hud, number >= 4);
            CreateVehicleEffects(player, hud);
            foreach (var water in player.waterVolumes) water.effects = player.GetComponent<RRVehicleEffects>();
            CreateCountdown(player, hud);
            var overlay = original.Element("sprites").Elements("overlay").FirstOrDefault();
            if (overlay != null)
            {
                hud.vignetteArt = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    Root + "/Art/FlashFrames/" + (string)overlay.Attribute("gfx") + ".png");
                hud.vignetteOpacity = (float?)overlay.Attribute("overlayAlpha") ?? 1;
            }
            CreateOpponents(data, originY, original);
            CreateAmbience(original);
            CreateRain(original, camera);
            if (original.Element("boids")?.Element("birds") != null)
                CreateBirds(originY, cameraObj.transform, original);
            CreateBoxes(original, originY, hud);
            CreateParkVisitors(original, originY);
            if (number >= 5) RRCampaignImporter.CreateProps(original, originY, player, hud);
            if ((bool?)original.Attribute("daytime") == false && original.Element("sprites").Elements("lampostLight").Any())
            {
                CreateMoonStreetlights(original, originY);
                var cars = XDocument.Load("OriginalFlash/Extracted/binaryData/1748_Game.Registry__cars.bin").Root;
                CreateNightCarLights(player.body.transform, cars.Elements("car").ElementAt(selectedCar), car, 33);
            }
            if (number >= 4) CreateTutorials(original, originY, player, hud, true);
        }

        GameObject coinParent = new GameObject("Coins - imported original positions");
        Sprite coinSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Props/coin.png");
        var originalCoins = (original ?? XDocument.Load(LevelOneXml).Root).Element("objects").Elements("coin").ToArray();
        for (int i = 0; i < data.coins.Length; i++)
        {
            GameObject g = new GameObject("Coin_" + i);
            g.transform.parent = coinParent.transform;
            Vector2 pos = World(data.coins[i], originY);
            g.transform.position = new Vector3(pos.x, pos.y, -0.2f);
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = coinSprite;
            sr.sortingOrder = originalCoins == null ? 15 : 40;
            if (!coinSprite) { sr.color = Color.yellow; }
            if (originalCoins == null)
            {
                var trigger = g.AddComponent<CircleCollider2D>();
                trigger.isTrigger = true;
                trigger.radius = 0.23f;
            }
            else
            {
                var source = originalCoins[i];
                float border = 2 * (float)source.Attribute("border");
                var trigger = g.AddComponent<BoxCollider2D>();
                trigger.isTrigger = true;
                trigger.size = new Vector2((float)source.Attribute("width") + border,
                    (float)source.Attribute("height") + border) / PPU;
            }
            g.AddComponent<RRCoin>().useAuthoredSize = originalCoins != null;
        }
        var soundObj = new GameObject("Audio - original extracted music");
        var music = soundObj.AddComponent<AudioSource>();
        string musicName = original == null ? "levelMusic" : (string)original.Attribute("music");
        music.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + musicName + ".mp3");
        hud.music = music;
        music.loop = true;
        music.volume = 1f;
        hud.finishMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/levelCompleteMusic.mp3");
        music.playOnAwake = true;
        hud.pickupSound = soundObj.AddComponent<AudioSource>();
        hud.pickupSound.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/collectCoin.mp3");
        hud.pickupSound.playOnAwake = false;
        EditorSceneManager.MarkSceneDirty(scene);
        string scenePath = Root + "/Scenes/Level" + number.ToString("00") + ".unity";
        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void CreateBoxes(XElement original, float originY, RRCameraAndHUD hud)
    {
        var sources = original.Element("objects").Elements("boxes").ToArray();
        if (sources.Length == 0) return;
        var parent = new GameObject("Park Life cardboard boxes").transform;
        foreach (var source in sources)
        {
            var box = new GameObject("Original cardboard box");
            box.transform.SetParent(parent);
            Vector2 size = new Vector2((float)source.Attribute("width"), (float)source.Attribute("height")) / PPU;
            box.transform.position = World(ReadPoint(source), originY);
            box.transform.rotation = Quaternion.Euler(0, 0, -(float)source.Attribute("angle"));
            box.AddComponent<SpriteRenderer>().sortingOrder = 25;
            var body = box.AddComponent<Rigidbody2D>();
            body.useAutoMass = true;
            body.sleepMode = RigidbodySleepMode2D.StartAsleep;
            var shape = box.AddComponent<BoxCollider2D>();
            shape.size = size;
            shape.density = (float)source.Attribute("density") / RRVehicleController.AreaScale;
            shape.sharedMaterial = GetPhysicsMaterial("ParkBox", (float)source.Attribute("friction"),
                (float)source.Attribute("restitution"));
            var contact = box.AddComponent<BoxCollider2D>();
            contact.size = shape.size;
            contact.isTrigger = true;
            var behavior = box.AddComponent<RRParkBox>();
            behavior.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/boxes-atlas.png");
            behavior.frame = int.Parse(source.Attribute("animationSettings").Value.Split(',')[2]);
            behavior.smashSound = AssetDatabase.LoadAssetAtPath<AudioClip>(
                Root + "/Audio/" + (string)source.Attribute("destroySounds") + ".mp3");
            behavior.hud = hud;
        }
    }

    private static void CreateParkVisitors(XElement original, float originY)
    {
        if ((string)original.Attribute("title") != "Park Life") return;
        var parent = new GameObject("Park Life visitors").transform;
        foreach (var source in original.Element("objects").Elements("people"))
        {
            string frame = source.Attribute("animationSettings").Value.Split(',')[2];
            var visitor = new GameObject("Park visitor");
            visitor.transform.SetParent(parent);
            Vector2 size = new Vector2((float)source.Attribute("width"), (float)source.Attribute("height")) / PPU;
            visitor.transform.position = World(ReadPoint(source), originY);
            var renderer = visitor.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/FlashFrames/parkPerson-" + frame + ".png");
            renderer.sortingOrder = 25;
            visitor.transform.localScale = new Vector3(size.x / renderer.sprite.bounds.size.x,
                size.y / renderer.sprite.bounds.size.y, 1);
        }
    }

    private static Material GetMoonLightMaterial()
    {
        const string materialPath = Root + "/Generated/MoonStreetlight.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("RR/AdditiveSprite"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        return material;
    }

    private static void CreateNightCarLights(Transform parent, XElement config, RRCarData car, int order)
    {
        foreach (var decal in config.Elements("decal").Where(e => (string)e.Attribute("type") == "light"))
        {
            string gfx = (string)decal.Attribute("gfx");
            var art = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/FlashFrames/" + gfx + "-0.png");
            if (!art) continue;
            var light = new GameObject("Original " + gfx);
            light.transform.SetParent(parent, false);
            light.transform.localPosition = new Vector2((float)decal.Attribute("offsetX") - car.width / 2,
                car.height / 2 - (float)decal.Attribute("offsetY")) / PPU;
            light.transform.localRotation = Quaternion.Euler(0, 0, -(float)decal.Attribute("angle"));
            light.transform.localScale = new Vector3((float)decal.Attribute("width") / PPU / art.bounds.size.x,
                (float)decal.Attribute("height") / PPU / art.bounds.size.y, 1);
            var renderer = light.AddComponent<SpriteRenderer>();
            renderer.sprite = art;
            renderer.sortingOrder = (bool)decal.Attribute("addFirst") ? order - 1 : order + 2;
            renderer.sharedMaterial = GetMoonLightMaterial();
        }
    }

    private static void CreateMoonStreetlights(XElement original, float originY)
    {
        var material = GetMoonLightMaterial();
        var beam = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/FlashFrames/lampostLight-0.png");
        var parent = new GameObject("Moonlighting streetlight beams").transform;
        foreach (var source in original.Element("sprites").Elements("lampostLight"))
        {
            var obj = new GameObject("Streetlight beam");
            obj.transform.SetParent(parent, false);
            obj.transform.position = World(ReadPoint(source), originY);
            obj.transform.rotation = Quaternion.Euler(0, 0, -(float)source.Attribute("angle"));
            float width = (float)source.Attribute("width") / PPU;
            float height = (float)source.Attribute("height") / PPU;
            obj.transform.localScale = new Vector3(width / beam.bounds.size.x, height / beam.bounds.size.y, 1);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = beam;
            renderer.flipX = (bool)source.Attribute("reverse");
            renderer.sortingOrder = 79;
            renderer.sharedMaterial = material;
            string[] frames = source.Attribute("animationSettings").Value.Split(',');
            if (frames[1] != "true") continue;
            var flicker = obj.AddComponent<RRStreetlight>();
            flicker.framesPerSecond = float.Parse(frames[0], CultureInfo.InvariantCulture);
            flicker.sequence = string.Concat(frames.Skip(2));
        }
    }

    private static void CreateRain(XElement original, Camera camera)
    {
        var emitters = original.Element("emitters");
        if (emitters == null) return;
        foreach (var item in emitters.Elements().Where(e => e.Name.LocalName is "rainSmall" or "rain" or "rainBig"))
        {
            string gfx = (string)item.Attribute("gfx");
            var rain = new GameObject("Original stage rain - " + gfx).AddComponent<RRStageRain>();
            rain.view = camera;
            rain.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/" + gfx + ".png");
            if (!rain.atlas) throw new InvalidDataException("Missing original rain atlas " + gfx);
            rain.frameWidth = (int)item.Attribute("frameWidth");
            rain.frameHeight = (int)item.Attribute("frameHeight");
            rain.frameCount = (int)item.Attribute("frameQuantity");
            rain.quantity = (int)item.Attribute("quantity");
            rain.width = (float)item.Attribute("width");
            rain.height = (float)item.Attribute("height");
            rain.delay = (float)item.Attribute("delay");
            rain.duration = (float)item.Attribute("duration");
            rain.minSpeed = new Vector2((float)item.Attribute("minSpeedX"), (float)item.Attribute("minSpeedY"));
            rain.maxSpeed = new Vector2((float)item.Attribute("maxSpeedX"), (float)item.Attribute("maxSpeedY"));
            rain.sortingOrder = (string)item.Attribute("layer") switch { "parallax2" => -490, "terrainBackground" => -9, _ => 100 };
        }
    }

    private static void CreateAmbience(XElement original)
    {
        foreach (var item in original.Element("sprites").Elements("sound"))
        {
            var names = ((string)item.Attribute("ambientSounds") ?? "").Split(',');
            var clips = names.Select(name => AssetDatabase.LoadAssetAtPath<AudioClip>(
                Root + "/Audio/" + name + ".mp3")).Where(clip => clip).ToArray();
            if (clips.Length == 0) continue;
            var ambience = new GameObject("Original ambience - " + names[0]).AddComponent<RRLevelAmbience>();
            ambience.source = ambience.gameObject.AddComponent<AudioSource>();
            ambience.source.playOnAwake = false;
            ambience.source.volume = (float)item.Attribute("soundVolume");
            ambience.clips = clips;
            ambience.minimumDelay = (float)item.Attribute("soundRandomMin") / 1000;
            ambience.randomDelay = (float)item.Attribute("soundRandom") / 1000;
            ambience.lightning = (string)item.Attribute("soundCallback") == "CurrentState,Lightning";
        }
    }

    // Original Flash coordinates use top-left sprite positions and Y-down geometry.
    // The original wheel offset specifies the upper-left of the wheel's bounding box:
    // the wheel CENTER therefore requires +radius on BOTH X and Y.
    private static Vector2 WheelLocal(RRCarData car, bool rear)
    {
        float radius = rear ? car.backRadius : car.frontRadius;
        float x = rear ? car.backX : car.frontX;
        float y = rear ? car.backY : car.frontY;
        return new Vector2((x + radius - car.width * .5f) / PPU,
            (car.height * .5f - (y + radius)) / PPU);
    }

    private const float PlayerStartOffset = 1500f / 3.8f;

    private static RRCarData LoadPhysicsCar(RRCarData car)
    {
        var xml = XDocument.Load("OriginalFlash/Extracted/binaryData/1748_Game.Registry__cars.bin");
        foreach (var node in xml.Root.Elements("car"))
        {
            if ((string)node.Element("bodyGfx") != car.bodyGfx) continue;
            // Fields with matching names use the Flash XML values directly.
            foreach (var field in typeof(RRCarData).GetFields())
                if (field.FieldType == typeof(float) && node.Element(field.Name) is XElement value)
                    field.SetValue(car, (float)value);
            car.maxVelocity = (float)node.Element("velocityMax");
            car.suspensionDamping = (float)node.Element("suspensionDampingRatio");
            var coordinates = node.Element("vertices").Value.Split(',');
            car.vertices = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < car.vertices.Length; i++)
            {
                float x = float.Parse(coordinates[2 * i], CultureInfo.InvariantCulture);
                float y = float.Parse(coordinates[2 * i + 1], CultureInfo.InvariantCulture);
                car.vertices[i] = new Vector2(x - car.width / 2, car.height / 2 - y) / PPU;
            }
            return car;
        }
        throw new InvalidDataException("Missing original physics configuration for " + car.bodyGfx);
    }

    private static RRVehicleController BuildPlayer(RRCarData car, RRPoint spawn, float originY, float levelBottom)
    {
        LoadPhysicsCar(car);
        GameObject root = new GameObject("Vehicle - " + car.name);
        var controller = root.AddComponent<RRVehicleController>();
        controller.car = car;
        controller.levelBottom = (originY - levelBottom - car.height / 2) / PPU;
        var chassis = new GameObject("Body - " + car.bodyGfx);
        chassis.transform.SetParent(root.transform, false);
        chassis.transform.position = new Vector3(
            (spawn.x + PlayerStartOffset + car.width / 2) / PPU,
            (originY - spawn.y + car.backY + 2 * car.backRadius - car.height / 2) / PPU, -.1f);
        var renderer = chassis.AddComponent<SpriteRenderer>();
        renderer.sprite = LoadCarArt(car.bodyGfx);
        renderer.sortingOrder = 30;
        if (currentCampaignLevel >= 5)
        {
            renderer.sprite = RRCampaignArt.Car(car.bodyGfx);
            if (car.bodyGfx == "car3") renderer.sharedMaterial = GetUnbrandedBusMaterial(renderer.sprite);
            RRCampaignArt.Fit(renderer, new Vector2(car.width, car.height) / PPU);
        }

        controller.body = AddVehicleBody(chassis, true);
        var shape = chassis.AddComponent<PolygonCollider2D>();
        shape.points = car.vertices;
        shape.density = car.bodyDensity / RRVehicleController.AreaScale;
        controller.chassis = shape;
        controller.bodyNormal = GetPhysicsMaterial(car.bodyGfx + "-Body", car.bodyFriction);
        controller.bodyGrounded = GetPhysicsMaterial(car.bodyGfx + "-BodyGrounded", car.bodyFrictionWheelCollision);
        controller.wheelNormal = GetPhysicsMaterial(car.bodyGfx + "-Wheel", car.wheelFriction);
        controller.noFriction = GetPhysicsMaterial("Vehicle-NoFriction", 0f);
        shape.sharedMaterial = controller.bodyNormal;
        controller.rear = CreateWheel(root.transform, controller, true);
        controller.front = CreateWheel(root.transform, controller, false);
        return controller;
    }

    private static Rigidbody2D AddVehicleBody(GameObject obj, bool continuous)
    {
        var body = obj.AddComponent<Rigidbody2D>();
        body.useAutoMass = true;
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (continuous) body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        return body;
    }

    private static RRVehicleController.Wheel CreateWheel(Transform root, RRVehicleController controller, bool rear)
    {
        RRCarData car = controller.car;
        float density = (rear ? car.backWheelDensity : car.frontWheelDensity) / RRVehicleController.AreaScale;
        Vector2 anchor = WheelLocal(car, rear);
        Vector2 centre = controller.body.position + anchor;
        var axle = new GameObject(rear ? "Rear axle" : "Front axle");
        axle.transform.SetParent(root);
        axle.transform.position = centre;
        var axleBody = AddVehicleBody(axle, false);
        // The Flash axle fixture is a sensor, but still contributes circle mass and inertia.
        // Unity excludes trigger fixtures from auto-mass, so set those values explicitly.
        float axleRadius = car.axilRadius / PPU;
        axleBody.useAutoMass = false;
        axleBody.mass = Mathf.PI * axleRadius * axleRadius * density;
        axleBody.inertia = .5f * axleBody.mass * axleRadius * axleRadius;
        var guide = axle.AddComponent<SliderJoint2D>();
        guide.connectedBody = controller.body;
        guide.autoConfigureConnectedAnchor = false;
        guide.autoConfigureAngle = false;
        guide.anchor = Vector2.zero;
        guide.connectedAnchor = anchor;
        guide.angle = 90f;
        guide.useLimits = true;
        guide.limits = new JointTranslationLimits2D { min = 0f, max = car.suspensionDepth / PPU };

        var spring = axle.AddComponent<SpringJoint2D>();
        spring.connectedBody = controller.body;
        spring.autoConfigureConnectedAnchor = false;
        spring.connectedAnchor = anchor;
        spring.autoConfigureDistance = false;
        spring.distance = 0;
        spring.frequency = car.suspensionFrequency;
        spring.dampingRatio = car.suspensionDamping;

        var wheel = new GameObject(rear ? "Rear wheel" : "Front wheel");
        wheel.transform.SetParent(root);
        wheel.transform.position = new Vector3(centre.x, centre.y, -.12f);
        var wheelBody = AddVehicleBody(wheel, true);
        var shape = wheel.AddComponent<CircleCollider2D>();
        float radius = (rear ? car.backRadius : car.frontRadius) / PPU;
        shape.radius = radius;
        shape.density = density;
        shape.sharedMaterial = controller.wheelNormal;
        var hinge = wheel.AddComponent<HingeJoint2D>();
        hinge.connectedBody = axleBody;
        hinge.autoConfigureConnectedAnchor = false;
        var renderer = wheel.AddComponent<SpriteRenderer>();
        string gfx = rear ? car.backWheelGfx : car.frontWheelGfx;
        renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Cars/Game/Original/FlashFallback/Wheels/" + gfx + ".png");
        renderer.sortingOrder = 35;
        // Scale the renderer on a child so the physics radius remains in world units.
        if (renderer.sprite && Mathf.Abs(renderer.sprite.bounds.size.x - 2 * radius) > .001f)
        {
            var art = new GameObject("Original wheel art");
            art.transform.SetParent(wheel.transform, false);
            var child = art.AddComponent<SpriteRenderer>();
            child.sprite = renderer.sprite;
            child.sortingOrder = renderer.sortingOrder;
            art.transform.localScale = Vector3.one * (2 * radius / child.sprite.bounds.size.x);
            renderer.enabled = false;
        }
        return new RRVehicleController.Wheel { axle = axleBody, collider = shape, anchor = anchor };
    }

    // Evaluate the imported ORIGINAL polygon edges at a given X, and find the
    // highest traversable surface near the start. This avoids spawning in mid-air.
    private static float FindSurfaceY(RRLevelData data,float worldX,float originY)
    {
        float best = float.NegativeInfinity;
        foreach (RRTerrain t in data.terrain)
        {
            if (t.visualOnly || !IsSolidRoadLayer(t.layer)) continue;
            RRPoint[] points = t.points;
            if (points == null || points.Length < 2) continue;
            for (int i=0;i<points.Length;i++)
            {
                Vector2 a = World(points[i],originY);
                Vector2 b = World(points[(i+1)%points.Length],originY);
                if (Mathf.Abs(b.x-a.x) < .003f) continue;
                if (worldX < Mathf.Min(a.x,b.x) || worldX > Mathf.Max(a.x,b.x)) continue;
                float y = Mathf.Lerp(a.y,b.y,(worldX-a.x)/(b.x-a.x));
                if (y > best) best = y;
            }
        }
        return best;
    }

    private static void CreateBackgrounds(Camera camera, float originY, XElement original, bool useStageGradient)
    {
        var level = original ?? XDocument.Load(LevelOneXml).Root;
        int order = -500;
        foreach (var element in level.Element("sprites").Elements())
        {
            string gfx = (string)element.Attribute("gfx");
            bool scrolling = (string)element.Attribute("className") == "scrollingSprite" && gfx != null;
            bool stars = gfx == "background4d";
            if (!scrolling && gfx != "sun" && !stars) continue;
            string path = gfx == "background1b" ? "/Art/FlashFrames/background1b-0.png" :
                scrolling ? "/Art/Backgrounds/" + gfx + ".png" : "/Art/FlashFrames/" + gfx + "-0.png";
            var art = AssetDatabase.LoadAssetAtPath<Sprite>(Root + path);
            if (!art && gfx == "caveTexture") art = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Textures/cave.png");
            if (!art) throw new InvalidDataException("Missing original background art " + path);
            var go = new GameObject("Flash background - " + gfx);
            var layer = go.AddComponent<RRParallaxLayer>();
            layer.followCamera = camera.transform;
            layer.art = art;
            layer.originY = originY;
            layer.authoredCentre = new Vector2((float)element.Attribute("x"), (float)element.Attribute("y"));
            layer.authoredSize = new Vector2((float)element.Attribute("width"), (float)element.Attribute("height"));
            layer.scrollFactor = new Vector2((float)element.Attribute("scrollFactorX"), (float)element.Attribute("scrollFactorY"));
            layer.repeatX = scrolling;
            layer.repeatY = scrolling && ((bool?)element.Attribute("graphicsRepeatY") ?? false);
            layer.textureScrollX = (float?)element.Attribute("scrollX") ?? 0;
            layer.textureScrollY = (float?)element.Attribute("scrollY") ?? 0;
            layer.velocityX = (float?)element.Attribute("velocityX") ?? 0;
            layer.velocityY = (float?)element.Attribute("velocityY") ?? 0;
            layer.startX = (float?)element.Attribute("startX") ?? 0;
            layer.startY = (float?)element.Attribute("startY") ?? 0;
            layer.zoomMultiplier = (float?)element.Attribute("zoomMultiplier") ?? 1;
            layer.drawOrder = scrolling ? order++ : -600;
            if (original != null) layer.tint = RRFlashLevelSource.Tint(element);
        }

        if (useStageGradient)
        {
            var obj = new GameObject("Sky - original stage color stops");
            obj.transform.SetParent(camera.transform, false);
            obj.transform.localPosition = new Vector3(0, 0, 8);
            obj.AddComponent<SpriteRenderer>().sortingOrder = -1000;
            var gradient = obj.AddComponent<RRStageGradient>();
            gradient.view = camera;
            gradient.originY = originY;
            gradient.levelHeight = (float)original.Element("height");
            gradient.border = (float)original.Attribute("borderSize");
            string[] layer = original.Attribute("layers").Value.Split(',')[0].Split(':');
            gradient.scrollFactor = float.Parse(layer[2], CultureInfo.InvariantCulture);
            string[] values = original.Attribute("backgroundColors").Value.Split(',');
            gradient.stops = new RRStageGradient.Stop[values.Length / 3];
            for (int i = 0; i < gradient.stops.Length; i++)
            {
                int index = 3 * i;
                uint rgb = Convert.ToUInt32(values[index][2..], 16);
                gradient.stops[i] = new RRStageGradient.Stop
                {
                    color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255),
                    y = float.Parse(values[index + 1], CultureInfo.InvariantCulture),
                    zoomMultiplier = float.Parse(values[index + 2], CultureInfo.InvariantCulture)
                };
            }
            return;
        }
        if (original != null && (bool?)original.Attribute("daytime") != true) return;
        var sky = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Backgrounds/originalSkyGradient.png");
        if (sky)
        {
            var obj = new GameObject("Sky - original Level 1 color palette");
            obj.transform.SetParent(camera.transform, false);
            obj.transform.localPosition = new Vector3(0,0,8);
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sky;
            sr.sortingOrder = -1000;
            obj.transform.localScale = new Vector3(8f,3.2f,1f);
        }
    }
    private static Material GetUnbrandedBusMaterial(Sprite sprite)
    {
        string path = Root + "/Generated/UnbrandedBus-" + sprite.texture.name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("RR/TexturedTerrain"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.mainTexture = sprite.texture;
        material.SetFloat("_BusPanel", 1);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Sprite LoadCarArt(string gfx)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/FlashFrames/" + gfx + ".png");
        return sprite ? sprite : AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Cars/Game/Original/FlashFallback/Bodies/" + gfx + ".png");
    }

    private static void CreateScenery(RRLevelData data, float originY, bool importPhysicalProps)
    {
        if (data.scenery == null) return;
        GameObject parent = new GameObject("Original scenery - imported from Level " + data.index + " XML");
        foreach (RRScenery item in data.scenery)
        {
            if (importPhysicalProps && (item.gfx == "trafficCone" || item.gfx == "duck")) continue;
            if (item.gfx is "background4d" or "lampostLight") continue;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                Root + "/Art/FlashFrames/" + item.gfx + "-" + item.variant + ".png");
            if (!sprite) sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Scenery/" + item.gfx + ".png");
            if (!sprite) continue;
            var go = new GameObject(item.gfx + " (frame " + item.variant + ")");
            go.transform.SetParent(parent.transform);
            Vector2 position = World(new RRPoint { x = item.x, y = item.y }, originY);
            go.transform.position = new Vector3(position.x,position.y,0f);
            go.transform.rotation = Quaternion.Euler(0f,0f,-item.angle);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (data.index != 1) sr.color = item.tint;
            sr.sortingOrder = item.layer == "worldForeground" ? 50 : item.layer == "objectsForeground" ? 40 : -2;
            float width = Mathf.Max(.05f,item.width / PPU);
            float height = Mathf.Max(.05f,item.height / PPU);
            // Atlas exports can have padded space; match dimensions specified by the original XML.
            Vector2 extent = sprite.rect.size / sprite.pixelsPerUnit;
            if (extent.x > .01f && extent.y > .01f)
                go.transform.localScale = new Vector3((item.reverse ? -1f : 1f)*width/extent.x, height/extent.y, 1f);
        }
    }
    // Build AI cars as visual replays from the original SWF, NOT as
    // physics-enabled clones of the player. Flash AiCar.as does this too.
    // The replay frame provides the actual X/Y/rotation; the aiCar XML's
    // editor placement (e.g. 566,64637 for the bus) is NOT the race start.
    private static void CreateOpponents(RRLevelData data,float originY, XElement original = null)
    {
        RRCarList config = LoadCars();
        var audioCars = XDocument.Load("OriginalFlash/Extracted/binaryData/1748_Game.Registry__cars.bin")
            .Root.Elements("car").ToArray();
        var levelAudio = original ?? XDocument.Load(LevelOneXml).Root;
        var replayCars = levelAudio.Element("sprites").Elements()
            .Where(element => (string)element.Attribute("className") == "aiCar").ToArray();
        float globalSoundRadius = (float)levelAudio.Attribute("soundGlobalRadius");
        var parent = new GameObject("AI rivals - ORIGINAL Flash 10fps recordings (no collisions)");
        for (int i=0;i<replayCars.Length;i++)
        {
            string replayBase = Root + "/Data/Replays/";
            if (original != null) replayBase += "Level" + data.index.ToString("00") + "/";
            replayBase += "ai_replay_" + (i+1).ToString("00");
            if (original != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(replayBase));
                for (int variant = 1; variant <= 3; variant++)
                {
                    string variantPath = replayBase + "_" + variant + ".json";
                    string decoded = RRFlashLevelSource.DecodeReplay(replayCars[i], variant);
                    // Unity may memory-map a replay used in the preceding Play Mode run.
                    // Leave identical assets in place instead of rewriting every recording.
                    if (!File.Exists(variantPath) || File.ReadAllText(variantPath) != decoded)
                    {
                        File.WriteAllText(variantPath, decoded);
                        AssetDatabase.ImportAsset(variantPath, ImportAssetOptions.ForceSynchronousImport);
                    }
                }
            }
            string path = replayBase + ".json";
            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            var originalFirst = AssetDatabase.LoadAssetAtPath<TextAsset>(replayBase + "_1.json");
            if (originalFirst) json = originalFirst;
            if (!json)
            {
                Debug.LogWarning("Missing recorded opponent data at " + path);
                continue;
            }
            RRReplayData replay = JsonUtility.FromJson<RRReplayData>(json.text);
            if (replay == null || replay.frames == null || replay.frames.Length < 2) continue;
            int carIndex = Mathf.Clamp(replay.carType,0,config.cars.Length-1);
            RRCarData car = config.cars[carIndex];
            var replaySource = replayCars[i];
            RRReplayFrame first = replay.frames[0];
            var root = new GameObject("Original AI " + (i+1) + " - " + car.name);
            root.transform.SetParent(parent.transform);
            root.transform.position = new Vector3((first.x + car.width*.5f)/PPU,
                (originY-first.y-car.height*.5f)/PPU,-.12f);
            var graphics = new GameObject("Body - " + car.bodyGfx);
            graphics.transform.SetParent(root.transform,false);
            Sprite sprite = data.index == 4 && car.bodyGfx == "car2"
                ? AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/FlashFrames/car2Hud4-0.png")
                : LoadCarArt(car.bodyGfx);
            var sr = graphics.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (data.index >= 5)
            {
                sr.sprite = RRCampaignArt.Car(car.bodyGfx, (int?)replaySource.Attribute("paintJob") ?? 0);
                sr.color = RRFlashLevelSource.Tint(replaySource);
                if (car.bodyGfx == "car3") sr.sharedMaterial = GetUnbrandedBusMaterial(sr.sprite);
                RRCampaignArt.Fit(sr, new Vector2(car.width, car.height) / PPU);
            }
            if (data.index < 5 && car.bodyGfx == "car3" && sprite) sr.sharedMaterial = GetUnbrandedBusMaterial(sprite);
            root.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = 29;
            sr.sortingOrder = 0;
            Transform rear = CreateGhostWheel(root.transform,car,true);
            Transform front = CreateGhostWheel(root.transform,car,false);
            RRReplayGhost ghost = root.AddComponent<RRReplayGhost>();
            ghost.recording = json;
            ghost.recording2 = AssetDatabase.LoadAssetAtPath<TextAsset>(replayBase + "_2.json");
            ghost.recording3 = AssetDatabase.LoadAssetAtPath<TextAsset>(replayBase + "_3.json");
            ghost.originY = originY;
            ghost.bodyWidthPixels = car.width;
            ghost.bodyHeightPixels = car.height;
            ghost.rearRadius = car.backRadius;
            ghost.frontRadius = car.frontRadius;
            ghost.maxVelocity = car.maxVelocity;
            ghost.rearWheel = rear;
            ghost.frontWheel = front;
            ghost.speedMultiplier = 1f;
            ghost.startDelay = 4.5f;
            var audioCar = audioCars[carIndex];
            var replayCar = replayCars[i];
            if ((bool?)levelAudio.Attribute("daytime") == false)
            {
                sr.color = RRFlashLevelSource.Tint(replayCar);
                CreateNightCarLights(root.transform, audioCar, car, 0);
            }
            ghost.useCatchup = (bool)replayCar.Attribute("useCatchup");
            ghost.normalSpeed = new Vector2((float)replayCar.Attribute("minSpeedMultiplier"), (float)replayCar.Attribute("maxSpeedMultiplier"));
            ghost.playerAheadSpeed = new Vector2((float)replayCar.Attribute("catchupPlayerInfrontMinSpeed"), (float)replayCar.Attribute("catchupPlayerInfrontMaxSpeed"));
            ghost.playerBehindSpeed = new Vector2((float)replayCar.Attribute("catchupPlayerBehindMinSpeed"), (float)replayCar.Attribute("catchupPlayerBehindMaxSpeed"));
            string engineName = (string)audioCar.Element("engineSound");
            ghost.engineClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + engineName + ".wav");
            ghost.engineVolume = (float)audioCar.Element("engineSoundVolume") * (float)replayCar.Attribute("soundVolume");
            ghost.engineRadius = ((float)replayCar.Attribute("soundRadius") + globalSoundRadius) / PPU;
            ghost.turboClip = AssetDatabase.LoadAssetAtPath<AudioClip>(
                Root + "/Audio/" + (string)audioCar.Element("turboSound") + ".mp3");
            ghost.turboOnGrid = (bool)audioCar.Element("turboPlaySoundOnStartLine");
            // No Rigidbody2D/Collider2D. Recorded rivals are visual ghosts and
            // cannot topple the player even when they cross his position.
        }
    }

    private static Transform CreateGhostWheel(Transform parent,RRCarData car,bool rear)
    {
        Vector2 offset = WheelLocal(car,rear);
        float radius = (rear ? car.backRadius : car.frontRadius)/PPU;
        string gfx = rear ? car.backWheelGfx : car.frontWheelGfx;
        var wheel = new GameObject(rear ? "Rear wheel (original)" : "Front wheel (original)");
        wheel.transform.SetParent(parent,false);
        wheel.transform.localPosition = new Vector3(offset.x,offset.y,-.025f);
        var art = new GameObject("Wheel art - " + gfx);
        art.transform.SetParent(wheel.transform,false);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Cars/Game/Original/FlashFallback/Wheels/" + gfx + ".png");
        var sr = art.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 1;
        if (sprite && sprite.bounds.size.x > .0001f)
        {
            float scale = 2f*radius/sprite.bounds.size.x;
            art.transform.localScale = Vector3.one*scale;
        }
        return wheel.transform;
    }
    private static Texture2D[] LoadHudFrames(string graphic, params int[] frames) =>
        frames.Select(frame => AssetDatabase.LoadAssetAtPath<Texture2D>(
            Root + "/Art/FlashFrames/" + graphic + "Hud" + frame + "-0.png")).ToArray();

    private static void CreateVehicleEffects(RRVehicleController player, RRCameraAndHUD hud)
    {
        var car = XDocument.Load("OriginalFlash/Extracted/binaryData/1748_Game.Registry__cars.bin")
            .Root.Elements("car").First(element => (string)element.Element("bodyGfx") == player.car.bodyGfx);
        var effects = player.gameObject.AddComponent<RRVehicleEffects>();
        effects.player = player;
        effects.hud = hud;
        effects.engine = player.body.gameObject.AddComponent<AudioSource>();
        effects.engine.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + car.Element("engineSound").Value + ".wav");
        effects.effectsSound = player.body.gameObject.AddComponent<AudioSource>();
        effects.tireSound = player.body.gameObject.AddComponent<AudioSource>();
        effects.tireSound.loop = true;
        effects.tireSound.playOnAwake = false;
        effects.rocketSound = player.body.gameObject.AddComponent<AudioSource>();
        effects.rocketSound.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/rocket.mp3");
        effects.rocketSound.loop = true;
        effects.rocketSound.volume = 0;
        effects.skid = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/skid1.mp3");
        effects.spinSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/skid2.mp3");
        effects.splashBig = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/splashBig.mp3");
        effects.splashSmall = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/splashSmall.mp3");
        effects.engine.loop = true;
        effects.engine.volume = 0;
        effects.enginePitchStart = (float)car.Element("engineSoundPitchStart");
        effects.engineVolume = (float)car.Element("engineSoundVolume");
        effects.explosion = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/explosion.mp3");
        effects.turbo = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/turbo.mp3");
        effects.carTurbo = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + car.Element("turboSound").Value + ".mp3");
        effects.stunt6 = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/stunt6.mp3");
        effects.stunt7 = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/stunt7.mp3");
        effects.perfect = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/perfect.mp3");
        effects.combo = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/combo.mp3");
        effects.highSpeedStuntVoices = Enumerable.Range(0, 6)
            .Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/stunt" + i + ".mp3")).ToArray();
        bool asphalt = hud.levelIndex == 4 || hud.levelIndex >= 5 &&
            RRFlashLevelSource.Open(hud.levelIndex).Element("objects").Elements("vectorTerrain")
                .Any(e => (string)e.Attribute("gfx") == "asphaltTerrain");
        effects.asphaltDust = asphalt;
        effects.groundParticleMaxSpeed = asphalt ? 2.5f : 3;
        effects.grass = asphalt
            ? CreateParticles("Asphalt tire grit", player.transform, "squareParticle-0", .25f, .06f, 0,
                new Color32(0x5b, 0x5b, 0x60, 0xff))
            : CreateParticles("Launch grass", player.transform, "grass-speck", .45f, .06f, 1.2f,
                new Color32(0x55, 0x7E, 0x41, 0xFF));
        var turbo = new GameObject("Original Flash turbo");
        turbo.transform.SetParent(player.body.transform, false);
        float width = (float)car.Element("turboWidth");
        float height = (float)car.Element("turboHeight");
        turbo.transform.localPosition = new Vector3(
            ((float)car.Element("turboOffsetX") + width / 2 - player.car.width / 2) / PPU,
            (player.car.height / 2 - (float)car.Element("turboOffsetY") - height / 2 + 6) / PPU, 0);
        effects.turboFlame = turbo.AddComponent<SpriteRenderer>();
        effects.turboFlame.sortingOrder = 28;
        effects.turboFlame.enabled = false;
        effects.turboFrames = new Sprite[4];
        for (int i = 0; i < effects.turboFrames.Length; i++)
            effects.turboFrames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/FlashFrames/turbo-" + i + ".png");
        effects.splash = CreateParticles("Water entry splash", player.transform, "splash", .5f, .06f, 0,
            Color.white);
        var splashMain = effects.splash.main;
        splashMain.gravityModifier = 3f / Mathf.Abs(Physics.gravity.y);
        var grassMain = effects.grass.main;
        grassMain.gravityModifier = (asphalt ? 3 : 2.5f) / Mathf.Abs(Physics.gravity.y);
        if (asphalt)
        {
            grassMain.startLifetime = new ParticleSystem.MinMaxCurve(.25f, 1.25f);
            grassMain.startSize3D = true;
            grassMain.startSizeX = .06f;
            grassMain.startSizeY = .03f;
            var size = effects.grass.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, 1), new Keyframe(.75f, .75f), new Keyframe(1, .1f)));
        }
        {
            foreach (var body in new[] { player.body, player.rear.Body, player.front.Body })
            {
                var impact = body.gameObject.AddComponent<RRAsphaltImpact>();
                impact.output = effects.effectsSound;
                impact.wheel = body != player.body;
                impact.effects = effects;
                string cue = impact.wheel ? "tireImpact" : "carImpact1";
                impact.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + cue + ".mp3");
            }
        }
        RRCampaignImporter.ConfigureGroundEffects(RRFlashLevelSource.Open(hud.levelIndex), effects, hud.levelIndex);
        effects.recoveryBurst = CreateParticles("Recovery explosion", player.transform, "recovery", 1.5f, .32f, 0,
            Color.white);
        var recoveryColors = effects.recoveryBurst.colorOverLifetime;
        var recoveryGradient = new Gradient();
        recoveryGradient.SetKeys(new[] { new GradientColorKey(Color.red, 0),
            new GradientColorKey(Color.white, .25f), new GradientColorKey(Color.red, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(0, 1) });
        recoveryColors.color = recoveryGradient;
    }

    private static ParticleSystem CreateParticles(string name, Transform parent, string graphic,
        float life, float size, float speed, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var system = go.AddComponent<ParticleSystem>();
        var main = system.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = life;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0, speed);
        main.startSize = size;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = size / 2;
        var colors = system.colorOverLifetime;
        colors.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
        colors.color = gradient;
        var materialPath = Root + "/Generated/Effect-" + graphic + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/" + graphic + ".png");
        EditorUtility.SetDirty(material);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 90;
        return system;
    }

    private static void CreateBirds(float originY, Transform camera, XElement original = null)
    {
        var source = (original ?? XDocument.Load(LevelOneXml).Root).Element("boids").Element("birds");
        var flock = new GameObject("Level 1 birds").AddComponent<RRBirdFlock>();
        flock.followCamera = camera;
        flock.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/birds.png");
        flock.originY = originY;
        var halfBounds = new Vector2((float)source.Attribute("width"), (float)source.Attribute("height")) / 2;
        flock.start = new Vector2((float)source.Attribute("x"), (float)source.Attribute("y")) + halfBounds;
        var node = source.Element("node");
        flock.target = new Vector2((float)node.Attribute("x"), (float)node.Attribute("y")) + halfBounds;
        flock.quantity = (int)source.Attribute("quantity");
        flock.scroll = (float)source.Attribute("scrollFactorX");
        flock.speed = (float)source.Attribute("maxSpeed") * (float)source.Attribute("speedMultiplier");
    }

    private static Material GetTerrainBackdrop(Material source)
    {
        string path = Root + "/Generated/TerrainBackdrop.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(source);
            material.SetColor("_BaseColor", new Color32(0x77, 0x77, 0x77, 0xff));
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    private static void CreateCountdown(RRVehicleController player, RRCameraAndHUD hud)
    {
        const float startDelay = 4.5f; // 90 Flash frames at 20 animation frames per second.
        player.startDelay = startDelay;
        hud.startArt = LoadHudFrames("startRace", 1, 31, 61, 91);
        hud.startTick = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/start_a.mp3");
        hud.startGo = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/start_b.mp3");
        hud.hudSounds = hud.gameObject.AddComponent<AudioSource>();
        hud.hudSounds.playOnAwake = false;
        hud.homeArt = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/home.png");
        hud.moneyArt = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/money.png");
        hud.vignetteArt = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/vignette.png");
    }

    private static void CreateLevelOnePresentation(float originY, RRVehicleController player, RRCameraAndHUD hud)
    {
        CreateCountdown(player, hud);
        var level = XDocument.Load(LevelOneXml).Root;
        var wildlife = new GameObject("Original first pond wildlife").AddComponent<RRWaterWildlife>();
        wildlife.pond = player.waterVolumes[0];
        var duck = level.Element("objects").Element("duck");
        wildlife.duckStart = World(ReadPoint(duck), originY);
        wildlife.duckAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/duck-atlas.png");
        wildlife.duckSound = wildlife.gameObject.AddComponent<AudioSource>();
        wildlife.duckSound.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/quack.mp3");
        wildlife.duckSound.playOnAwake = false;
        var fish = level.Element("boids").Element("fish");
        wildlife.fishAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FlashFrames/fish-atlas.png");
        wildlife.fishTarget = World(ReadPoint(fish.Element("node")), originY);
        wildlife.fishBounds = new Vector2((float)fish.Attribute("width"), (float)fish.Attribute("height")) / PPU;
        wildlife.fishCount = (int)fish.Attribute("quantity");
        wildlife.fishSpeed = (float)fish.Attribute("maxSpeed") * (float)fish.Attribute("speedMultiplier") / PPU;

        CreateTutorials(level, originY, player, hud, false);
    }

    private static void CreateTutorials(XElement level, float originY, RRVehicleController player,
        RRCameraAndHUD hud, bool enabled)
    {
        foreach (var hint in level.Element("objects").Elements("tutorial"))
        {
            var obj = new GameObject("Original tutorial trigger");
            Vector2 centre = World(ReadPoint(hint), originY);
            float width = (float)hint.Attribute("width"), height = (float)hint.Attribute("height");
            var coords = hint.Attribute("vertices").Value.Split(',');
            var points = new Vector2[coords.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                float x = float.Parse(coords[2 * i], CultureInfo.InvariantCulture);
                float y = float.Parse(coords[2 * i + 1], CultureInfo.InvariantCulture);
                points[i] = centre + new Vector2(x - width / 2, height / 2 - y) / PPU;
            }
            var collider = obj.AddComponent<PolygonCollider2D>();
            collider.points = points;
            collider.isTrigger = true;
            var zone = obj.AddComponent<RRTutorialZone>();
            obj.SetActive(enabled);
            zone.player = player;
            zone.hud = hud;
            int frame = int.Parse(hint.Attribute("animationSettings").Value.Split(',')[2]);
            zone.art = LoadHudFrames("tutorial", frame + 1)[0];
            zone.duration = (float)hint.Attribute("duration");
            float screenY = (float)hint.Attribute("screenY");
            if (enabled) screenY = Mathf.Min(screenY, 260 - height);
            zone.screenRect = new Rect((float)hint.Attribute("screenX"), screenY, width, height);
        }
    }

    private static void CreateLevelOneFeatures(float originY, RRVehicleController player, RRCameraAndHUD hud)
        => CreateRaceFeatures(XDocument.Load(LevelOneXml).Root, originY, player, hud, true);

    private static void CreateRaceFeatures(XElement original, float originY, RRVehicleController player,
        RRCameraAndHUD hud, bool importCones)
    {
        var parent = new GameObject("Original race triggers");
        CreateWaterVolumes(original, originY, player, parent.transform);
        if (importCones) CreateTrafficCones(original, originY, player);
        foreach (var shape in original.Element("box2dShapes").Elements("forceShape"))
        {
            string type = (string)shape.Attribute("userData");
            if (type != "checkpoint" && type != "exit") continue;
            Vector2[] points = WorldPolygon(shape, originY);
            var obj = new GameObject(type);
            obj.transform.SetParent(parent.transform, false);
            var sensor = obj.AddComponent<PolygonCollider2D>();
            sensor.points = points;
            sensor.isTrigger = true;
            if (type == "checkpoint")
            {
                var checkpoint = obj.AddComponent<RRCheckpoint>();
                checkpoint.player = player;
                checkpoint.position = points[3] +
                    Vector2.up * (player.car.backY + 2 * player.car.backRadius) / PPU;
                Vector2 surface = points[2] - points[3];
                checkpoint.angle = Mathf.Atan2(surface.y, surface.x) * Mathf.Rad2Deg;
            }
            else
            {
                var finish = obj.AddComponent<RRFinishTrigger>();
                finish.player = player;
                finish.hud = hud;
            }
        }
    }

    private static Vector2[] WorldPolygon(XElement shape, float originY)
    {
        var points = new List<Vector2> { World(ReadPoint(shape), originY) };
        foreach (var node in shape.Elements("node")) points.Add(World(ReadPoint(node), originY));
        return points.ToArray();
    }

    private static void CreateWaterVolumes(XElement level, float originY, RRVehicleController player, Transform parent)
    {
        var volumes = new List<RRWaterVolume>();
        foreach (var shape in level.Element("box2dShapes").Elements("buoyancyShape"))
        {
            Vector2[] points = WorldPolygon(shape, originY);
            var obj = new GameObject("Original buoyancy volume");
            obj.transform.SetParent(parent, false);
            var sensor = obj.AddComponent<PolygonCollider2D>();
            sensor.points = points;
            sensor.isTrigger = true;
            var water = obj.AddComponent<RRWaterVolume>();
            water.player = player;
            water.density = (float)shape.Attribute("density");
            water.linearDrag = (float)shape.Attribute("linearDrag");
            water.angularDrag = (float)shape.Attribute("angularDrag");
            water.upwardGravity = new Vector2(-(float)shape.Attribute("gravityX"),
                (float)shape.Attribute("gravityY")) * RRVehicleController.Scale;

            // A water sprite names its associated fixture via an interior sample point.
            // Use its rest-state wave offset for the buoyancy plane.
            water.surfaceY = points[0].y;
            foreach (var sprite in level.Element("sprites").Elements("water"))
            {
                var node = sprite.Element("node");
                float sampleX = node != null ? (float)node.Attribute("x") :
                    (float)sprite.Attribute("x") + (float)sprite.Attribute("width") / 2;
                if (sampleX / PPU < points.Min(p => p.x) || sampleX / PPU > points.Max(p => p.x)) continue;
                water.surfaceY = (originY - (float)sprite.Attribute("y") -
                    (float)sprite.Attribute("waveOffset")) / PPU;
                break;
            }
            volumes.Add(water);
        }
        player.waterVolumes = volumes.ToArray();
        foreach (var sprite in level.Element("sprites").Elements("water"))
        {
            float surfaceY = (originY - (float)sprite.Attribute("y") - (float)sprite.Attribute("waveOffset")) / PPU;
            CreateWaterArt(sprite, surfaceY, parent);
        }
    }

    private static void CreateWaterArt(XElement water, float surfaceY, Transform parent)
    {
        // Lava is an additive red-to-orange color transform in FlxBox2dWater.Create,
        // not the blue pond bitmap multiplied by red (which turns it nearly black).
        if ((string)water.Attribute("colorTop") == "0xffff0000")
        {
            CreateLavaArt(water, surfaceY, parent);
            return;
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Water/waterSurface.png");
        if (!sprite) return;
        float width = (float)water.Attribute("width") / PPU;
        float height = ((float)water.Attribute("height") - (float)water.Attribute("waveOffset")) / PPU;
        var art = new GameObject("Still water surface");
        art.transform.SetParent(parent, false);
        art.transform.position = new Vector2((float)water.Attribute("x") / PPU + width / 2,
            surfaceY - height / 2);
        art.transform.localScale = new Vector3(width / sprite.bounds.size.x, height / sprite.bounds.size.y, 1);
        var renderer = art.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 70;
        if (ColorUtility.TryParseHtmlString("#" + ((string)water.Attribute("colorTop") ?? "0xffFFFFFF").Substring(4), out var tint))
            renderer.color = tint;
    }

    private static void CreateLavaArt(XElement source, float surfaceY, Transform parent)
    {
        float width = (float)source.Attribute("width") / PPU;
        float height = ((float)source.Attribute("height") - (float)source.Attribute("waveOffset")) / PPU;
        // The original color transform reaches ColorBottom after WaveOffset * 3 pixels.
        float gradient = Mathf.Min(height, (float)source.Attribute("waveOffset") * 3 / PPU);
        Color ReadArgb(string key)
        {
            uint value = Convert.ToUInt32(((string)source.Attribute(key)).Substring(2), 16);
            return new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, (byte)(value >> 24));
        }
        Color top = ReadArgb("colorTop"), bottom = ReadArgb("colorBottom");
        var mesh = new Mesh { name = "Original lava color gradient" };
        mesh.vertices = new[] { Vector3.zero, new Vector3(width, 0, 0), new Vector3(0, -gradient, 0),
            new Vector3(width, -gradient, 0), new Vector3(0, -height, 0), new Vector3(width, -height, 0) };
        mesh.colors = new[] { top, top, bottom, bottom, bottom, bottom };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
        mesh.RecalculateBounds();
        string path = Root + "/Generated/Lava_L" + currentCampaignLevel.ToString("00") + "_" +
            (string)source.Attribute("x") + "_" + (string)source.Attribute("y") + ".asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved) { EditorUtility.CopySerialized(mesh, saved); UnityEngine.Object.DestroyImmediate(mesh); mesh = saved; }
        else AssetDatabase.CreateAsset(mesh, path);
        const string materialPath = Root + "/Generated/OriginalCaveLava.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(Shader.Find("RR/CaveLavaVertexColors"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        var art = new GameObject("Original lava color gradient");
        art.transform.SetParent(parent, false);
        art.transform.position = new Vector2((float)source.Attribute("x") / PPU, surfaceY);
        art.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = art.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 70; // Original foreground terrain masks the bottom of the pool.
    }

    private static void CreateTrafficCones(XElement level, float originY, RRVehicleController player)
    {
        var parent = new GameObject("Original collidable props");
        foreach (var cone in level.Element("objects").Elements("trafficCone"))
        {
            var obj = new GameObject("trafficCone");
            obj.transform.SetParent(parent.transform, false);
            obj.transform.position = World(ReadPoint(cone), originY);
            obj.transform.rotation = Quaternion.Euler(0, 0, -(float)cone.Attribute("angle"));
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Scenery/trafficCone.png");
            renderer.sortingOrder = 40;
            renderer.color = RRFlashLevelSource.Tint(cone);
            float width = (float)cone.Attribute("width");
            float height = (float)cone.Attribute("height");
            var body = obj.AddComponent<Rigidbody2D>();
            body.useAutoMass = true;
            var polygon = obj.AddComponent<PolygonCollider2D>();
            var coordinates = cone.Attribute("vertices").Value.Split(',');
            var points = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                float x = float.Parse(coordinates[2 * i], CultureInfo.InvariantCulture);
                float y = float.Parse(coordinates[2 * i + 1], CultureInfo.InvariantCulture);
                points[i] = new Vector2(x - width / 2, height / 2 - y) / PPU;
            }
            polygon.points = points;
            polygon.density = (float)cone.Attribute("density") / RRVehicleController.AreaScale;
            polygon.sharedMaterial = GetPhysicsMaterial("TrafficCone", (float)cone.Attribute("friction"));
            var sensor = obj.AddComponent<PolygonCollider2D>();
            sensor.points = points;
            sensor.density = 0;
            sensor.isTrigger = true;
            var impact = obj.AddComponent<RRTrafficCone>();
            impact.player = player;
            impact.solid = polygon;
            impact.hud = UnityEngine.Object.FindAnyObjectByType<RRCameraAndHUD>();
            RRCampaignImporter.ConfigureConeAudio(impact, level, cone);
        }
    }

    private static void CreateFinish(RRLevelData data, float originY, RRVehicleController player, RRCameraAndHUD hud)
    {
        if (data.finish == null) return;
        Vector2 finish = World(data.finish,originY);
        GameObject obj = new GameObject("Finish line - original position");
        obj.transform.position = new Vector3(finish.x,finish.y,0);
        var box = obj.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(1f,8f);
        var trigger = obj.AddComponent<RRFinishTrigger>();
        trigger.player = player;
        trigger.hud = hud;
    }
    private static void AddGroundEdge(GameObject parent, Vector2[] outline, RRTerrain terrain, int sortingOrder,
        float widthScale, bool asphalt)
    {
        if (terrain.lineTextures == null || terrain.lineSize <= 0) return;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[(i + 1) % outline.Length];
            Vector2 direction = b - a;
            if (Mathf.Abs(direction.x) < .0001f) continue;
            float angle = Mathf.Repeat(Mathf.Atan2(-direction.y, direction.x) * Mathf.Rad2Deg, 360);
            int texture = Mathf.Min(terrain.lineTextures.Length - 1, (int)(angle * terrain.lineTextures.Length / 360));
            string textureName = terrain.lineTextures[texture];
            if (!textureName.StartsWith(asphalt ? "asphalt" : terrain.gfx == "snowTerrain" ? "snow" : "grass", StringComparison.Ordinal)) continue;
            var material = asphalt || terrain.gfx == "snowTerrain" || currentCampaignLevel >= 5
                ? GetGroundEdgeMaterial(textureName) : GetGroundEdgeMaterial();

            var rim = new GameObject(asphalt ? "Original asphalt edge" : "Original grassy edge");
            rim.transform.SetParent(parent.transform, false);
            var line = rim.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.widthMultiplier = terrain.lineSize * widthScale / PPU;
            line.textureMode = LineTextureMode.Tile;
            line.textureScale = new Vector2(PPU / material.mainTexture.width, 1);
            line.sortingOrder = sortingOrder;
            line.sharedMaterial = material;
        }
    }

    private static Material GetImportedTerrainMaterial(Material source, Color tint)
    {
        string name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source));
        string path = Root + "/Generated/" + name + "_" + ColorUtility.ToHtmlStringRGBA(tint) + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(source);
        material.SetColor("_BaseColor", tint);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
    private static Material GetGroundEdgeMaterial(string textureName = "grassTrim")
    {
        string path = Root + "/Generated/" + (textureName == "grassTrim" ? "GrassEdge" : textureName + "Edge") + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        Shader shader = Shader.Find("RR/TexturedTerrain");
        if (!shader) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/" + textureName + ".png");
        mat.mainTexture = texture;
        mat.SetTexture("_MainTex",texture);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    private static PhysicsMaterial2D GetPhysicsMaterial(string name, float friction, float restitution = 0)
    {
        string path = Root + "/Generated/" + name + ".physicsMaterial2D";
        var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (!material)
        {
            material = new PhysicsMaterial2D(name);
            AssetDatabase.CreateAsset(material, path);
        }
        material.friction = friction;
        material.frictionCombine = PhysicsMaterialCombine2D.Mean;
        material.bounciness = restitution;
        EditorUtility.SetDirty(material);
        return material;
    }
    private static Material GetGroundMaterial(string gfx)
    {
        string group = gfx == "caveTexture" ? "cave" : gfx == "brickTexture" ? "brick" : gfx == "meshFence" ? "fence" :
            (gfx ?? "mudTerrain").ToLowerInvariant().Contains("asphalt") ? "asphalt" :
            (gfx ?? "").ToLowerInvariant().Contains("snow") ? "snow" :
            (gfx ?? "").ToLowerInvariant().Contains("grass") ? "grass" : "mud";
        string path = Root + "/Generated/Terrain_" + group + "_v02.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        Shader shader = Shader.Find("RR/TexturedTerrain");
        if (!shader) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader);
        mat.name = "Original textured terrain " + group;
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/" + group + ".png");
        if (texture)
        {
            mat.mainTexture = texture;
            mat.SetTexture("_MainTex",texture);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",Color.white);
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    // Simple ear-clipping for 2D terrain polygons. Collision edges are imported even
    // if a malformed/degenerated original polygon cannot be triangulated for the preview.
    private static bool TerrainFillMatches(Vector2[] polygon, Mesh mesh)
    {
        double expected = 0, actual = 0;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
            expected += (double)a.x * b.y - (double)b.x * a.y;
        }
        var vertices = mesh.vertices;
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
            actual += Math.Abs(((double)b.x - a.x) * (c.y - a.y) - ((double)c.x - a.x) * (b.y - a.y));
        }
        return Math.Abs(actual - Math.Abs(expected)) <= Math.Max(.001, Math.Abs(expected) * .00001);
    }

    private static List<int> Triangulate(Vector2[] vertices)
    {
        var output = new List<int>();
        if (vertices == null || vertices.Length < 3) return output;
        int count = vertices.Length;
        // Remove repeated closing point from triangulation only.
        if (Vector2.Distance(vertices[0], vertices[count-1]) < .001f) count--;
        if (count < 3) return output;
        List<int> remaining = new List<int>(count);
        float area = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = vertices[i], b = vertices[(i + 1) % count];
            area += a.x * b.y - b.x * a.y;
        }
        bool ccw = area > 0;
        for (int i = 0; i < count; i++) remaining.Add(i);
        int guard = count * count;
        while (remaining.Count > 2 && guard-- > 0)
        {
            bool removed = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                int a = remaining[(i + remaining.Count - 1) % remaining.Count];
                int b = remaining[i];
                int c = remaining[(i + 1) % remaining.Count];
                Vector2 A = vertices[a], B = vertices[b], C = vertices[c];
                float cross = (B.x-A.x)*(C.y-A.y) - (B.y-A.y)*(C.x-A.x);
                if ((ccw ? cross : -cross) <= 0.0001f) continue;
                bool contains = false;
                for (int j = 0; j < remaining.Count; j++)
                {
                    int p = remaining[j]; if (p==a || p==b || p==c) continue;
                    if (PointInside(vertices[p], A,B,C)) { contains = true; break; }
                }
                if (contains) continue;
                if (ccw) {output.Add(a);output.Add(b);output.Add(c);}
                else { output.Add(a);output.Add(c);output.Add(b); }
                remaining.RemoveAt(i);
                removed = true;
                break;
            }
            if (!removed) break;
        }
        return remaining.Count == 2 ? output : new List<int>();
    }
    private static bool PointInside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float s1 = Cross(a,b,p), s2 = Cross(b,c,p), s3 = Cross(c,a,p);
        bool hasNegative = (s1 < -0.0001f) || (s2 < -0.0001f) || (s3 < -0.0001f);
        bool hasPositive = (s1 > 0.0001f) || (s2 > 0.0001f) || (s3 > 0.0001f);
        return !(hasNegative && hasPositive);
    }
    private static float Cross(Vector2 a, Vector2 b, Vector2 p) =>
        (b.x-a.x)*(p.y-a.y) - (b.y-a.y)*(p.x-a.x);
}
#endif
