using UnityEngine;

public class RRRedCanyonCourse : MonoBehaviour
{
    [System.Serializable] public class Gap { public float start,end; }
    [System.Serializable] public class StuntArea { public string id,kind; public float launch_x,landing_start,landing_end; public bool jump_input; }
    public RRCustomTrack track;
    public Gap[] gaps;
    public StuntArea[] stunts;
    public float bridgeFrom, bridgeTo, gapFrom=-1, gapTo=-1;
    public int FinishContacts { get; set; }
    public int CheckpointContacts { get; set; }
    public int ConeContacts => System.Array.FindAll(FindObjectsByType<RRTrafficCone>(FindObjectsSortMode.None),c=>c.MaterialSoundsPlayed>0 || c.KnockedOver).Length;
    public bool InGap(float x)=>GapAt(x)!=null;
    public Gap GapAt(float x)
    {
        if(gaps!=null)foreach(var gap in gaps)if(x>gap.start && x<gap.end)return gap;
        return gaps==null && gapFrom>=0 && x>gapFrom && x<gapTo ? new Gap{start=gapFrom,end=gapTo}:null;
    }
}

