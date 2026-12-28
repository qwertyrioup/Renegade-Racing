using UnityEngine;

/// <summary>Original Level 6 snowman: destructible by the player car, but not by
/// replay ghosts. Uses a trigger, so it never blocks car or wheel physics.</summary>
public sealed class RRLevel06Snowman : MonoBehaviour
{
    public RRVehicleController player;
    public RRLevel06SnowGoal goal;
    public AudioClip hitClip;
    private bool destroyed;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (destroyed || !player) return;
        var vehicle = other.GetComponentInParent<RRVehicleController>();
        if (vehicle != player) return;
        destroyed = true;
        if (goal) goal.MarkSmashed();
        var effects = player.GetComponent<RRVehicleEffects>();
        if (effects && effects.hud) effects.hud.PlayContactSound(hitClip, other.ClosestPoint(transform.position), .75f);
        BurstSnow();
        gameObject.SetActive(false);
    }

    private void BurstSnow()
    {
        var obj = new GameObject("Snowman destruction puff");
        obj.transform.position = transform.position;
        var ps = obj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
        main.gravityModifier = 0.6f;
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 0;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.13f;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = 85;
        ps.Emit(25);
        Destroy(obj, 2f);
    }
}
