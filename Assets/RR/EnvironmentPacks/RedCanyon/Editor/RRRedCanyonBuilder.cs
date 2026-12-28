using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Rebuilds ONLY Levels 19-21 from the Red Canyon JSON data. It reads the
// approved Level 1 scene for the vehicle, HUD, controls and rival templates,
// never saves it, and writes the three custom scenes plus their generated
// meshes/materials. All terrain, cliffs, gaps, bridges, props and coins in
// these three scenes come from the authored JSON.
[InitializeOnLoad]
public static class RRRedCanyonBuilder
{
    private const string Root = "Assets/RR/EnvironmentPacks/RedCanyon";
    [Serializable] private class Extra
    {
        public float bridge_from, bridge_to, gap_from, gap_to;
        public string bridge_art;
        public float[] cones;
        public RRRedCanyonCourse.Gap[] gaps;
        public RRRedCanyonCourse.StuntArea[] stunts;
    }

    private static double next;
    static RRRedCanyonBuilder() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1;
        const string job = "Diagnostics/red-canyon-build.job";
        if (!File.Exists(job)) return;
        string request = File.ReadAllText(job).Trim();
        File.Delete(job);
        try
        {
            if (request == "open19") Open19();
            else if (request == "all") BuildAll();
            else BuildOnly(int.Parse(request));
            File.WriteAllText("Diagnostics/red-canyon-build-status.txt", "Completed " + request);
        }
        catch (Exception e)
        {
            File.WriteAllText("Diagnostics/red-canyon-build-status.txt", e.ToString());
            Debug.LogException(e);
        }
    }

    [MenuItem("Renegade Racing/Red Canyon/Build ONLY Levels 19-21 (SAFE)")]
    public static void BuildAll() { for (int n = 19; n <= 21; n++) BuildOnly(n); }
    [MenuItem("Renegade Racing/Red Canyon/Open Level 19 - Desert Stunt Run")]
    public static void Open19() => Open(19);
    [MenuItem("Renegade Racing/Red Canyon/Open Level 20 - Canyon Breaker")]
    public static void Open20() => Open(20);
    [MenuItem("Renegade Racing/Red Canyon/Open Level 21 - Desert Immortal")]
    public static void Open21() => Open(21);

    private static void Open(int number)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Exit Play Mode and save/discard unsaved changes before opening a course.");
        EditorSceneManager.OpenScene(Directory.GetFiles("Assets/RR/Scenes/Custom", $"Level{number}_*.unity")
            .Single().Replace('\\', '/'));
    }

    [MenuItem("Renegade Racing/Red Canyon/Build Level 19 - Desert Stunt Run")]
    public static void Build19() => BuildOnly(19);
    [MenuItem("Renegade Racing/Red Canyon/Build Level 20 - Canyon Breaker")]
    public static void Build20() => BuildOnly(20);
    [MenuItem("Renegade Racing/Red Canyon/Build Level 21 - Desert Immortal")]
    public static void Build21() => BuildOnly(21);

    public static void BuildOnly(int number)
    {
        if (number < 19 || number > 21) throw new InvalidOperationException("Red Canyon builder accepts ONLY 19, 20 and 21.");
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var active = SceneManager.GetActiveScene();
        // A failed previous build leaves its half-generated, untitled scene
        // active. Discard only that nameless scratch scene; a user scene with a
        // real path is never touched.
        if (active.isDirty && string.IsNullOrEmpty(active.path))
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save or discard your current unsaved scene first; the builder never saves a source scene.");
        string json = Directory.GetFiles(Root + "/Data", $"Level{number}_*.json").Single();
        var data = JsonUtility.FromJson<RRCustomTrackData>(File.ReadAllText(json));
        if (data.level_number != number || data.target_scene != $"Assets/RR/Scenes/Custom/{data.level_id}.unity" ||
            Path.GetFileName(data.level_id) != data.level_id)
            throw new InvalidDataException("Unsafe custom scene destination.");
        var extra = JsonUtility.FromJson<Extra>(File.ReadAllText(json));
        Validate(data, extra);
        Import();
        BuildScene(json, data, extra);
        var entries = EditorBuildSettings.scenes.Where(s =>
            !Enumerable.Range(19, 3).Any(n => s.path.StartsWith($"Assets/RR/Scenes/Custom/Level{n}_"))).ToList();
        foreach (int n in Enumerable.Range(19, 3))
        {
            string[] scenes = Directory.GetFiles("Assets/RR/Scenes/Custom", $"Level{n}_*.unity");
            if (scenes.Length != 1) throw new InvalidOperationException("Expected one scene for custom level " + n);
            var entry = new EditorBuildSettingsScene(scenes[0].Replace('\\', '/'), true);
            int before = entries.FindIndex(s =>
                Enumerable.Range(n + 1, 24 - n).Any(l => s.path.StartsWith($"Assets/RR/Scenes/Custom/Level{l}_")));
            if (before < 0) entries.Add(entry); else entries.Insert(before, entry);
        }
        EditorBuildSettings.scenes = entries.ToArray();
        AssetDatabase.SaveAssets();
    }

    private static void Validate(RRCustomTrackData d, Extra e)
    {
        if (d.terrain?.knots == null || d.terrain.knots.Length < 8)
            throw new InvalidDataException("A terrain profile with real relief is required.");
        float length = d.terrain.track_length_meters_approx;
        float previous = float.NegativeInfinity;
        foreach (var k in d.terrain.knots)
        {
            if (k.x <= previous) throw new InvalidDataException("Terrain knots must be strictly increasing in x.");
            previous = k.x;
            if (k.x < 0 || k.x > length) throw new InvalidDataException("A terrain knot lies outside the course.");
        }
        if (d.start.x < 4 || d.start.x >= d.finish.x || d.finish.x >= length - 6)
            throw new InvalidDataException("Spawn/finish must leave a safe start and run-out.");
        var spans = new List<(float a, float b, string name)>();
        foreach (var g in e.gaps ?? Array.Empty<RRRedCanyonCourse.Gap>())
            spans.Add((g.start, g.end, "gap"));
        if (e.bridge_to > e.bridge_from + 2) spans.Add((e.bridge_from, e.bridge_to, "bridge"));
        spans.Sort((a, b) => a.a.CompareTo(b.a));
        float last = 0;
        foreach (var s in spans)
        {
            if (s.a < 0 || s.b <= s.a || s.b > length - 4) throw new InvalidDataException("Invalid gap/bridge span.");
            if (s.a < last) throw new InvalidDataException("Gaps and bridges overlap.");
            last = s.b;
        }
    }

    private static void Import()
    {
        Directory.CreateDirectory(Root + "/Generated");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (string file in Directory.GetFiles(Root + "/Art", "*.png", SearchOption.AllDirectories))
        {
            string path = file.Replace('\\', '/');
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!imp) continue;
            bool bridge = path.EndsWith("old_wood_bridge.png") || path.EndsWith("natural_arch_bridge.png");
            if (imp.textureType == TextureImporterType.Sprite && imp.spritePixelsPerUnit == 100 &&
                imp.textureCompression == TextureImporterCompression.Uncompressed &&
                (!bridge || imp.isReadable)) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.isReadable = bridge;
            imp.wrapMode = path.Contains("soil_repeat") || path.Contains("surface_strip")
                ? TextureWrapMode.Mirror : TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
    }

    private static void BuildScene(string json, RRCustomTrackData d, Extra extra)
    {
        // Read the approved scene. Move only independent instances into a new
        // scene, then close the source without saving. No original asset is edited.
        var source = EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity", OpenSceneMode.Single);
        var p = UnityEngine.Object.FindAnyObjectByType<RRVehicleController>();
        var hud = UnityEngine.Object.FindAnyObjectByType<RRCameraAndHUD>();
        var controls = UnityEngine.Object.FindAnyObjectByType<RRMobileControls>();
        var coneTemplate = UnityEngine.Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None).First();
        coneTemplate.transform.SetParent(null, true);
        var rivals = UnityEngine.Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None)
            .OrderBy(x => x.name).ToArray();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        foreach (var root in new[] { p.transform.root.gameObject, hud.transform.root.gameObject,
                     controls.transform.root.gameObject, coneTemplate.gameObject })
            SceneManager.MoveGameObjectToScene(root, scene);
        foreach (var rival in rivals) SceneManager.MoveGameObjectToScene(rival.transform.root.gameObject, scene);
        EditorSceneManager.CloseScene(source, true);
        SceneManager.SetActiveScene(scene);
        foreach (Transform child in hud.transform.Cast<Transform>().ToArray())
            UnityEngine.Object.DestroyImmediate(child.gameObject);

        var track = new GameObject(d.display_name + " - new source geometry").AddComponent<RRCustomTrack>();
        track.design = AssetDatabase.LoadAssetAtPath<TextAsset>(json.Replace('\\', '/'));
        track.player = p;
        track.hud = hud;
        track.checkpointXs = d.checkpoints.Select(c => c.x).ToArray();
        var course = track.gameObject.AddComponent<RRRedCanyonCourse>();
        course.track = track;
        course.bridgeFrom = extra.bridge_from;
        course.bridgeTo = extra.bridge_to;
        course.gapFrom = extra.gap_from;
        course.gapTo = extra.gap_to;
        course.gaps = extra.gaps;
        course.stunts = extra.stunts;

        Func<float, float> height = x => RRCustomTrack.Evaluate(d.terrain.knots, x);
        p.transform.position += (Vector3)(new Vector2(d.start.x, height(d.start.x) + .65f) - p.body.position);
        p.levelBottom = d.terrain.knots.Min(k => k.y) - 30;
        p.waterVolumes = Array.Empty<RRWaterVolume>();
        p.startDelay = 4.5f;
        p.trackCampaignStunts = true;
        hud.levelIndex = d.level_number;
        hud.levelName = d.display_name;
        hud.levelGravity = 6;
        hud.followTarget = p.body.transform;
        hud.minimapLength = d.finish.x - d.start.x;
        hud.coinTotal = d.coins.Length;
        hud.missionType = "frontFlips";
        hud.missionLabel = "FRONT FLIPS";
        hud.boxMission = false;
        hud.music = hud.gameObject.AddComponent<AudioSource>();
        hud.music.clip = Audio("levelMusic.mp3");
        hud.music.loop = true;
        hud.music.volume = .65f;
        hud.pickupSound = hud.gameObject.AddComponent<AudioSource>();
        hud.pickupSound.clip = Audio("collectCoin.mp3");
        hud.pickupSound.playOnAwake = false;
        var camera = hud.GetComponent<Camera>();
        camera.backgroundColor = CameraColour(d.level_number);
        camera.transform.position = new Vector3(d.start.x, height(d.start.x) + .7f, -10);
        camera.orthographicSize = 5.2f;

        BuildTerrain(d, extra, height);
        BuildBridge(d, extra, height);
        BuildSky(camera, d.level_number);
        Flags(d.start.x - 2, height(d.start.x), "Original start flag");
        Flags(d.finish.x, height(d.finish.x), "Original arrival flag");
        for (int i = 0; i < d.checkpoints.Length; i++)
        {
            float x = d.checkpoints[i].x;
            var sensor = Sensor("Original checkpoint", x, height(x));
            var checkpoint = sensor.AddComponent<RRCheckpoint>();
            checkpoint.player = p;
            checkpoint.position = new Vector2(x, height(x) + .65f);
            checkpoint.angle = Mathf.Atan2(height(x + .2f) - height(x - .2f), .4f) * Mathf.Rad2Deg;
            var observer = sensor.AddComponent<RRRedCanyonGateObserver>();
            observer.course = course;
            observer.checkpoint = i;
            Native("Assets/RR/Art/FlashFrames/trafficSigns-0.png",
                new Vector2(x, height(x) + .74f), .52f, 12, "Original SAVE POINT sign");
        }
        var exit = Sensor("Original arrival trigger", d.finish.x, height(d.finish.x));
        var finish = exit.AddComponent<RRFinishTrigger>();
        finish.player = p;
        finish.hud = hud;
        exit.AddComponent<RRRedCanyonGateObserver>().course = course;
        foreach (var coin in d.coins)
        {
            var obj = new GameObject("Original coin");
            obj.transform.position = new Vector2(coin.x, height(coin.x) + coin.height_above_ground_m_proposed);
            obj.AddComponent<SpriteRenderer>().sortingOrder = 70;
            var col = obj.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = .30f;
            obj.AddComponent<RRCoin>().useAuthoredSize = true;
        }
        foreach (float x in extra.cones ?? Array.Empty<float>())
        {
            var clone = UnityEngine.Object.Instantiate(coneTemplate.gameObject);
            clone.name = "Original cone";
            var cone = clone.GetComponent<RRTrafficCone>();
            cone.player = p;
            cone.hud = hud;
            clone.transform.SetPositionAndRotation(new Vector3(x, height(x) + .16f, 0), Quaternion.identity);
        }
        UnityEngine.Object.DestroyImmediate(coneTemplate.gameObject);
        Dress(d, extra, height);
        var fx = p.GetComponent<RRVehicleEffects>();
        fx.asphaltDust = true;
        var m = fx.grass.main;
        m.startColor = new Color(.90f, .58f, .28f);
        m.startSize3D = false;
        m.startSize = new ParticleSystem.MinMaxCurve(.07f, .16f);
        var dustColors = fx.grass.colorOverLifetime;
        dustColors.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(0, 1) });
        dustColors.color = fade;
        string dustPath = Root + "/Generated/canyon-dust.mat";
        var dust = AssetDatabase.LoadAssetAtPath<Material>(dustPath);
        if (!dust)
        {
            dust = new Material(Shader.Find("Sprites/Default"));
            dust.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/FX/dust_puff_small.png");
            AssetDatabase.CreateAsset(dust, dustPath);
        }
        fx.grass.GetComponent<ParticleSystemRenderer>().sharedMaterial = dust;
        for (int i = 0; i < rivals.Length; i++)
        {
            var old = rivals[i];
            var r = old.gameObject.AddComponent<RRRedCanyonRival>();
            r.course = course;
            r.gridX = d.start.x + 2.6f + i * 2.15f;
            r.cruiseSpeed = 5.6f + i * .25f;
            r.rearWheel = old.rearWheel;
            r.frontWheel = old.frontWheel;
            // RRReplayGhost stores radii in Flash pixels; this isolated route
            // driver evaluates its new profile in Unity units.
            r.rearRadius = old.rearRadius / 100;
            r.frontRadius = old.frontRadius / 100;
            r.engineClip = old.engineClip;
            r.engineRadius = old.engineRadius;
            r.engineVolume = old.engineVolume;
            r.startDelay = p.startDelay + i * .15f;
            r.bodyWidthPixels = old.bodyWidthPixels;
            r.bodyHeightPixels = old.bodyHeightPixels;
            UnityEngine.Object.DestroyImmediate(old);
            r.name = "New canyon route rival " + (i + 1);
            foreach (var sr in r.GetComponentsInChildren<SpriteRenderer>()) sr.sortingOrder = 20 + i;
            r.transform.position = new Vector2(r.gridX, height(r.gridX) + .5f);
        }

        // Preserve each replacement scene's GUID. No duplicate Level19/20/21 scene.
        var oldPaths = Directory.GetFiles("Assets/RR/Scenes/Custom", $"Level{d.level_number}_*.unity")
            .Where(s => s.Replace('\\', '/') != d.target_scene).ToArray();
        if (oldPaths.Length > 1) throw new InvalidDataException("Ambiguous existing custom scene.");
        if (oldPaths.Length == 1 && !File.Exists(d.target_scene))
        {
            string error = AssetDatabase.MoveAsset(oldPaths[0].Replace('\\', '/'), d.target_scene);
            if (error != "") throw new IOException(error);
        }
        EditorSceneManager.SaveScene(scene, d.target_scene);
    }

    private static Color CameraColour(int level) => level switch
    {
        19 => new Color(.40f, .70f, .92f),
        20 => new Color(.26f, .53f, .82f),
        _ => new Color(.56f, .31f, .22f)
    };

    private static AudioClip Audio(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/" + file);

    private static GameObject Sensor(string name, float x, float y)
    {
        var go = new GameObject(name);
        go.transform.position = new Vector2(x, y + 3);
        var c = go.AddComponent<BoxCollider2D>();
        c.size = new Vector2(.7f, 22);
        c.isTrigger = true;
        return go;
    }

    private static SpriteRenderer Native(string path, Vector2 centre, float width, int order, string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite) throw new FileNotFoundException(path);
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.transform.position = centre;
        sr.transform.localScale = Vector3.one * width / sprite.bounds.size.x;
        return sr;
    }

    private static SpriteRenderer Art(string art, Vector2 centre, float width, int order) =>
        Native(Root + "/Art/" + art + ".png", centre, width, order, art);

    private static void Flags(float x, float ground, string name)
    {
        Native("Assets/RR/Art/Scenery/flagPole.png", new Vector2(x + .32f, ground + 1.28f), .09f, 10, name + " pole");
        Native("Assets/RR/Art/Scenery/checkeredFlag.png", new Vector2(x, ground + 2.20f), .64f, 11, name);
    }

    private static void Persist(UnityEngine.Object obj, string path)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (asset)
        {
            EditorUtility.CopySerialized(obj, asset);
            UnityEngine.Object.DestroyImmediate(obj);
            EditorUtility.SetDirty(asset);
        }
        else AssetDatabase.CreateAsset(obj, path);
    }

    private static Material Material(string name, string texture, Color tint)
    {
        string path = Root + "/Generated/" + name + ".mat";
        var m = new Material(Shader.Find("RR/TexturedTerrain"));
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
        m.SetColor("_BaseColor", tint);
        Persist(m, path);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    private static PhysicsMaterial2D GroundMaterial()
    {
        string path = Root + "/Generated/red-sand.physicsMaterial2D";
        if (!File.Exists(path))
            AssetDatabase.CreateAsset(new PhysicsMaterial2D("New canyon ground") { friction = .8f }, path);
        return AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
    }

    // ------------------------------------------------------------------
    // Terrain: the sampled top line is the collision surface. Gaps and the
    // bridge span are real holes in this mesh; the bridge supplies its own
    // drivable deck collider. The sampled road ends at each visible gap rim.
    // ------------------------------------------------------------------
    private static void BuildTerrain(RRCustomTrackData d, Extra e, Func<float, float> height)
    {
        float length = d.terrain.track_length_meters_approx;
        var surfaceMaterial = Material("sandy-road", Root + "/Art/Terrain/surface_strip.png", Color.white);
        string soil = Root + "/Art/Terrain/soil_repeat.png";
        Color earth = d.level_number switch
        {
            19 => new Color(1f, .94f, .81f),
            20 => new Color(.94f, .79f, .70f),
            _ => new Color(.86f, .63f, .57f)
        };
        var facies = new[] {
            Material(d.level_id + "-sand-cap", soil, earth),
            Material(d.level_id + "-eroded-sandstone", soil, earth * new Color(.79f, .69f, .63f, 1)),
            Material(d.level_id + "-iron-seam", soil, earth * new Color(.96f, .70f, .53f, 1)),
            Material(d.level_id + "-scree", soil, earth * new Color(.63f, .58f, .57f, 1))
        };
        var physics = GroundMaterial();
        var root = new GameObject("Terrain - ALL solid original road polygons");
        var ranges = new List<Vector2>();
        var excluded = new List<Vector2>();
        foreach (var gap in (e.gaps ?? Array.Empty<RRRedCanyonCourse.Gap>()).OrderBy(g => g.start))
            excluded.Add(new Vector2(gap.start, gap.end));
        if (e.bridge_to > e.bridge_from + 2) excluded.Add(new Vector2(e.bridge_from, e.bridge_to));
        excluded.Sort((a, b) => a.x.CompareTo(b.x));
        float previous = 0;
        foreach (var span in excluded)
        {
            if (span.x > previous + .05f) ranges.Add(new Vector2(previous, span.x));
            previous = span.y;
        }
        if (previous < length - .05f) ranges.Add(new Vector2(previous, length));

        int part = 0;
        foreach (var range in ranges)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((range.y - range.x) / .20f) + 1);
            var points = new Vector2[n];
            const int rows = 5;
            var vs = new Vector3[n * rows];
            var uv = new Vector2[vs.Length];
            var bands = facies.Select(_ => new List<int>((n - 1) * 6)).ToArray();
            var tex = facies[0].mainTexture;
            float width = range.y - range.x;
            float inset = Mathf.Min(width * .18f, 4.3f);
            bool hasBridge = e.bridge_to > e.bridge_from + 2;
            float startInset = hasBridge && range.x == e.bridge_to ? .65f : inset;
            float endInset = hasBridge && range.y == e.bridge_from ? .65f : inset;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float x = Mathf.Lerp(range.x, range.y, t);
                float y = height(x);
                points[i] = new Vector2(x, y);
                float wave = Mathf.Sin(x * .29f) * .4f + Mathf.Sin(x * .09f) * .55f;
                float depth = 7 + Mathf.Min(width * .14f, 10) + 2 * wave;
                float insetAtX = Mathf.Lerp(startInset, -endInset, t);
                float[] offsets = { 0, .10f, .57f, .82f, 1 };
                float[] depths = { 0, .8f + .22f * wave, depth * .42f, depth * .53f, depth };
                for (int row = 0; row < rows; row++)
                {
                    int v = i * rows + row;
                    float rockX = x + insetAtX * offsets[row];
                    float rockY = y - depths[row];
                    vs[v] = new Vector3(rockX, rockY);
                    uv[v] = new Vector2(rockX * 100 / tex.width, rockY * 100 / tex.height);
                    if (row == rows - 1 || i == n - 1) continue;
                    bands[row].AddRange(new[] { v, v + rows, v + 1, v + 1, v + rows, v + rows + 1 });
                }
            }
            var go = new GameObject("Continuous sampled road " + part);
            go.transform.SetParent(root.transform, false);
            var mesh = new Mesh { vertices = vs, uv = uv, subMeshCount = bands.Length };
            for (int band = 0; band < bands.Length; band++) mesh.SetTriangles(bands[band], band);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            string path = Root + "/Generated/" + d.level_id + "-" + part + ".asset";
            Persist(mesh, path);
            go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sortingOrder = 60;
            mr.sharedMaterials = facies;
            var edge = go.AddComponent<EdgeCollider2D>();
            edge.points = points;
            edge.sharedMaterial = physics;
            if (e.bridge_to > e.bridge_from + 2 && range.x == e.bridge_to)
            {
                edge.useAdjacentStartPoint = true;
                edge.adjacentStartPoint = new Vector2(range.x - .2f, height(range.x - .2f));
            }
            if (e.bridge_to > e.bridge_from + 2 && range.y == e.bridge_from)
            {
                edge.useAdjacentEndPoint = true;
                edge.adjacentEndPoint = new Vector2(range.y + .2f, height(range.y + .2f));
            }
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = n;
            lr.SetPositions(points.Select(v => (Vector3)v).ToArray());
            lr.widthMultiplier = .14f;
            lr.sortingOrder = 61;
            lr.sharedMaterial = surfaceMaterial;
            lr.textureMode = LineTextureMode.Tile;
            lr.textureScale = new Vector2(.5f, 1);

            part++;
        }

    }

    private static void BuildSky(Camera camera, int level)
    {
        Color skyTint = level == 21 ? new Color(.53f, .64f, .76f) : level == 19 ? new Color(1f, .98f, .90f) : Color.white;
        var sky = Art("Background/sky_blue_gradient", Vector2.zero, 30, -1000);
        sky.transform.SetParent(camera.transform, false);
        sky.transform.localPosition = new Vector3(0, 0, 8);
        sky.transform.localScale = new Vector3(50 / sky.sprite.bounds.size.x, 30 / sky.sprite.bounds.size.y, 1);
        sky.color = skyTint;
        if (level != 21)
        {
            var sun = Native("Assets/RR/Art/FlashFrames/sun-0.png", Vector2.zero, 2.15f, -920, "Flash desert sun");
            sun.transform.SetParent(camera.transform, false);
            sun.transform.localPosition = new Vector3(level == 19 ? -5.8f : 5.3f, 3.6f, 8);
            sun.color = level == 19 ? new Color(1, .92f, .73f, .8f) : new Color(1, .76f, .57f, .68f);
            var birds = new GameObject("Flash canyon swallows").AddComponent<RRBirdFlock>();
            birds.followCamera = camera.transform;
            birds.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RR/Art/FlashFrames/birds.png");
            birds.start = new Vector2(-360, -70);
            birds.target = new Vector2(1070, -195);
            birds.speed = level == 19 ? 82 : 112;
            birds.quantity = level == 19 ? 6 : 4;
        }
        else
        {
            var rain = new GameObject("Ravine rain").AddComponent<RRStageRain>();
            rain.view = camera;
            rain.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RR/Art/FlashFrames/rainSmall.png");
            rain.frameWidth = 2;
            rain.frameHeight = 32;
            rain.frameCount = 3;
            rain.quantity = 90;
            rain.sortingOrder = 85;
            rain.width = 850;
            rain.height = 440;
            rain.delay = .022f;
            rain.duration = .8f;
            rain.minSpeed = new Vector2(-190, 370);
            rain.maxSpeed = new Vector2(-120, 540);
            var rainBed = new GameObject("Original desert rain ambience").AddComponent<RRLevelAmbience>();
            rainBed.source = rainBed.gameObject.AddComponent<AudioSource>();
            rainBed.source.playOnAwake = false;
            rainBed.source.volume = .13f;
            rainBed.clips = new[] { Audio("rain.mp3") };
            var storm = new GameObject("Distant canyon thunder").AddComponent<RRLevelAmbience>();
            storm.source = storm.gameObject.AddComponent<AudioSource>();
            storm.source.playOnAwake = false;
            storm.source.volume = .23f;
            storm.clips = Enumerable.Range(1, 4).Select(i => Audio("thunder" + i + ".mp3")).ToArray();
            storm.minimumDelay = 10;
            storm.randomDelay = 11;
        }
        Color tint = level == 19 ? new Color(1f, .94f, .82f)
            : level == 21 ? new Color(.72f, .68f, .64f) : new Color(1f, .90f, .82f);
        foreach (var spec in new[]
                 {
                     ("mesa_far_ridge", .05f, -1.6f, level == 21 ? 26f : 22f, -90),
                     ("mesa_mid_central", .12f, -2.8f, level == 20 ? 26f : 19f, -80),
                     ("mesa_near_left", .24f, -3.9f, level == 19 ? 16f : 23f, -70)
                 })
        {
            var layer = new GameObject("Mesa parallax " + spec.Item1).AddComponent<RRRedCanyonLayer>();
            layer.view = camera;
            layer.art = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Background/" + spec.Item1 + ".png");
            layer.skirt = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Background/" + spec.Item1 + "_skirt.png");
            layer.parallax = spec.Item2;
            layer.bottom = spec.Item3;
            layer.width = spec.Item4;
            layer.tileOverlap = .45f;
            layer.order = spec.Item5;
            layer.tint = tint;
        }
    }

    // ------------------------------------------------------------------
    // Decoration: deterministic spacing, grounded contact, no props inside the
    // racing line's launch/landing corridors, bridge spans or gap mouths.
    // ------------------------------------------------------------------
    private static void Dress(RRCustomTrackData d, Extra e, Func<float, float> height)
    {
        var gaps = e.gaps ?? Array.Empty<RRRedCanyonCourse.Gap>();
        var stunts = e.stunts ?? Array.Empty<RRRedCanyonCourse.StuntArea>();
        float length = d.terrain.track_length_meters_approx;
        bool BridgeNear(float x, float pad) => e.bridge_to > e.bridge_from + 2 &&
            x > e.bridge_from - pad && x < e.bridge_to + pad;
        bool GapNear(float x, float pad) => gaps.Any(g => x > g.start - pad && x < g.end + pad);
        bool StuntNear(float x, float pad) => stunts.Any(s => x > s.launch_x - pad && x < s.landing_end + pad);
        bool Supported(float x, float width) =>
            !GapNear(x, width * .5f + .1f) && !BridgeNear(x, width * .5f + .1f) &&
            Mathf.Abs(height(x + width * .5f) - height(x - width * .5f)) < width * .8f;
        bool Reserved(float x, float pad)
        {
            if (x < d.start.x + 13 || x > d.finish.x - 7) return true;
            if (d.checkpoints.Any(c => Mathf.Abs(x - c.x) < 3)) return true;
            return GapNear(x, pad) || BridgeNear(x, pad + .5f);
        }

        var footprints = new List<Vector2>();
        void Place(string art, float x, float width, int order, float sink)
        {
            float half = width * .5f;
            if (!Supported(x, width) ||
                footprints.Any(span => x - half < span.y + .16f && x + half > span.x - .16f)) return;
            footprints.Add(new Vector2(x - half, x + half));
            Prop(art, x, width, order, height, sink);
        }

        Place("Rocks/rocks_small", d.start.x - 4.5f, .72f, 13, .05f);
        string[] ground = { "cactus_short", "barrel_cactus_small", "desert_grass_gold", "prickly_pear",
            "tumbleweed_small", "desert_grass_spike", "barrel_cactus_big", "cactus_tall" };
        string[] rocks = { "rocks_small", "rocks_medium", "rocks_tiny", "rocks_large" };
        int index = 0;
        for (float x = 16; x < length - 5; x += 8.2f, index++)
        {
            if (Reserved(x, 2.5f)) continue;
            float jitter = ((index * 37) % 23) / 23f * 2.4f - 1.2f;
            float px = x + jitter;
            if (Reserved(px, 2.5f) || !Supported(px, 1.3f)) continue;
            bool stuntCorridor = StuntNear(px, 3f);
            if (index % 5 == 0)
            {
                // Rock cluster, small enough to sit behind a wheel.
                float width = .55f + ((index * 17) % 7) / 7f * .45f;
                Place("Rocks/" + rocks[index % rocks.Length], px, width, 13, .055f);
                if (index % 10 == 0 && !stuntCorridor && !Reserved(px + 1.6f, 2.5f) &&
                    Supported(px + 1.6f, 1f))
                    Place("Rocks/rocks_large", px + 1.6f, 1.0f, 13, .065f);
            }
            else if (index % 7 == 0 && !stuntCorridor)
            {
                Place("Props/" + Warning(index), px, .55f + (index % 3) * .08f, 14, .02f);
            }
            else
            {
                string art = ground[(index * 3) % ground.Length];
                float width = art == "cactus_tall" ? .95f + (index % 4) * .12f
                    : art == "cactus_short" ? .62f + (index % 3) * .08f
                    : .45f + (index % 5) * .05f;
                if (stuntCorridor) width = Mathf.Min(width, .55f);
                Place("Vegetation/" + art, px, width, 12, .03f);
            }
        }

        // Warning signs before each major launch, set back from the lip.
        foreach (var st in stunts)
        {
            float x = st.launch_x - 6.5f;
            if (x < d.start.x + 10 || !Supported(x, .62f)) continue;
            Place("Props/" + Warning((int)x), x, .62f, 14, .02f);
        }

        // A few deep canyon walls behind the action, bases buried so nothing floats.
        float[] walls = d.level_number == 19 ? new[] { 42f, 124f, 196f, 284f, 336f }
            : d.level_number == 20 ? new[] { 69f, 158f, 210f, 271f, 350f, 438f }
            : new[] { 60f, 107f, 177f, 207f, 230f, 278f, 372f, 407f, 459f };
        foreach (float x in walls)
        {
            if (x >= length - 4 || !Supported(x, 2.3f)) continue;
            string art = ((int)x % 3) switch
            {
                0 => "Canyon/cliff_pillar_wide",
                1 => "Canyon/cliff_pillar_medium",
                _ => "Canyon/cliff_block_tall"
            };
            Place(art, x, 2.3f, 8, 1.1f);
        }
        float hoodooX = d.level_number == 19 ? 145 : d.level_number == 20 ? 162 : 110;
        if (Supported(hoodooX, 1.45f))
            Place("Canyon/balanced_hoodoo", hoodooX, 1.45f, 9, .55f);
        if (d.level_number == 21 && Supported(376, 4))
            Place("Canyon/natural_arch_bridge", 376, 4, 7, .24f);

        float treeX = d.level_number == 19 ? 152 : d.level_number == 20 ? 272 : 406;
        if (Supported(treeX, 1.8f))
            Place("Vegetation/dry_tree_large", treeX, 1.8f, 11, .12f);

        // Broken bridge/sign props at the safe outer edges of two gaps, so the
        // drop reads as a real cliff rather than an invisible cut.
        var gapList = gaps.OrderBy(g => g.start).ToArray();
        for (int i = 0; i < gapList.Length; i++)
        {
            float x = i % 2 == 0 ? gapList[i].start - 1.6f : gapList[i].end + 1.6f;
            if (x < 2 || x > length - 2 || !Supported(x, .72f)) continue;
            Place("Rocks/rocks_medium", x, .72f, 13, .05f);
        }
    }

    private static string Warning(int seed) => (seed & 3) switch
    {
        0 => "cracked_warning_sign",
        1 => "rockfall_warning_sign",
        2 => "broken_sign_split",
        _ => "broken_sign_double"
    };

    private static void Prop(string art, float x, float width, int order, Func<float, float> height, float sink)
    {
        var sr = Art(art, new Vector2(x, 0), width, order);
        float half = width * .45f;
        float left = height(x - half), right = height(x + half);
        bool lowGroundCover = art.StartsWith("Rocks/") || art.StartsWith("Vegetation/desert_grass");
        float angle = lowGroundCover ? Mathf.Clamp(Mathf.Atan2(right - left, 2 * half) * Mathf.Rad2Deg, -25, 25) : 0;
        sr.transform.rotation = Quaternion.Euler(0, 0, angle);
        Bounds bounds = sr.sprite.bounds;
        Vector3 foot = sr.transform.TransformVector(new Vector3(bounds.center.x, bounds.min.y));
        float rise = half * Mathf.Tan(angle * Mathf.Deg2Rad);
        float ground = Mathf.Min(height(x), Mathf.Min(left + rise, right - rise));
        sr.transform.position = new Vector3(x, ground - sink) - foot;
    }

    // ------------------------------------------------------------------
    // Bridge: a real deck. The texture's plank row is aligned to the sampled
    // road height, and an EdgeCollider2D supplies the drivable surface. The
    // art draws behind the terrain, so its abutments disappear into the banks
    // instead of hanging over the void.
    // ------------------------------------------------------------------
    private static void BuildBridge(RRCustomTrackData d, Extra e, Func<float, float> height)
    {
        if (e.bridge_to <= e.bridge_from + 2) return;
        const string texturePath = "Assets/RR/EnvironmentPacks/ThunderRidge/Art/bridge_fascia.png";
        float start = e.bridge_from, end = e.bridge_to;
        int repeats = Mathf.Max(1, Mathf.RoundToInt((end - start) / 2f));
        int columns = Mathf.CeilToInt((end - start) / .12f) + 1;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();

        void Quad(Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft, Vector2 bottomRight,
            float u0, float u1, float v0, float v1)
        {
            int i = vertices.Count;
            vertices.Add(topLeft);
            vertices.Add(topRight);
            vertices.Add(bottomLeft);
            vertices.Add(bottomRight);
            uv.Add(new Vector2(u0, v1));
            uv.Add(new Vector2(u1, v1));
            uv.Add(new Vector2(u0, v0));
            uv.Add(new Vector2(u1, v0));
            triangles.AddRange(new[] { i, i+1, i+2, i+2, i+1, i+3 });
        }

        void Timber(Vector2 a, Vector2 b, float halfWidth)
        {
            Vector2 offset = Vector2.Perpendicular((b - a).normalized) * halfWidth;
            Quad(a + offset, b + offset, a - offset, b - offset, .19f, .31f, .08f, .31f);
        }
        void Brace(float bank, float direction)
        {
            var outer = new Vector2(bank + direction * 1.65f, height(bank + direction * 1.65f) - .25f);
            var inner = new Vector2(bank - direction * 1.1f, height(bank) - 1.65f);
            Timber(outer, inner, .10f);
        }
        Brace(start, 1);
        Brace(end, -1);

        // A lower stringer and short diagonal ties give the long span depth.
        const int panels = 12;
        Vector2 Stringer(int i)
        {
            float t = i / (float)panels;
            float x = Mathf.Lerp(start, end, t);
            return new Vector2(x, height(x) - .28f - .52f * Mathf.Sin(Mathf.PI * t));
        }
        for (int i = 0; i < panels; i++)
        {
            Vector2 left = Stringer(i), right = Stringer(i + 1);
            Timber(left, right, .065f);
            Vector2 lower = i < panels / 2 ? left : right;
            float upperX = i < panels / 2 ? right.x : left.x;
            Timber(lower, new Vector2(upperX, height(upperX) - .20f), .037f);
        }

        // Tile at plank scale. Align the upper tread directly to the collision curve.
        for (int i = 0; i < columns - 1; i++)
        {
            float t0 = i / (columns - 1f), t1 = (i + 1) / (columns - 1f);
            float x0 = Mathf.Lerp(start, end, t0), x1 = Mathf.Lerp(start, end, t1);
            var left = new Vector2(x0, height(x0) + .015f);
            var right = new Vector2(x1, height(x1) + .015f);
            Quad(left, right, left + Vector2.down * .23f, right + Vector2.down * .23f,
                t0 * repeats, t1 * repeats, 0, 1);
        }
        var mesh = new Mesh { vertices = vertices.ToArray(), uv = uv.ToArray(), triangles = triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Root + "/Generated/" + d.level_id + "-bridge.asset";
        Persist(mesh, path);
        var go = new GameObject("Timber deck and bank braces");
        go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Material(d.level_id + "-bridge", texturePath, new Color(1, .93f, .83f));
        renderer.sortingOrder = 15;
        var collider = go.AddComponent<EdgeCollider2D>();
        var deck = new Vector2[Mathf.CeilToInt((e.bridge_to - e.bridge_from) / .2f) + 1];
        for (int i = 0; i < deck.Length; i++)
        {
            float x = Mathf.Lerp(e.bridge_from, e.bridge_to, i / (deck.Length - 1f));
            deck[i] = new Vector2(x, height(x));
        }
        collider.points = deck;
        collider.useAdjacentStartPoint = collider.useAdjacentEndPoint = true;
        collider.adjacentStartPoint = new Vector2(e.bridge_from - .2f, height(e.bridge_from - .2f));
        collider.adjacentEndPoint = new Vector2(e.bridge_to + .2f, height(e.bridge_to + .2f));
        collider.sharedMaterial = GroundMaterial();
    }

}
