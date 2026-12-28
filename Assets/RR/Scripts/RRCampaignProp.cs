using System.Collections.Generic;
using UnityEngine;

public sealed class RRCampaignProp : MonoBehaviour
{
    public string kind;
    public RRCameraAndHUD hud;
    public RRVehicleController player;
    public ParticleSystem debris;
    public AudioClip sound;
    public Sprite servedArt;
    public int debrisQuantity;
    public Collider2D solid;
    public Sprite[] damageFrames;
    public AudioClip[] damageSounds;
    public float[] damageStrengths;
    private int remainingDamageStages;
    public Vector2 minSpeed, maxSpeed;
    public Vector2 debrisArea, debrisCell;
    public bool randomDebrisPlacement, snowDebris;
    private Vector2 impactVelocity;
    public bool Resolved { get; private set; }
    private readonly HashSet<Collider2D> visitors = new();
    public SpriteRenderer art;
    private float fade;

    private void Awake()
    {
        if (!art) art = GetComponent<SpriteRenderer>();
        remainingDamageStages = damageStrengths?.Length ?? 0;
        if (!solid || kind is not ("SmashGlass" or "SmashSnowMen")) return;
        // Glass.as and SnowMan.as mark the fixture for destruction in BeginContact,
        // then FlxBox2dPolygon disables its response in PreSolve. A trigger preserves that ordering in Unity.
        foreach (var fixture in new Collider2D[] { player.chassis, player.rear.collider, player.front.collider })
            Physics2D.IgnoreCollision(solid, fixture);
    }

    private bool IsPlayer(Collider2D other) => !other.isTrigger &&
        other.GetComponentInParent<RRVehicleController>() == player;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (kind != "SmashGlass" || Resolved || remainingDamageStages == 0) return;
        impactVelocity = GetComponent<Rigidbody2D>().linearVelocity + (collision.rigidbody ? collision.rigidbody.linearVelocity : Vector2.zero);
        float force = collision.relativeVelocity.magnitude / RRVehicleController.Scale;
        int oldStages = remainingDamageStages;
        while (remainingDamageStages > 0 && force > damageStrengths[remainingDamageStages - 1])
        {
            force -= damageStrengths[--remainingDamageStages] * .75f;
            if (remainingDamageStages > 0) art.sprite = damageFrames[damageStrengths.Length - remainingDamageStages];
        }
        if (remainingDamageStages == 0) Resolve(point: collision.GetContact(0).point);
        else if (remainingDamageStages != oldStages)
            hud.PlayContactSound(damageSounds[remainingDamageStages], collision.GetContact(0).point);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPlayer(other)) return;
        if (kind is "SmashSnowMen" or "SmashGlass")
        {
            impactVelocity = GetComponent<Rigidbody2D>().linearVelocity + other.attachedRigidbody.linearVelocity;
            Resolve(true, GetComponent<Collider2D>().ClosestPoint(other.bounds.center));
            return;
        }
        visitors.Add(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!visitors.Remove(other) || visitors.Count > 0 || kind != "TrafficLights") return;
        var animation = GetComponent<RRSourceAnimation>();
        Vector2 forward = player.front.Body.position - player.rear.Body.position;
        if (animation.CurrentFrame == 0 && player.body.linearVelocity.magnitude > .5f * RRVehicleController.Scale &&
            Vector2.Dot(forward, player.body.linearVelocity) > 0) Resolve();
    }

    private void Update()
    {
        if (Resolved)
        {
            if (kind != "CollectPeople") return;
            fade += Time.deltaTime * 1.5f;
            var color = art.color;
            color.a = Mathf.Max(0, 1 - fade);
            art.color = color;
            if (fade >= 1)
            {
                hud.RecordMissionEvent(kind, 3);
                Destroy(gameObject);
            }
            return;
        }
        if (visitors.Count == 0 || player.body.linearVelocity.magnitude >= 2 * RRVehicleController.Scale) return;
        if (kind == "CollectPeople" && player.car.name == "routemaster" ||
            kind == "SellIceCream" && player.car.name == "mr whiffy") Resolve();
    }

    private void Resolve(bool hitByPlayer = false, Vector2? point = null)
    {
        if (Resolved && kind != "TrafficLights") return;
        Resolved = true;
        hud.PlayContactSound(sound, point ?? (Vector2)transform.position);
        if (kind == "CollectPeople") return;
        hud.RecordMissionEvent(kind, kind == "SellIceCream" ? 3 : 1);
        if (servedArt) art.sprite = servedArt;
        if (kind is not ("SmashSnowMen" or "SmashGlass")) return;
        if (kind == "SmashGlass" && hitByPlayer) ScatterNearbyGlass();
        if (debris)
        {
            debris.transform.SetParent(null, true);
            for (int i = 0; i < debrisQuantity; i++)
            {
                int columns = Mathf.Max(1, Mathf.RoundToInt(debrisArea.x / debrisCell.x));
                Vector2 local = randomDebrisPlacement
                    ? new Vector2(Random.Range(-1f, 1f) * (debrisArea.x - debrisCell.x) / 2, Random.Range(-1f, 1f) * (debrisArea.y - debrisCell.y) / 2)
                    : new Vector2((i % columns + .5f) * debrisCell.x - debrisArea.x / 2, debrisArea.y / 2 - (i / columns + .5f) * debrisCell.y);
                debris.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.TransformPoint(local),
                    rotation = transform.eulerAngles.z,
                    velocity = new Vector2(Random.Range(minSpeed.x, maxSpeed.x) * impactVelocity.x / RRVehicleController.Scale,
                        Random.Range(minSpeed.y, maxSpeed.y) * (snowDebris ? 1 : -impactVelocity.y / RRVehicleController.Scale))
                }, 1);
            }
            Destroy(debris.gameObject, 4);
        }
        Destroy(gameObject);
    }

    private void ScatterNearbyGlass()
    {
        // Glass.as calls Utility.Explosion(contactX, contactY, 200, 2, 2, "", "glass").
        // Work in Flash metres, then convert the resulting impulse once back to Unity units.
        Vector2 center = solid ? solid.ClosestPoint(player.body.position) : (Vector2)transform.position;
        var seen = new HashSet<Rigidbody2D>();
        foreach (var fixture in Physics2D.OverlapCircleAll(center, 2))
        {
            var target = fixture.attachedRigidbody;
            if (!target || target == GetComponent<Rigidbody2D>() || target.bodyType != RigidbodyType2D.Dynamic || !seen.Add(target)) continue;
            var glass = target.GetComponent<RRCampaignProp>();
            if (!glass || glass.kind != "SmashGlass") continue;
            Vector2 delta = (target.worldCenterOfMass - center) / RRVehicleController.Scale;
            float distance = delta.magnitude, radius = 2 / RRVehicleController.Scale;
            if (distance >= radius) continue;
            Vector2 force = delta * ((radius - distance) * 2 * target.mass);
            force.x = Mathf.Clamp(force.x, -2, 2);
            force.y = Mathf.Clamp(force.y, -2, 2);
            target.AddForce(force * RRVehicleController.Scale, ForceMode2D.Impulse);
            target.AddTorque(force.x * 2 * RRVehicleController.AreaScale);
        }
    }
}
