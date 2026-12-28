using UnityEngine;

// Authored scenery has no solid blocking fixture. Contact reacts locally.
public class RRCustomProp : MonoBehaviour
{
    public RRCustomTrack track;
    public bool breakable;
    private bool hit;
    private void OnTriggerEnter2D(Collider2D other)
    {
        if(hit || other!=track.player.chassis) return;
        hit=true; track.PropContacts++;
        var effects=track.player.GetComponent<RRVehicleEffects>();
        Vector2 point=other.ClosestPoint(transform.position);
        effects.EmitTireGrass(point,.7f,0);
        if(effects.spinSound) effects.effectsSound.PlayOneShot(effects.spinSound,.25f);
        if(!breakable)return;
        var art=GetComponent<SpriteRenderer>();
        var debris=new GameObject("Custom prop contact debris").AddComponent<SpriteRenderer>();
        debris.sprite=art.sprite;debris.sortingOrder=art.sortingOrder;debris.transform.SetPositionAndRotation(transform.position,transform.rotation);
        debris.transform.localScale=transform.lossyScale;
        var body=debris.gameObject.AddComponent<Rigidbody2D>();body.gravityScale=.5f;body.linearVelocity=new Vector2(2,2);body.angularVelocity=-140;
        Destroy(debris.gameObject,1.2f);art.enabled=false;
    }
}
