using UnityEngine;

public sealed class RRFirstShaftMinecart : MonoBehaviour
{
    public RRCustomTrack track;
    public AudioClip cue;

    private Rigidbody2D thrownCart;

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = track.player;
        if (thrownCart || (other != player.chassis && other != player.front.collider && other != player.rear.collider)) return;
        track.PropContacts++;
        var position = GetComponent<Collider2D>().ClosestPoint(other.attachedRigidbody.worldCenterOfMass);
        var effects = player.GetComponent<RRVehicleEffects>();
        effects.EmitTireGrass(position, .8f, 0);
        track.hud.PlayContactSound(cue, position, .65f);
        GetComponent<Collider2D>().enabled = false;
        thrownCart = gameObject.AddComponent<Rigidbody2D>();
        thrownCart.gravityScale = .7f;
        thrownCart.linearVelocity = new Vector2(Mathf.Sign(other.attachedRigidbody.linearVelocity.x) * 2.2f, 2.7f);
        thrownCart.angularVelocity = -105;
        Destroy(gameObject, 1.6f);
    }
}
