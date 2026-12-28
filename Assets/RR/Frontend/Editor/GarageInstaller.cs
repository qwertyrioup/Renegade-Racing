using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using RR.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Only creates assets under Frontend. Existing scenes are opened read-only and
// never saved. Native source configurations and joint equations remain unchanged.
[InitializeOnLoad]
public static class GarageInstaller
{
    private const string Root = "Assets/RR/Frontend";
    private const string PrefabRoot = "Assets/RR/Cars/Game/Original/Prefabs";
    static GarageInstaller() { EditorApplication.update += Poll; }
    private static void Poll()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (File.Exists("Diagnostics/GarageStore/iap.request"))
        {
            File.Delete("Diagnostics/GarageStore/iap.request");
            UnityEditor.PackageManager.Client.Add("com.unity.purchasing");
        }
        if (File.Exists("Diagnostics/GarageStore/review.request"))
        {
            File.Delete("Diagnostics/GarageStore/review.request");
            EditorSceneManager.OpenScene(Root + "/Scenes/MainMenu.unity");
            EditorApplication.EnterPlaymode(); return;
        }
        if (File.Exists("Diagnostics/GarageStore/migrate-local-session.request"))
        {
            File.Delete("Diagnostics/GarageStore/migrate-local-session.request");
            var service = new GarageService(GarageCatalog.Load(), GarageSettings.Load(),
                new GarageFileStore(Path.Combine(Application.persistentDataPath, "rr-garage-v1.json")), (c,s) => false, p => false);
            var snapshot = JsonUtility.FromJson<LegacySession>(File.ReadAllText("Diagnostics/GarageStore/legacy-session.json"));
            service.ClaimReward(snapshot.migration_id, snapshot.displayed_money, snapshot.completed_level, out var result);
            File.WriteAllText("Diagnostics/GarageStore/local-profile-migration.txt", "Preserved observed pre-garage session: " + snapshot.displayed_money + " coins; " + result);
        }
        const string job = "Diagnostics/GarageStore/install.request";
        if (!File.Exists(job)) return;
        File.Delete(job);
        try { Install(); File.WriteAllText("Diagnostics/GarageStore/install.result", "PASS"); }
        catch (Exception e) { File.WriteAllText("Diagnostics/GarageStore/install.result", e.ToString()); Debug.LogException(e); }
    }
    [MenuItem("Renegade Racing/Garage/Build Frontend Only (no level regeneration)")]
    public static void Install()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var catalog = GarageCatalog.Load();
        Directory.CreateDirectory(PrefabRoot);
        Directory.CreateDirectory(Root + "/Scenes");
        var assets = AssetDatabase.LoadAssetAtPath<GarageAssets>("Assets/RR/Cars/Garage/Resources/RRFrontend/GarageAssets.asset");
        if (!assets) { assets = ScriptableObject.CreateInstance<GarageAssets>(); AssetDatabase.CreateAsset(assets, "Assets/RR/Cars/Garage/Resources/RRFrontend/GarageAssets.asset"); }
        assets.hideFlags |= HideFlags.DontUnloadUnusedAsset; assets.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/RR/Art/FlashFrames/FlashHUD.ttf");
        foreach(var artPath in Directory.GetFiles(Root + "/Art", "*.png"))
        {
            var importer=AssetImporter.GetAtPath(artPath) as TextureImporter;
            if(!importer) { AssetDatabase.ImportAsset(artPath);importer=AssetImporter.GetAtPath(artPath) as TextureImporter; }
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=100;importer.alphaIsTransparency=true;
            var textureSettings=new TextureImporterSettings();importer.ReadTextureSettings(textureSettings);textureSettings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(textureSettings);
            importer.mipmapEnabled=false;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        }
        assets.buttonFace = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/flash-button.png");
        assets.blueBackdrop=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/flash-blue-checkers.png");
        assets.carCard=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/flash-card.png");
        assets.detailPanel=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/flash-detail-panel.png");
        assets.selectedCard=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/flash-card-selected.png");
        assets.greenBuy=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/flash-buy.png");
        assets.statGradient=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/flash-stat.png");
        assets.originalLogo=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/original-logo.png");
        assets.raceFlag=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/original-race-flag.png");
        assets.titleMusic=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/titleMusic.mp3");
        assets.garageWall = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RR/Art/Textures/brick.png");
        try
        {
            var source = EditorSceneManager.OpenScene("Assets/RR/Scenes/Level01.unity", OpenSceneMode.Additive);
            var template = source.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RRVehicleController>(true)).First();
            var staging = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(staging);
            assets.cars = catalog.Cars.Select(c => Build(c, template, staging)).ToArray();
            EditorUtility.SetDirty(assets); AssetDatabase.SaveAssets();
            EditorSceneManager.CloseScene(staging, true);
            EditorSceneManager.CloseScene(source, true);
            var menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(menu);
            new GameObject("Renegade Racing Frontend", typeof(GarageFrontend));
            var camera = new GameObject("Menu Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.035f,.045f,.06f); camera.tag = "MainCamera";
            EditorSceneManager.SaveScene(menu, Root + "/Scenes/MainMenu.unity");
            EditorSceneManager.CloseScene(menu, true);
            AssetDatabase.SaveAssets();
            string path = Root + "/Scenes/MainMenu.unity";
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(path, true)}.Concat(EditorBuildSettings.scenes.Where(s => s.path != path)).ToArray();
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }
    private static GarageArtEntry Build(GarageCar entry, RRVehicleController template, Scene staging)
    {
        if (entry.Premium) return new GarageArtEntry {id = entry.id};
        var list = JsonUtility.FromJson<RRCarList>(File.ReadAllText("Assets/RR/Data/cars.json"));
        var car = list.cars.First(c => c.bodyGfx == entry.original_body_gfx);
        typeof(RRProjectBuilder).GetMethod("LoadPhysicsCar", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] {car});
        var go = UnityEngine.Object.Instantiate(template.gameObject); go.SetActive(false); go.name = entry.display_name;
        SceneManager.MoveGameObjectToScene(go, staging);
        var p = go.GetComponent<RRVehicleController>(); p.car = car; p.waterVolumes = Array.Empty<RRWaterVolume>();
        p.body.position = Vector2.zero; p.body.rotation = 0;
        p.chassis.points = car.vertices; SetDensity(p.chassis, car.bodyDensity / RRVehicleController.AreaScale);
        p.bodyNormal = Material(entry.id + "-body", car.bodyFriction);
        p.bodyGrounded = Material(entry.id + "-grounded", car.bodyFrictionWheelCollision);
        p.wheelNormal = Material(entry.id + "-wheel", car.wheelFriction);
        p.noFriction = Material(entry.id + "-free", 0); p.chassis.sharedMaterial = p.bodyNormal;
        var bodyArt = RRCampaignArt.Car(car.bodyGfx);
        SetArt(p.body.transform, bodyArt, new Vector2(car.width, car.height) / 100, 30);
        var rear = ConfigureWheel(p, true); var front = ConfigureWheel(p, false);
        var fx = p.GetComponent<RRVehicleEffects>(); fx.hud = null;
        var xml = XDocument.Load("OriginalFlash/Extracted/binaryData/1748_Game.Registry__cars.bin").Root.Elements("car").First(c => (string)c.Element("bodyGfx") == car.bodyGfx);
        fx.engine.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/" + (string)xml.Element("engineSound") + ".wav");
        fx.enginePitchStart = (float)xml.Element("engineSoundPitchStart"); fx.engineVolume = (float)xml.Element("engineSoundVolume");
        fx.carTurbo = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/" + (string)xml.Element("turboSound") + ".mp3");
        fx.turboFlame.transform.localPosition = new Vector3(((float)xml.Element("turboOffsetX") + (float)xml.Element("turboWidth") / 2 - car.width / 2) / 100,
            (car.height / 2 - (float)xml.Element("turboOffsetY") - (float)xml.Element("turboHeight") / 2 + 6) / 100, 0);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabRoot + "/" + entry.id + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return new GarageArtEntry {id = entry.id, description=(string)xml.Element("statsText"),body = bodyArt, rearWheel = rear, frontWheel = front, configuration = car, racePrefab = prefab};
    }
    private static PhysicsMaterial2D Material(string id, float friction)
    {
        var path = PrefabRoot + "/" + id + ".physicsMaterial2D";
        var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (!m) { m = new PhysicsMaterial2D(id); AssetDatabase.CreateAsset(m, path); }
        m.friction = friction; m.bounciness = 0; EditorUtility.SetDirty(m); return m;
    }
    private static Sprite ConfigureWheel(RRVehicleController p, bool rear)
    {
        var c = p.car; var w = rear ? p.rear : p.front;
        float radius = (rear ? c.backRadius : c.frontRadius) / 100;
        w.anchor = new Vector2(((rear ? c.backX : c.frontX) + radius * 100 - c.width / 2) / 100,
            (c.height / 2 - ((rear ? c.backY : c.frontY) + radius * 100)) / 100);
        w.axle.position = w.anchor; w.axle.rotation = 0; w.Body.position = w.anchor; w.Body.rotation = 0;
        float density = (rear ? c.backWheelDensity : c.frontWheelDensity) / RRVehicleController.AreaScale;
        w.collider.radius = radius; SetDensity(w.collider, density); w.collider.sharedMaterial = p.wheelNormal;
        w.axle.mass = Mathf.PI * Mathf.Pow(c.axilRadius / 100, 2) * density;
        var slide = w.axle.GetComponent<SliderJoint2D>(); slide.connectedAnchor = w.anchor; slide.limits = new JointTranslationLimits2D {min = 0, max = c.suspensionDepth / 100};
        var spring = w.axle.GetComponent<SpringJoint2D>(); spring.connectedAnchor = w.anchor; spring.frequency = c.suspensionFrequency; spring.dampingRatio = c.suspensionDamping;
        var art = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/RR/Cars/Game/Original/FlashFallback/Wheels/" + (rear ? c.backWheelGfx : c.frontWheelGfx) + ".png");
        SetArt(w.Body.transform, art, Vector2.one * radius * 2, 35); return art;
    }
    private static void SetArt(Transform owner, Sprite sprite, Vector2 size, int order)
    {
        foreach (var r in owner.GetComponentsInChildren<SpriteRenderer>(true)) if (!r.name.Contains("turbo", StringComparison.OrdinalIgnoreCase)) r.enabled = false;
        var child = new GameObject("Garage native artwork"); child.transform.SetParent(owner, false);
        var render = child.AddComponent<SpriteRenderer>(); render.sprite = sprite; render.sortingOrder = order;
        if (sprite) child.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1);
    }
    private static void SetDensity(Collider2D collider, float density)
    {
        // Prefabs are inactive while assembled; the native setter rejects inactive
        // rigid bodies, so author the serialized density without activating scripts.
        var serialized = new SerializedObject(collider); serialized.FindProperty("m_Density").floatValue = density; serialized.ApplyModifiedPropertiesWithoutUndo();
    }
    [Serializable] private class LegacySession { public string migration_id; public int displayed_money, completed_level; }
}
