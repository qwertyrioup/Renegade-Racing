using UnityEngine;

public class RRWaterWildlife : MonoBehaviour
{
    public RRWaterVolume pond;
    public Texture2D duckAtlas, fishAtlas;
    public AudioSource duckSound;
    public Vector2 duckStart, fishTarget;
    public Vector2 fishBounds;
    public int fishCount;
    public float fishSpeed;
    private Sprite[] duckFrames, fishFrames;
    private SpriteRenderer duck;
    private SpriteRenderer[] fish;
    private float quackAt = 5;

    private void Awake()
    {
        duckFrames = Frames(duckAtlas, 26, 20, 3);
        fishFrames = Frames(fishAtlas, 10, 4, 4);
        duck = CreateAnimal("Swimming duck", 75, 1.5f);
        fish = new SpriteRenderer[fishCount];
        for (int i = 0; i < fish.Length; i++)
        {
            fish[i] = CreateAnimal("Pond fish", 74, 4f);
            fish[i].color = new Color(.78f, .91f, 1, .75f);
            // Level 1 supplies no animationSettings. CreateBoids chooses a frame once.
            fish[i].sprite = fishFrames[Random.Range(0, fishFrames.Length)];
        }
    }

    private SpriteRenderer CreateAnimal(string objectName, int order, float scale)
    {
        var obj = new GameObject(objectName);
        obj.transform.SetParent(transform, false);
        obj.transform.localScale = Vector3.one * scale;
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = order;
        return renderer;
    }

    private static Sprite[] Frames(Texture2D atlas, int width, int height, int count)
    {
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
            frames[i] = Sprite.Create(atlas, new Rect(i * width, 0, width, height), Vector2.one * .5f, 100);
        return frames;
    }

    private void LateUpdate()
    {
        float time = Time.timeSinceLevelLoad;
        float phase = time * .45f;
        duck.transform.position = new Vector2(duckStart.x + .55f * Mathf.Sin(phase),
            pond.surfaceY + .06f + .018f * Mathf.Sin(time * 3));
        duck.flipX = Mathf.Cos(phase) < 0;
        if (time >= quackAt)
        {
            if (Vector2.Distance(duck.transform.position, Camera.main.transform.position) < 7)
                duckSound.Play();
            quackAt = time + Random.Range(5, 20);
        }
        duck.sprite = duckFrames[duckSound.isPlaying ? 2 : 0];
        duckSound.transform.position = duck.transform.position;

        for (int i = 0; i < fish.Length; i++)
        {
            float swim = time * fishSpeed / fishBounds.x + i * .78f;
            float x = fishTarget.x + Mathf.Sin(swim) * fishBounds.x * .4f;
            float y = fishTarget.y + Mathf.Sin(swim * .7f + i) * fishBounds.y * .3f;
            fish[i].transform.position = new Vector2(x, Mathf.Min(y, pond.surfaceY - .04f));
            fish[i].flipX = Mathf.Cos(swim) < 0;
        }
    }

    private void OnDestroy()
    {
        if (duckFrames != null) foreach (var frame in duckFrames) Destroy(frame);
        if (fishFrames != null) foreach (var frame in fishFrames) Destroy(frame);
    }
}
