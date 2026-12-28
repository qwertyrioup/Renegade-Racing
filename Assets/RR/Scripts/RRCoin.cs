using UnityEngine;

public class RRCoin : MonoBehaviour
{
    private static Sprite[] legacyFrames, authoredFrames, burstFrames;
    public bool useAuthoredSize;
    private SpriteRenderer art;
    private Sprite[] coinFrames;
    private float frame, collectedAt;
    private Vector3[] velocities;
    private float[] lifetimes;
    private SpriteRenderer[] particles;
    private bool collected;

    private void Awake()
    {
        art = GetComponent<SpriteRenderer>();
        // Runtime sprites can be destroyed during a scene reload while the static array survives.
        ref Sprite[] cache = ref (useAuthoredSize ? ref authoredFrames : ref legacyFrames);
        if (cache == null || !cache[0]) cache = LoadFrames("coin", 24, useAuthoredSize ? 100 : 50);
        coinFrames = cache;
        if (burstFrames == null || !burstFrames[0]) burstFrames = LoadFrames("roundParticle", 6, 100);
        if (coinFrames == null) return;
        frame = Random.Range(0, coinFrames.Length);
        art.sprite = coinFrames[(int)frame];
    }

    private static Sprite[] LoadFrames(string name, int size, int pixelsPerUnit)
    {
        var texture = Resources.Load<Texture2D>("ParkShared/" + name);
        if (!texture || texture.width < size) return null;
        var frames = new Sprite[texture.width / size];
        for (int i = 0; i < frames.Length; i++)
            frames[i] = Sprite.Create(texture, new Rect(size * i, 0, size, size), Vector2.one * .5f, pixelsPerUnit);
        return frames;
    }

    private void Update()
    {
        if (!collected)
        {
            if (coinFrames == null || !art.isVisible) return;
            frame = (frame + 30 * Time.deltaTime) % coinFrames.Length;
            art.sprite = coinFrames[(int)frame];
            return;
        }
        float age = Time.time - collectedAt;
        if (age >= (useAuthoredSize ? 1.5f : .5f))
        {
            Destroy(gameObject);
            return;
        }
        for (int i = 0; i < particles.Length; i++)
        {
            var particle = particles[i];
            float progress = age / lifetimes[i];
            if (progress >= 1)
            {
                particle.enabled = false;
                continue;
            }
            particle.transform.position += velocities[i] * Time.deltaTime;
            float fade = progress < .5f ? Mathf.Lerp(1, .8f, progress * 2) : Mathf.Lerp(.8f, .6f, progress * 2 - 1);
            float scale = progress < .5f ? Mathf.Lerp(1.2f, 1, progress * 2) : Mathf.Lerp(1, .1f, progress * 2 - 1);
            particle.color = new Color(1, 1, 0, fade);
            particle.transform.localScale = Vector3.one * (scale / transform.lossyScale.x);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || other.isTrigger) return;
        var car = other.GetComponentInParent<RRVehicleController>();
        if (!car) return;
        collected = true;
        var hud = Camera.main ? Camera.main.GetComponent<RRCameraAndHUD>() : null;
        if (hud) hud.PickUpCoin();
        if (burstFrames == null)
        {
            Destroy(gameObject);
            return;
        }
        art.enabled = false;
        GetComponent<Collider2D>().enabled = false;
        collectedAt = Time.time;
        particles = new SpriteRenderer[8];
        velocities = new Vector3[particles.Length];
        lifetimes = new float[particles.Length];
        Vector3 centre = transform.position;
        if (useAuthoredSize) centre += Vector3.down * .12f;
        for (int i = 0; i < particles.Length; i++)
        {
            var spark = new GameObject("Coin pickup spark");
            spark.transform.SetParent(transform, true);
            spark.transform.position = centre + new Vector3(Random.Range(-.16f, .16f), Random.Range(-.16f, .16f), 0);
            var renderer = spark.AddComponent<SpriteRenderer>();
            renderer.sprite = burstFrames[Random.Range(0, burstFrames.Length)];
            renderer.sortingOrder = 40;
            renderer.color = Color.yellow;
            particles[i] = renderer;
            lifetimes[i] = useAuthoredSize ? Random.Range(.5f, 1.5f) : .5f;
            velocities[i] = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0);
        }
    }
}
