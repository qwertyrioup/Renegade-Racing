using System;
using System.Linq;
using UnityEngine;
namespace RR.Frontend
{
    [Serializable] public class ArtWheelArch {public float x,y,radius;}
    [Serializable] public class ModernVehicleVisual
    {
        public string id,bodyGfx;public int carType;public float width,height;
        public ArtWheelArch rear,front;public Sprite rearWheel,frontWheel;public GarageSkinArt[] bodies;
        public GarageSkinArt[] previews=Array.Empty<GarageSkinArt>();
        public bool assemblePreview;
        public Sprite Preview(string skin)=>assemblePreview?null:previews?.FirstOrDefault(b=>b.key==skin)?.sprite;
        public Sprite Body(string skin)=>bodies.FirstOrDefault(b=>b.key==skin)?.sprite;
        // Warp only the visual mesh. Arch edges/centres map to unchanged physics wheel centres/radii.
        public Vector2 Map(Vector2 p,Vector2 rearCentre,Vector2 frontCentre,float rr,float fr)
        {
            return Map(p, rearCentre, frontCentre, rr, fr, rear, front);
        }

        internal static Vector2 Map(Vector2 p, Vector2 rearCentre, Vector2 frontCentre,
            float rr, float fr, ArtWheelArch rear, ArtWheelArch front)
        {
            float[] from={rear.x-rear.radius,rear.x,rear.x+rear.radius,front.x-front.radius,front.x,front.x+front.radius};
            float[] to={rearCentre.x-rr,rearCentre.x,rearCentre.x+rr,frontCentre.x-fr,frontCentre.x,frontCentre.x+fr};
            int i=0;while(i<from.Length-2&&p.x>from[i+1])i++;
            float x=Mathf.LerpUnclamped(to[i],to[i+1],(p.x-from[i])/(from[i+1]-from[i]));
            float t=Mathf.Clamp01((p.x-rear.x)/(front.x-rear.x));
            float y=Mathf.Lerp(rearCentre.y,frontCentre.y,t)-(p.y-Mathf.Lerp(rear.y,front.y,t))*Mathf.Lerp(rr/rear.radius,fr/front.radius,t);
            return new Vector2(x,y);
        }
    }
    public class ModernVehicleVisualCatalog:ScriptableObject
    {
        public ModernVehicleVisual[] cars;public Material bodyMaterial;
        public ModernVehicleVisual Car(string id)=>cars.FirstOrDefault(c=>c.id==id||c.bodyGfx==id);
        public static ModernVehicleVisualCatalog Load()=>Resources.Load<ModernVehicleVisualCatalog>("RRFrontend/ModernVehicleVisuals");
    }
}
