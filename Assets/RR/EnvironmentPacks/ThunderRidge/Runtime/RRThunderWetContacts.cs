using UnityEngine;

// Small tire spray and the existing wet-contact cue, without flat splash-card
// animations stamped over the road. Does not change traction or vehicle forces.
public sealed class RRThunderWetContacts : MonoBehaviour
{
    public RRCustomTrack track;
    public int ContactCount { get; private set; }
    private float nextContact;
    private void LateUpdate()
    {
        var player=track.player;
        if(!player.Grounded || Time.time<nextContact || player.body.linearVelocity.magnitude<1)return;
        foreach(var basin in track.Data.puddles)
        {
            float x=player.body.position.x;
            if(x<basin.from_x || x>basin.to_x)continue;
            nextContact=Time.time+.3f;ContactCount++;track.PuddleSplashes++;
            var effects=player.GetComponent<RRVehicleEffects>();
            effects.EmitTireGrass(player.rear.Body.position+Vector2.down*player.rear.collider.radius,.2f,0);
            if(effects.splashSmall)effects.effectsSound.PlayOneShot(effects.splashSmall,.12f);
            break;
        }
    }
}
