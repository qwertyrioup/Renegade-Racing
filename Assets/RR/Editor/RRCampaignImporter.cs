using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

internal static class RRCampaignImporter
{
    private const string Art = "Assets/RR/Art/FlashFrames/";
    private static float Number(XElement node, string name, float fallback = 0) => (float?)node.Attribute(name) ?? fallback;

    internal static void ConfigureConeAudio(RRTrafficCone cone, XElement level, XElement source)
    {
        cone.materialSound = cone.GetComponent<AudioSource>();
        if (!cone.materialSound) cone.materialSound = cone.gameObject.AddComponent<AudioSource>();
        cone.materialSound.playOnAwake = false;
        cone.carHitSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/bounce.mp3");
        cone.groundHitSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/impact.mp3");
        cone.waterHitSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/splashSmall.mp3");
        cone.soundRadius = (Number(source, "soundRadius") + Number(level, "soundGlobalRadius")) / 100;
    }

    internal static void CreateProps(XElement level, float originY, RRVehicleController player, RRCameraAndHUD hud)
    {
        var parent = new GameObject("Original campaign interactions").transform;
        foreach (var source in level.Element("objects").Elements())
        {
            string kind = source.Name.LocalName switch
            {
                "snowMan" => "SmashSnowMen", "glass128x16" => "SmashGlass", "trafficLight" => "TrafficLights",
                "people" => hud.missionType == "SellIceCream" ? "SellIceCream" : "CollectPeople", _ => null
            };
            if (kind == null) continue;
            var obj = new GameObject("Original " + source.Name.LocalName);
            obj.transform.SetParent(parent, false);
            obj.transform.position = new Vector2(Number(source, "x"), originY - Number(source, "y")) / 100;
            obj.transform.rotation = Quaternion.Euler(0, 0, -Number(source, "angle"));
            string gfx = (string)source.Attribute("gfx");
            string[] sequence = ((string)source.Attribute("animationSettings") ?? "1,false,0").Split(',');
            int frame = sequence.Length > 2 ? int.Parse(sequence[2]) : 0;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + gfx + "-" + frame + ".png");
            if (!renderer.sprite) throw new InvalidOperationException("Missing authored prop frame " + gfx + "-" + frame);
            renderer.sortingOrder = 40;
            renderer.color = RRFlashLevelSource.Tint(source);
            renderer.flipX = (bool?)source.Attribute("reverse") ?? false;
            Vector2 size = new Vector2(Number(source, "width"), Number(source, "height")) / 100;
            var visual = new GameObject("Original prop artwork");
            visual.transform.SetParent(obj.transform, false);
            visual.transform.localScale = new Vector3(size.x / renderer.sprite.bounds.size.x, size.y / renderer.sprite.bounds.size.y, 1);
            var child = visual.AddComponent<SpriteRenderer>();
            child.sprite = renderer.sprite;
            child.color = renderer.color;
            child.sortingOrder = 40;
            child.flipX = renderer.flipX;
            renderer.enabled = false;
            var shape = obj.AddComponent<BoxCollider2D>();
            float border = Number(source, "border") * .02f;
            shape.size = size + Vector2.one * border;
            shape.isTrigger = kind is "TrafficLights" or "CollectPeople" or "SellIceCream";
            if (!shape.isTrigger)
            {
                var body = obj.AddComponent<Rigidbody2D>();
                body.bodyType = Number(source, "type") == 0 ? RigidbodyType2D.Static : RigidbodyType2D.Dynamic;
                body.useAutoMass = true;
                shape.density = Number(source, "density", .5f) / RRVehicleController.AreaScale;
            }
            var prop = obj.AddComponent<RRCampaignProp>();
            prop.art = child;
            prop.kind = kind;
            prop.solid = shape.isTrigger ? null : shape;
            if (prop.solid)
            {
                var contact = obj.AddComponent<BoxCollider2D>();
                contact.size = shape.size;
                contact.isTrigger = true;
            }
            prop.player = player;
            prop.hud = hud;
            string sound = kind switch
            {
                "CollectPeople" => "turbo4", "SellIceCream" => "cashRegister", "TrafficLights" => "stunt0",
                _ => ((string)source.Attribute("destroySounds") ?? "").Split(',')[0]
            };
            prop.sound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/" + sound + ".mp3");
            if (kind == "SmashGlass")
            {
                prop.damageFrames = Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>(Art + gfx + "-" + i + ".png")).ToArray();
                prop.damageSounds = source.Attribute("destroySounds").Value.Split(',').Select(s => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/" + s + ".mp3")).ToArray();
                prop.damageStrengths = source.Attribute("destroyStrengths").Value.Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            }
            if (kind == "SellIceCream") prop.servedArt = AssetDatabase.LoadAssetAtPath<Sprite>(Art + gfx + "-" + (frame + 8) + ".png");
            if (kind == "TrafficLights")
            {
                var animation = obj.AddComponent<RRSourceAnimation>();
                animation.target = child;
                animation.frames = Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>(Art + gfx + "-" + i + ".png")).ToArray();
                animation.sequence = sequence.Skip(2).Select(int.Parse).ToArray();
                animation.framesPerSecond = float.Parse(sequence[0], CultureInfo.InvariantCulture);
                animation.loop = sequence[1] == "true";
            }
            string emitterName = (string)source.Attribute("destroyEmitters");
            var emitter = level.Element("emitters").Elements().FirstOrDefault(e => (string)e.Attribute("name") == emitterName);
            if (emitter != null) CreateDebris(prop, emitter);
        }
        CreateSnow(level, player.GetComponent<RRVehicleEffects>().hud.GetComponent<Camera>());
        CreateWildlife(level, originY, player);
    }

    private static void CreateWildlife(XElement level, float originY, RRVehicleController player)
    {
        if (player.waterVolumes.Length == 0) return;
        var fishGroups = level.Element("boids")?.Elements("fish").ToList() ?? new System.Collections.Generic.List<XElement>();
        foreach (var duck in level.Element("objects").Elements("duck"))
        {
            Vector2 start = new Vector2(Number(duck, "x"), originY - Number(duck, "y")) / 100;
            var pond = player.waterVolumes.OrderBy(w => Mathf.Abs(w.GetComponent<Collider2D>().bounds.center.x - start.x)).First();
            var wildlife = new GameObject("Original pond wildlife").AddComponent<RRWaterWildlife>();
            wildlife.pond = pond;
            wildlife.duckStart = start;
            wildlife.duckAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "duck-atlas.png");
            wildlife.fishAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "fish-atlas.png");
            wildlife.duckSound = wildlife.gameObject.AddComponent<AudioSource>();
            wildlife.duckSound.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RR/Audio/quack.mp3");
            wildlife.duckSound.playOnAwake = false;
            wildlife.duckSound.volume = Number(duck, "soundVolume", 1);
            var fish = fishGroups.OrderBy(f => Mathf.Abs(Number(f.Element("node"), "x") / 100 - start.x)).FirstOrDefault();
            if (fish == null) continue;
            fishGroups.Remove(fish);
            wildlife.fishBounds = new Vector2(Number(fish, "width"), Number(fish, "height")) / 100;
            wildlife.fishTarget = new Vector2(Number(fish.Element("node"), "x"), originY - Number(fish.Element("node"), "y")) / 100;
            wildlife.fishCount = (int)Number(fish, "quantity");
            wildlife.fishSpeed = Number(fish, "maxSpeed") * Number(fish, "speedMultiplier") / 100;
        }
    }

    internal static void ConfigureGroundEffects(XElement level, RRVehicleEffects effects, int number)
    {
        string surface = level.Element("objects").Elements("vectorTerrain").Any(e => (string)e.Attribute("gfx") == "snowTerrain")
            ? "snow" : effects.asphaltDust ? "asphalt" : "grass";
        var source = level.Element("emitters").Elements("particle").FirstOrDefault(e => (string)e.Attribute("name") == surface);
        if (source == null) return;
        var main = effects.grass.main;
        main.maxParticles = (int)(Number(source, "quantity") * Mathf.Max(1, Number(source, "libQuantity")));
        main.startLifetime = new ParticleSystem.MinMaxCurve(Number(source, "duration"), Number(source, "duration") + Number(source, "durationRandomness"));
        main.gravityModifier = Number(source, "gravity") / (100 * Mathf.Abs(Physics.gravity.y));
        main.startSize3D = true;
        main.startSizeX = Number(source, "frameWidth") / 100;
        main.startSizeY = Number(source, "frameHeight") / 100;
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        var rotation = effects.grass.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(Number(source, "minRotation") * Mathf.Deg2Rad, Number(source, "maxRotation") * Mathf.Deg2Rad);
        ConfigureTweens(effects.grass, source);
        string path = $"Assets/RR/Generated/SurfaceParticles-L{number:00}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(material, path); }
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "surface-" + (string)source.Attribute("gfx") + ".png");
        effects.grass.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        EditorUtility.SetDirty(material);
        effects.groundParticleMaxSpeed = -Number(source, "maxSpeedY") / 100;
    }

    private static void ConfigureTweens(ParticleSystem system, XElement source)
    {
        var values = source.Attribute("tweens").Value.Split(',');
        int count = values.Length / 3;
        float[] times = new float[count], scales = new float[count];
        var colors = new Color[count];
        for (int i = 0; i < count; i++)
        {
            times[i] = float.Parse(values[i * 3], CultureInfo.InvariantCulture);
            scales[i] = float.Parse(values[i * 3 + 2], CultureInfo.InvariantCulture);
            uint argb = Convert.ToUInt32(values[i * 3 + 1].Substring(2), 16);
            colors[i] = new Color32((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));
        }
        var keys = Enumerable.Range(0, count).Select(i => new Keyframe(times[i], scales[i],
            i > 0 ? (scales[i] - scales[i - 1]) / (times[i] - times[i - 1]) : 0,
            i + 1 < count ? (scales[i + 1] - scales[i]) / (times[i + 1] - times[i]) : 0)).ToArray();
        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(keys));
        var gradientTimes = times.Where(t => t < 1).Concat(new[] { 1f }).ToArray();
        Color At(float t)
        {
            int i = 0;
            while (i + 1 < count - 1 && times[i + 1] < t) i++;
            return Color.Lerp(colors[i], colors[Mathf.Min(i + 1, count - 1)], Mathf.InverseLerp(times[i], times[Mathf.Min(i + 1, count - 1)], t));
        }
        var gradient = new Gradient();
        gradient.SetKeys(gradientTimes.Select(t => new GradientColorKey(At(t), t)).ToArray(),
            gradientTimes.Select(t => new GradientAlphaKey(At(t).a, t)).ToArray());
        var main = system.main;
        main.startColor = Color.white;
        var color = system.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    private static void CreateDebris(RRCampaignProp prop, XElement source)
    {
        var obj = new GameObject("Original " + (string)source.Attribute("name"));
        obj.transform.SetParent(prop.transform, false);
        var system = obj.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startSpeed = 0;
        main.startLifetime = new ParticleSystem.MinMaxCurve(Number(source, "duration"), Number(source, "duration") + Number(source, "durationRandomness"));
        main.startSize = Number(source, "frameWidth", 6) / 100;
        main.gravityModifier = Number(source, "gravity") / (100 * Mathf.Abs(Physics.gravity.y));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.enabled = false;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = 85;
        string gfx = (string)source.Attribute("gfx");
        string path = "Assets/RR/Generated/Debris-" + gfx + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(material, path);
        }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + (gfx == "roundParticle" ? "surface-roundParticle" : gfx + "-3") + ".png");
        material.mainTexture = texture ? texture : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RR/Resources/ParkShared/roundParticle.png");
        EditorUtility.SetDirty(material);
        renderer.sharedMaterial = material;
        if (gfx == "glass128x16")
        {
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 8;
            sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0, 1);
        }
        main.startSize3D = true;
        main.startSizeX = Number(source, "frameWidth", 6) / 100;
        main.startSizeY = Number(source, "frameHeight", 4) / 100;
        var rotation = system.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-Number(source, "maxRotation") * Mathf.Deg2Rad, -Number(source, "minRotation") * Mathf.Deg2Rad);
        ConfigureTweens(system, source);
        prop.debris = system;
        prop.debrisQuantity = (int)Number(source, "quantity", 16);
        main.maxParticles = prop.debrisQuantity;
        prop.debrisArea = new Vector2(Number(source, "width"), Number(source, "height")) / 100;
        prop.debrisCell = new Vector2(Number(source, "frameWidth"), Number(source, "frameHeight")) / 100;
        prop.randomDebrisPlacement = (bool?)source.Attribute("randomPlacement") ?? true;
        prop.snowDebris = (string)source.Attribute("className") == "emitterDestroySnowMan";
        prop.minSpeed = new Vector2(Number(source, "minSpeedX"), -300) / 100;
        prop.maxSpeed = new Vector2(Number(source, "maxSpeedX"), 0) / 100;
        // EmitterDestroySnowMan emits upward with velocity.y = -random * 300 in Flash coordinates.
        prop.minSpeed.y = (string)source.Attribute("className") == "emitterDestroySnowMan" ? 0 : -Number(source, "maxSpeedY") / 100;
        prop.maxSpeed.y = (string)source.Attribute("className") == "emitterDestroySnowMan" ? 3 : -Number(source, "minSpeedY") / 100;
    }

    private static void CreateSnow(XElement level, Camera camera)
    {
        foreach (var emitter in level.Element("emitters").Elements("snow"))
        {
            string gfx = (string)emitter.Attribute("gfx");
            string path = gfx == "roundParticle" ? "Assets/RR/Resources/ParkShared/roundParticle.png" : "Assets/RR/Art/Textures/snowParticle.png";
            var snow = new GameObject("Original stage snowfall").AddComponent<RRStageRain>();
            snow.view = camera;
            snow.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            snow.frameWidth = (int)Number(emitter, "frameWidth");
            snow.frameHeight = (int)Number(emitter, "frameHeight");
            snow.frameCount = Mathf.Min((int)Number(emitter, "frameQuantity"), snow.atlas.width / snow.frameWidth);
            snow.quantity = (int)Number(emitter, "quantity");
            snow.width = Number(emitter, "width");
            snow.height = Number(emitter, "height");
            snow.delay = Mathf.Max(.001f, Number(emitter, "delay"));
            snow.duration = Number(emitter, "duration");
            snow.minSpeed = new Vector2(Number(emitter, "minSpeedX"), Number(emitter, "minSpeedY"));
            snow.maxSpeed = new Vector2(Number(emitter, "maxSpeedX"), Number(emitter, "maxSpeedY"));
            snow.sortingOrder = 110;
        }
    }
}
