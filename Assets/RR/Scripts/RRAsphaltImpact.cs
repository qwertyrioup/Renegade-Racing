using UnityEngine;

// Wheel.as plays a landing cue after one second in the air.
[RequireComponent(typeof(Rigidbody2D))]
public sealed class RRAsphaltImpact : MonoBehaviour
{
    public AudioSource output;
    public AudioClip clip;
    public bool wheel;
    public RRVehicleEffects effects;
    public int DustBursts { get; private set; }
    private Rigidbody2D body;
    private float airborne;
    private float lastImpact = float.NegativeInfinity;

    private void Awake() => body = GetComponent<Rigidbody2D>();

    private void FixedUpdate()
    {
        if (wheel) airborne = body.IsTouchingLayers() ? 0 : airborne + Time.fixedDeltaTime;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider.attachedRigidbody || !clip) return;
        if (wheel ? airborne <= 1 : Time.fixedTime - lastImpact <= 14f / 60) return;
        lastImpact = Time.fixedTime;
        float force = collision.relativeVelocity.magnitude * Mathf.Max(1, body.mass) / RRVehicleController.Scale;
        float volume = force / 30;
        if (volume >= .01f) output.PlayOneShot(clip, Mathf.Clamp01(volume));
        // FlxBox2dSprite.BeginContact emits asphalt grit at the manifold for a chassis impact.
        if (wheel || !effects || force < 4 || collision.contactCount == 0) return;
        var contact = collision.GetContact(0);
        effects.EmitTireGrass(contact.point, Mathf.Min(1, volume + .1f),
            Vector2.SignedAngle(Vector2.up, contact.normal));
        DustBursts++;
    }
}
