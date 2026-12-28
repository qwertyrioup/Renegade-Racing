using System.Collections;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class CampaignAcceptanceTests
{
    private static readonly int[] MenuByXmlIndex = { 0, 1, 2, 7, 8, 11, 14, 6, 12, 16, 3, 9, 15, 4, 13, 17, 5, 10, 18 };
    public static int[] Levels = Enumerable.Range(2, 17).ToArray();
    public static int[] BreakableLevels = { 3, 6, 8 };

    private static XElement Original(int level)
    {
        int index = System.Array.IndexOf(MenuByXmlIndex, level);
        string root = Path.Combine(Application.dataPath, "../OriginalFlash/Extracted/binaryData");
        return XDocument.Load(Directory.GetFiles(root, $"*_Game.Registry__level_{index}.bin").Single()).Root;
    }

    [UnityTest]
    public IEnumerator PerfectLandingUsesOriginalSoundAfterActualContact()
    {
        yield return SceneManager.LoadSceneAsync("Level06");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        yield return new WaitUntil(() => player.RaceStarted);
        var effects = player.GetComponent<RRVehicleEffects>();
        RRMobileControls.Accelerate = RRMobileControls.Brake = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
        RRMobileControls.ConsumeJump();
        // A flat, non-rotating drop isolates the source's >=1.5s air-time and
        // 0.07-radian landing-angle conditions. Contact still runs through physics.
        player.body.freezeRotation = true;
        foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
        {
            body.position += Vector2.up * 9;
            body.linearVelocity = Vector2.right * 2;
            body.angularVelocity = 0;
        }
        for (int i = 0; i < 240 && effects.StuntCuesPlayed == 0; i++) yield return new WaitForFixedUpdate();
        Assert.That(effects.StuntCuesPlayed, Is.GreaterThan(0), $"Actual landing did not produce its source audio cue. Pose {player.body.position}, velocity {player.body.linearVelocity}, angle {player.body.rotation}, grounded {player.Grounded}.");
        Assert.That(effects.LastStuntCue.name, Is.EqualTo("perfect"));
        Assert.That(effects.combo, Is.Not.Null);
        player.body.freezeRotation = false;
    }

    [UnityTest]
    public IEnumerator SourceDataLaunchAndCoinContact([ValueSource(nameof(Levels))] int level)
    {
        yield return SceneManager.LoadSceneAsync($"Level{level:00}");
        var source = Original(level);
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var hud = Camera.main.GetComponent<RRCameraAndHUD>();
        Assert.That(hud.levelName, Is.EqualTo((string)source.Attribute("title")));
        foreach (var shader in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
            .SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.shader).Distinct())
        {
            Assert.That(shader.isSupported, Is.True, shader.name + " must render on the active graphics device.");
#if UNITY_EDITOR
            Assert.That(UnityEditor.ShaderUtil.ShaderHasError(shader), Is.False, shader.name + " shader compiler errors");
#endif
        }
        foreach (var layer in Object.FindObjectsByType<RRParallaxLayer>(FindObjectsSortMode.None))
        {
            Assert.That(layer.art, Is.Not.Null, layer.name + " saved background sprite");
            if (layer.name.EndsWith("caveTexture"))
            {
                Assert.That(layer.repeatX && layer.repeatY, Is.True);
                Assert.That(layer.tint.r, Is.EqualTo(0x77 / 255f).Within(.001f));
                Assert.That(layer.GetComponentsInChildren<SpriteRenderer>().Length, Is.EqualTo(25));
            }
        }
        var terrain = GameObject.Find("Terrain - ALL solid original road polygons");
        var lava = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
            .Where(m => m.name == "Original lava color gradient").OrderBy(m => m.transform.position.x).ToArray();
        var sourceLava = source.Element("sprites").Elements("water")
            .Where(w => (string)w.Attribute("colorTop") == "0xffff0000")
            .OrderBy(w => (float)w.Attribute("x")).ToArray();
        Assert.That(lava.Length, Is.EqualTo(sourceLava.Length), "Every original lava pool must render.");
        for (int i = 0; i < lava.Length; i++)
        {
            var mesh = lava[i].sharedMesh;
            Assert.That(mesh, Is.Not.Null, "Saved lava mesh");
            Assert.That(mesh.colors[0], Is.EqualTo((Color)new Color32(255, 0, 0, 255)));
            Assert.That(mesh.colors[2], Is.EqualTo((Color)new Color32(255, 127, 0, 221)));
            Assert.That(mesh.vertices[2].y, Is.EqualTo(-.48f).Within(.001f));
            Assert.That(lava[i].GetComponent<MeshRenderer>().sharedMaterial.shader.name, Is.EqualTo("RR/CaveLavaVertexColors"));
        }
        int roads = source.Element("objects").Elements("vectorTerrain").Count(e =>
            (string)e.Attribute("layer") is "terrainForeground" or "waterForeground");
        var colliders = terrain.GetComponentsInChildren<PolygonCollider2D>();
        Assert.That(colliders.Length, Is.EqualTo(roads));
        var sourceRoads = source.Element("objects").Elements("vectorTerrain").Where(e =>
            (string)e.Attribute("layer") is "terrainForeground" or "waterForeground").ToArray();
        float originY = (float)source.Element("objects").Element("playerCar").Attribute("y");
        for (int road = 0; road < sourceRoads.Length; road++)
        {
            var originalPoints = new[] { sourceRoads[road] }.Concat(sourceRoads[road].Elements("node"))
                .Select(p => new Vector2((float)p.Attribute("x"), originY - (float)p.Attribute("y")) / 100).ToList();
            if (originalPoints[0] == originalPoints[^1]) originalPoints.RemoveAt(originalPoints.Count - 1);
            Assert.That(colliders[road].points.Length, Is.EqualTo(originalPoints.Count), colliders[road].name);
            for (int point = 0; point < originalPoints.Count; point++)
                Assert.That(Vector2.Distance(colliders[road].points[point], originalPoints[point]), Is.LessThan(.001f), colliders[road].name + " XML vertex " + point);
        }
        foreach (var collider in colliders)
        {
            Assert.That(collider.shapeCount, Is.GreaterThan(0), collider.name);
            Assert.That(collider.GetComponent<MeshFilter>(), Is.Not.Null, collider.name);
            var mesh = collider.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh, Is.Not.Null, collider.name + " saved mesh reference");
            double polygonArea = 0, meshArea = 0;
            var points = collider.points;
            for (int i = 0; i < points.Length; i++)
            {
                var a = points[i]; var b = points[(i + 1) % points.Length];
                polygonArea += (double)a.x * b.y - (double)b.x * a.y;
            }
            var vertices = mesh.vertices; var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
                meshArea += System.Math.Abs(((double)b.x - a.x) * (c.y - a.y) - ((double)c.x - a.x) * (b.y - a.y));
            }
            Assert.That(meshArea, Is.EqualTo(System.Math.Abs(polygonArea)).Within(System.Math.Max(.01, System.Math.Abs(polygonArea) * .0001)), collider.name + " visible road fill");
        }
        Assert.That(Object.FindObjectsByType<RRCheckpoint>(FindObjectsSortMode.None).Length,
            Is.EqualTo(source.Element("box2dShapes").Elements("forceShape").Count(e => (string)e.Attribute("userData") == "checkpoint")));
        Assert.That(Object.FindObjectsByType<RRFinishTrigger>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        var rivals = Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None);
        Assert.That(rivals.Length, Is.EqualTo(source.Element("sprites").Elements().Count(e => (string)e.Attribute("className") == "aiCar")));
        foreach (var rival in rivals)
        {
            Assert.That(new[] { rival.recording, rival.recording2, rival.recording3 }, Has.All.Not.Null);
            Assert.That(rival.engineClip, Is.Not.Null, rival.name);
            Assert.That(rival.turboClip, Is.Not.Null, rival.name);
        }
        var coins = Object.FindObjectsByType<RRCoin>(FindObjectsSortMode.None);
        Assert.That(coins.Length, Is.EqualTo(source.Element("objects").Elements("coin").Count()));
        Assert.That(coins[0].GetComponent<SpriteRenderer>().bounds.size.x, Is.EqualTo(.24f).Within(.002f));
        var bodyArt = player.body.GetComponent<SpriteRenderer>();
        if (!bodyArt.enabled) bodyArt = player.GetComponentsInChildren<SpriteRenderer>()
            .First(e => e.enabled && e.name == "Enhanced body artwork");
        Assert.That(bodyArt.bounds.size.x, Is.EqualTo(player.car.width / 100).Within(.02f),
            "Enhanced car import scale must preserve the original physical/art width.");
        if (level >= 5)
        {
            Assert.That(hud.missionType, Is.EqualTo((string)source.Attribute("missionTwoTaskType")));
            Assert.That(Object.FindObjectsByType<RRCampaignProp>(FindObjectsSortMode.None).Length,
                Is.EqualTo(source.Element("objects").Elements().Count(e => e.Name.LocalName is "snowMan" or "glass128x16" or "people" or "trafficLight")));
            Assert.That(Object.FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None).Length,
                Is.EqualTo(source.Element("objects").Elements("trafficCone").Count()));
            foreach (var prop in Object.FindObjectsByType<RRCampaignProp>(FindObjectsSortMode.None))
            {
                Assert.That(prop.art.sprite, Is.Not.Null, prop.name);
                Assert.That(prop.sound, Is.Not.Null, prop.name + " original interaction sound");
            }
            var wildlife = Object.FindObjectsByType<RRWaterWildlife>(FindObjectsSortMode.None);
            Assert.That(wildlife.Length, Is.EqualTo(source.Element("objects").Elements("duck").Count()));
            Assert.That(wildlife.Sum(w => w.fishCount), Is.EqualTo(source.Element("boids")?.Elements("fish").Sum(f => (int)f.Attribute("quantity")) ?? 0));
        }
        yield return new WaitUntil(() => player.RaceStarted);
        Assert.That(player.Grounded, Is.True, $"Level {level} grid support");
        CaptureWorld(level, "grid");
        float start = player.body.position.x;
        RRMobileControls.Accelerate = true;
        try
        {
            yield return new WaitForSeconds(2.5f);
            Assert.That(player.body.position.x, Is.GreaterThan(start + 1), $"Level {level} launch");
            CaptureWorld(level, "launch");
        }
        finally { RRMobileControls.Accelerate = false; }
        var coin = coins.First(e => e);
        int before = hud.coins;
        coin.transform.position = player.body.position;
        Physics2D.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(hud.coins, Is.EqualTo(before + 1));
        Assert.That(coin.transform.childCount, Is.EqualTo(8));
        Assert.That(coin.GetComponent<SpriteRenderer>().enabled, Is.False);
        yield return new WaitForSeconds(1.6f);
        Assert.That(!coin, Is.True);
    }

    [UnityTest]
    public IEnumerator CoinRestartAndImpactContact([ValueSource(nameof(Levels))] int level)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            yield return SceneManager.LoadSceneAsync($"Level{level:00}");
            var player = Object.FindAnyObjectByType<RRVehicleController>();
            var hud = Camera.main.GetComponent<RRCameraAndHUD>();
            var coin = Object.FindAnyObjectByType<RRCoin>();
            var art = coin.GetComponent<SpriteRenderer>();
            coin.transform.position = player.body.position + 2 * Vector2.up;
            yield return null;
            var frame = art.sprite;
            yield return new WaitForSeconds(.12f);
            Assert.That(art.sprite, Is.Not.SameAs(frame), $"Level {level} spinning coin");
            Assert.That(hud.pickupSound.clip.name, Is.EqualTo("collectCoin"));
            coin.transform.position = player.body.position;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(hud.coins, Is.EqualTo(1), $"Level {level} restart {attempt}");
            Assert.That(coin.transform.childCount, Is.EqualTo(8));
            yield return new WaitForFixedUpdate();
            Assert.That(hud.coins, Is.EqualTo(1));
            if (attempt != 1) continue;
            var prop = Object.FindObjectsByType<RRCampaignProp>(FindObjectsSortMode.None)
                .FirstOrDefault(p => p.kind is "SmashSnowMen" or "SmashGlass" ||
                    p.kind == "CollectPeople" && player.car.name == "routemaster" ||
                    p.kind == "SellIceCream" && player.car.name == "mr whiffy");
            if (prop)
            {
                string kind = prop.kind;
                prop.transform.position = player.body.position;
                if (prop.TryGetComponent<Rigidbody2D>(out var propBody)) propBody.WakeUp();
                Physics2D.SyncTransforms();
                float deadline = Time.time + 1;
                while (prop && !prop.Resolved && Time.time < deadline) yield return new WaitForFixedUpdate();
                Assert.That(!prop || prop.Resolved, Is.True, $"Level {level} {kind} real contact");
            }
            var impact = player.body.GetComponent<RRAsphaltImpact>();
            Assert.That(impact, Is.Not.Null);
            Vector2 pivot = player.body.position;
            player.body.freezeRotation = true;
            // Isolate the chassis contact from the bus suspension's self-righting response.
            // Normal wheel support and movement are exercised separately in the launch checks.
            foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
                if (body != player.body) body.simulated = false;
            foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
            {
                body.position = 2 * pivot - body.position + 2 * Vector2.up;
                body.rotation += 180;
                body.linearVelocity = Vector2.zero;
            }
            Physics2D.SyncTransforms();
            float landingDeadline = Time.time + 3;
            while (impact.DustBursts == 0 && Time.time < landingDeadline) yield return new WaitForFixedUpdate();
            Assert.That(impact.DustBursts, Is.GreaterThan(0), $"Level {level} chassis contact effects");
            Assert.That(impact.output, Is.Not.Null);
            Assert.That(impact.clip, Is.Not.Null);
            CaptureWorld(level, "impact");
        }
    }

    [UnityTest]
    public IEnumerator BreakablesDoNotBrakeTheVehicle([ValueSource(nameof(BreakableLevels))] int level)
    {
        yield return SceneManager.LoadSceneAsync($"Level{level:00}");
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        var box = level == 3 ? Object.FindAnyObjectByType<RRParkBox>() : null;
        var prop = level != 3 ? Object.FindObjectsByType<RRCampaignProp>(FindObjectsSortMode.None)
            .First(p => p.kind == (level == 6 ? "SmashSnowMen" : "SmashGlass")) : null;
        var target = box ? box.GetComponent<Rigidbody2D>() : prop.GetComponent<Rigidbody2D>();
        target.position = player.body.position + .8f * Vector2.right;
        target.rotation = 0;
        target.linearVelocity = Vector2.zero;
        target.WakeUp();
        foreach (var body in player.GetComponentsInChildren<Rigidbody2D>()) body.linearVelocity = Vector2.right * 5;
        Physics2D.SyncTransforms();
        for (int i = 0; i < 12; i++) yield return new WaitForFixedUpdate();
        Assert.That(box ? box.Smashed : !prop || prop.Resolved, Is.True, "Real collider contact must resolve the authored breakable.");
        Assert.That(player.body.linearVelocity.x, Is.GreaterThan(4), "Flash disables the broken fixture before it can brake the car.");
    }

    internal static void CaptureWorld(int level, string phase)
    {
        Directory.CreateDirectory("Diagnostics/CampaignScreenshots");
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(980, 560, 24);
        var previous = RenderTexture.active;
        var oldTarget = camera.targetTexture;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(980, 560, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 980, 560), 0, 0);
        image.Apply();
        File.WriteAllBytes($"Diagnostics/CampaignScreenshots/Level{level:00}-{phase}.jpg", image.EncodeToJPG(90));
        Object.Destroy(image);
        camera.targetTexture = oldTarget;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
    }
}
