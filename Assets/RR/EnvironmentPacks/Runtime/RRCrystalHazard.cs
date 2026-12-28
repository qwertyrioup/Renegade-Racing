using UnityEngine;

// Scene-local crystal trap. Impact cues run at the contact before normal checkpoint recovery.
public sealed class RRCrystalHazard : MonoBehaviour
{
    public RRCustomTrack track;
    public AudioClip impact;
    public bool useOriginalLavaRecovery;
    public RRVehicleController player;
    public RRCameraAndHUD hud;
    private RRVehicleController Player => player ? player : track.player;
    private RRCameraAndHUD Hud => hud ? hud : track.hud;
    public int Hits { get; private set; }
    private bool recovering;
    private float recoverAt;
    private void OnTriggerEnter2D(Collider2D other)
    {
        var p = Player;
        if (recovering || p.RaceFinished || other.isTrigger ||
            (other != p.chassis && other != p.front.collider && other != p.rear.collider)) return;
        recovering = true;
        recoverAt = Time.time + .18f;
        Hits++;
        Vector2 contact = GetComponent<Collider2D>().ClosestPoint(other.bounds.center);
        p.GetComponent<RRVehicleEffects>().EmitTireGrass(contact, .8f, 0);
        Hud.PlayContactSound(impact, contact, .7f);
        Hud.ShowStunt("CRYSTAL HIT");
    }
    // Includes a car already overlapping a crystal after a reload or fixture activation.
    private void OnTriggerStay2D(Collider2D other) => OnTriggerEnter2D(other);
    private void Update()
    {
        if (!recovering || Time.time < recoverAt) return;
        if (!useOriginalLavaRecovery) Player.ResetCar();
        recovering = false;
    }
}
