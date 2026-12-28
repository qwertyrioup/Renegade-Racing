using UnityEngine;

// Flash rain has zero scroll factor. Simulate in 700 x 400 stage pixels.
[DefaultExecutionOrder(10)]
public class RRStageRain : MonoBehaviour
{
    public Camera view;
    public Texture2D atlas;
    public int frameWidth, frameHeight, frameCount, quantity, sortingOrder;
    public float width, height, delay, duration;
    public Vector2 minSpeed, maxSpeed;

    private Sprite[] frames;
    private Drop[] drops;
    private float nextDrop;
    private int cursor;

    private class Drop
    {
        public SpriteRenderer renderer;
        public Vector2 position, velocity;
        public float remaining;
    }

    private void Awake()
    {
        frames = new Sprite[frameCount];
        for (int i = 0; i < frameCount; i++)
            frames[i] = Sprite.Create(atlas, new Rect(i * frameWidth, 0, frameWidth, frameHeight), Vector2.one * .5f, 1);
        drops = new Drop[quantity];
        for (int i = 0; i < drops.Length; i++)
        {
            var obj = new GameObject("Rain streak");
            obj.transform.SetParent(transform, false);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            renderer.enabled = false;
            drops[i] = new Drop { renderer = renderer };
            float age = i * delay;
            if (age < duration) Spawn(drops[i], age);
        }
    }

    private void Spawn(Drop drop, float age)
    {
        drop.velocity = new Vector2(Random.Range(minSpeed.x, maxSpeed.x), Random.Range(minSpeed.y, maxSpeed.y));
        drop.position = new Vector2(Random.Range(0, width), Random.Range(0, height)) + drop.velocity * age;
        drop.remaining = duration - age;
        drop.renderer.sprite = frames[Random.Range(0, frames.Length)];
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        foreach (var drop in drops)
        {
            drop.position += drop.velocity * dt;
            drop.remaining -= dt;
        }
        nextDrop += dt;
        while (nextDrop >= delay)
        {
            nextDrop -= delay;
            Spawn(drops[cursor], nextDrop);
            cursor = (cursor + 1) % drops.Length;
        }
        float units = view.orthographicSize / 200;
        Vector3 center = view.transform.position;
        foreach (var drop in drops)
        {
            drop.renderer.enabled = drop.remaining > 0;
            drop.renderer.transform.localScale = Vector3.one * units;
            drop.renderer.transform.position = new Vector3(center.x + (drop.position.x - 350) * units,
                center.y + (200 - drop.position.y) * units, 0);
        }
    }

    private void OnDestroy()
    {
        if (frames != null) foreach (var frame in frames) Destroy(frame);
    }
}
