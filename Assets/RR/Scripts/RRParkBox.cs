using UnityEngine;

public class RRParkBox : MonoBehaviour
{
    public Texture2D atlas;
    public int frame;
    public AudioClip smashSound;
    public RRCameraAndHUD hud;
    public bool Smashed { get; private set; }
    private static Sprite[] debrisArt;
    private Sprite art;
    private float shatteredAt;
    private Fragment[] fragments;

    private struct Fragment
    {
        public SpriteRenderer renderer;
        public Vector2 velocity;
        public float spin, duration;
    }

    private void Awake()
    {
        var solid = GetComponent<BoxCollider2D>();
        var boxWidth = solid.size.x;
        art = Sprite.Create(atlas, new Rect(frame * 48, 0, 48, 48), Vector2.one / 2, 48 / boxWidth);
        GetComponent<SpriteRenderer>().sprite = art;
        var player = Object.FindAnyObjectByType<RRVehicleController>();
        foreach (var fixture in new Collider2D[] { player.chassis, player.rear.collider, player.front.collider })
            Physics2D.IgnoreCollision(solid, fixture);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (Smashed || !collision.collider.GetComponentInParent<RRVehicleController>()) return;
        Shatter(GetComponent<Rigidbody2D>().linearVelocity + collision.rigidbody.linearVelocity, collision.GetContact(0).point);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!Smashed && !other.isTrigger && other.GetComponentInParent<RRVehicleController>())
            Shatter(GetComponent<Rigidbody2D>().linearVelocity + other.attachedRigidbody.linearVelocity,
                GetComponent<BoxCollider2D>().ClosestPoint(other.bounds.center));
    }

    private void Shatter(Vector2 impactVelocity, Vector2 point)
    {
        Smashed = true;
        hud.SmashBox();
        hud.PlayContactSound(smashSound, point);
        GetComponent<Rigidbody2D>().simulated = false;
        GetComponent<SpriteRenderer>().enabled = false;
        shatteredAt = Time.time;
        fragments = new Fragment[16];
        if (debrisArt == null || !debrisArt[0])
        {
            debrisArt = new Sprite[16];
            for (int i = 0; i < debrisArt.Length; i++)
                debrisArt[i] = Sprite.Create(atlas, new Rect(144 + i % 4 * 12, 36 - i / 4 * 12, 12, 12),
                    Vector2.one / 2, 100);
        }
        for (int i = 0; i < fragments.Length; i++)
        {
            var piece = new GameObject("Cardboard fragment").AddComponent<SpriteRenderer>();
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = new Vector2((i % 4 - 1.5f) * .12f, (1.5f - i / 4) * .12f);
            piece.sprite = debrisArt[i];
            piece.sortingOrder = 40;
            fragments[i] = new Fragment
            {
                renderer = piece,
                velocity = new Vector2(Random.Range(.05f, .24f) * impactVelocity.x / RRVehicleController.Scale, Random.Range(0, 3f)),
                spin = -Random.Range(360f, 1440f),
                duration = Random.Range(.5f, 2f)
            };
        }
    }

    private void Update()
    {
        if (!Smashed) return;
        float age = Time.time - shatteredAt;
        if (age >= 2)
        {
            Destroy(gameObject);
            return;
        }
        float dt = Time.deltaTime;
        for (int i = 0; i < fragments.Length; i++)
        {
            ref var piece = ref fragments[i];
            float t = age / piece.duration;
            piece.renderer.enabled = t < 1;
            if (t >= 1) continue;
            piece.velocity.x = Mathf.MoveTowards(piece.velocity.x, 0, .32f * dt);
            piece.velocity.y -= 4 * dt;
            piece.renderer.transform.position += (Vector3)(piece.velocity * dt);
            piece.renderer.transform.Rotate(0, 0, piece.spin * dt);
            float scale = t < .1f ? 1 + 10 * t : t < .5f ? 2 - (t - .1f) / .4f : 1.5f - t;
            piece.renderer.transform.localScale = Vector3.one * scale;
            piece.renderer.color = new Color(1, 1, 1, Mathf.Lerp(1, 119f / 255, 2 * t - 1));
        }
    }

    private void OnDestroy()
    {
        if (art) Destroy(art);
    }
}
