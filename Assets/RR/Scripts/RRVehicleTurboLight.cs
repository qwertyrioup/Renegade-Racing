using UnityEngine;

// Flash car decals use a separate animation from the exhaust flame and HUD vignette.
internal sealed class RRVehicleTurboLight
{
    private static Sprite[] policeFrames, deloreanFrames;
    private static Material additive;
    private static readonly int[] DeloreanSequence =
    {
        0, 1, 0, 1, 2, 3, 1, 3, 0, 1, 3, 2, 2, 3, 2, 1, 0, 0, 1, 2,
        0, 3, 0, 3, 0, 2, 1, 3, 2, 1, 3, 2, 1, 0, 1, 2, 0, 2, 0
    };
    private readonly SpriteRenderer renderer;
    private readonly Sprite[] frames;
    private readonly bool police;
    private Vector2[] policeAnchors;

    private RRVehicleTurboLight(Transform body, float width, float height, bool police)
    {
        this.police = police;
        frames = police ? policeFrames ??= LoadFrames("police", 2) : deloreanFrames ??= LoadFrames("delorean", 4);
        var light = new GameObject("Original Flash turbo light", typeof(SpriteRenderer));
        light.transform.SetParent(body, false);
        // Registry.cars stores decal anchors in Flash pixels from the body's top left.
        var offset = police ? new Vector2(91, 4) : new Vector2(28, 21);
        light.transform.localPosition = new Vector3((offset.x - width * .5f) / 100f,
            (height * .5f - offset.y) / 100f, 0);
        renderer = light.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = 40;
        renderer.enabled = false;
        if (!additive)
        {
            var shader = Resources.Load<Shader>("RRVehicleFX/TurboLight");
            if (shader) additive = new Material(shader) { name = "Flash additive vehicle decals" };
        }
        if (additive) renderer.sharedMaterial = additive;
    }

    internal static RRVehicleTurboLight Create(Transform body, string bodyGfx, float width, float height) =>
        bodyGfx is "car7" or "car9" ? new RRVehicleTurboLight(body, width, height, bodyGfx == "car7") : null;

    internal void SetPoliceAnchors(Vector2 red, Vector2 blue, int sortingLayer, int bodyOrder)
    {
        if (!police) return;
        policeAnchors = new[] { red, blue };
        renderer.sortingLayerID = sortingLayer;
        renderer.sortingOrder = Mathf.Max(40, bodyOrder + 1);
        renderer.transform.localScale = Vector3.one * .65f;
    }

    internal void Update(bool turbo)
    {
        renderer.enabled = turbo;
        if (!turbo) return;
        if (police) renderer.transform.rotation = Quaternion.identity;
        int tick = Mathf.FloorToInt(Time.timeSinceLevelLoad * (police ? 15 : 45));
        int frame = police ? tick % frames.Length : DeloreanSequence[tick % DeloreanSequence.Length];
        renderer.sprite = frames[frame];
        if (policeAnchors != null) renderer.transform.localPosition = policeAnchors[frame];
    }

    private static Sprite[] LoadFrames(string name, int count)
    {
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            var image = Resources.Load<Texture2D>($"RRVehicleFX/{name}-{i}");
            if (image) frames[i] = Sprite.Create(image, new Rect(0, 0, image.width, image.height), Vector2.one * .5f, 200);
        }
        return frames;
    }
}
