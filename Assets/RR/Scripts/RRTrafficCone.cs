using UnityEngine;

// Collidable.as disables car/prop contact response, then kicks the prop alone.
public class RRTrafficCone : MonoBehaviour
{
    public RRVehicleController player;
    public PolygonCollider2D solid;
    public RRCameraAndHUD hud;
    public AudioSource materialSound;
    public AudioClip carHitSound, groundHitSound, waterHitSound;
    public float soundRadius = 8;
    public int MaterialSoundsPlayed { get; private set; }
    public bool KnockedOver { get; private set; }
    private float initialAngle;
    private Rigidbody2D body;
    private float nextImpact;
    private float lastSoundAt = float.NegativeInfinity;
    private AudioClip lastSound;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        initialAngle = body.rotation;
        Physics2D.IgnoreCollision(solid, player.chassis);
        Physics2D.IgnoreCollision(solid, player.rear.collider);
        Physics2D.IgnoreCollision(solid, player.front.collider);
    }

    private void Update()
    {
        if (KnockedOver || !hud || Mathf.Abs(Mathf.DeltaAngle(initialAngle, body.rotation)) < 85) return;
        KnockedOver = true;
        hud.RecordMissionEvent("KnockOverCollidables", 1);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<RRWaterVolume>())
        {
            PlayMaterial(waterHitSound, body.position, null);
            return;
        }
        if (Time.fixedTime < nextImpact || (other != player.chassis &&
            other != player.rear.collider && other != player.front.collider)) return;

        Vector2 velocity = other.attachedRigidbody.linearVelocity;
        Vector2 impulse = velocity * (body.mass * Random.Range(1f, 2f));
        float scale = RRVehicleController.Scale;
        if (impulse.sqrMagnitude > 0)
            body.AddForce(impulse.normalized * Mathf.Clamp(impulse.magnitude, 1.5f * scale, 5f * scale),
                ForceMode2D.Impulse);
        float torque = Random.Range(-8f, 8f);
        if (Mathf.Abs(torque) < 4f) torque = Mathf.Sign(torque) * 4f;
        body.AddTorque(torque * RRVehicleController.AreaScale * Time.fixedDeltaTime, ForceMode2D.Impulse);
        nextImpact = Time.fixedTime + 3f;
        PlayMaterial(carHitSound, solid.ClosestPoint(other.attachedRigidbody.position), other.attachedRigidbody);
    }

    private void OnCollisionEnter2D(Collision2D collision)
        => PlayMaterial(groundHitSound, collision.contactCount > 0 ? collision.GetContact(0).point : body.position, collision.rigidbody);

    private void PlayMaterial(AudioClip clip, Vector2 contact, Rigidbody2D other)
    {
        if (!clip || !materialSound || soundRadius <= 0 || Time.fixedTime - lastSoundAt <= 14f / 60 && clip == lastSound) return;
        Vector2 momentum = body.linearVelocity * Mathf.Max(1, body.mass);
        if (other) momentum -= other.linearVelocity * Mathf.Max(1, other.mass);
        Vector2 offset = contact - player.body.position;
        float gain = momentum.magnitude / RRVehicleController.Scale / 30 * (1 - offset.magnitude / soundRadius);
        if (gain < .01f) return;
        materialSound.panStereo = Mathf.Clamp(offset.x / soundRadius, -1, 1);
        materialSound.PlayOneShot(clip, Mathf.Clamp01(gain));
        lastSoundAt = Time.fixedTime;
        lastSound = clip;
        MaterialSoundsPlayed++;
    }
}
