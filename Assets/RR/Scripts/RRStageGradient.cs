using UnityEngine;

// Flash draws these color stops in stage space before drawing any scenery.
[DefaultExecutionOrder(10)]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class RRStageGradient : MonoBehaviour
{
    [System.Serializable]
    public struct Stop
    {
        public Color32 color;
        public float y, zoomMultiplier;
    }

    public Camera view;
    public float originY, scrollFactor, levelHeight, border;
    public Stop[] stops;

    private const int StageHeight = 400;
    private readonly Color32[] rows = new Color32[2 * StageHeight];
    private float[] positions;
    private Texture2D strip;
    private Sprite sprite;

    private void Awake()
    {
        positions = new float[stops.Length];
        strip = new Texture2D(2, StageHeight, TextureFormat.RGBA32, false)
        {
            name = "Original stage gradient",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        sprite = Sprite.Create(strip, new Rect(0, 0, 2, StageHeight), Vector2.one / 2,
            1, 0, SpriteMeshType.FullRect);
        GetComponent<SpriteRenderer>().sprite = sprite;
    }

    private void LateUpdate()
    {
        const float centre = StageHeight / 2f;
        float zoom = 2 / view.orthographicSize;
        float scrollY = Mathf.Clamp(centre - originY + 100 * view.transform.position.y,
            -(levelHeight - border) + StageHeight, -border);
        for (int i = 0; i < stops.Length; i++)
            positions[i] = centre + (stops[i].y + scrollY * scrollFactor - centre) * stops[i].zoomMultiplier * zoom;

        int stop = 0;
        for (int y = 0; y < StageHeight; y++)
        {
            while (stop < stops.Length - 2 && y >= positions[stop + 1]) stop++;
            var color = Color32.Lerp(stops[stop].color, stops[stop + 1].color,
                Mathf.InverseLerp(positions[stop], positions[stop + 1], y));
            int index = 2 * (StageHeight - 1 - y);
            rows[index] = rows[index + 1] = color;
        }
        strip.SetPixels32(rows);
        strip.Apply(false);
        transform.localScale = new Vector3(view.orthographicSize * view.aspect,
            2 * view.orthographicSize / StageHeight, 1);
    }

    private void OnDestroy()
    {
        Destroy(sprite);
        Destroy(strip);
    }
}
