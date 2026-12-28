using System;
using System.Linq;
using UnityEngine;
namespace RR.Frontend
{
    [Serializable] public class PremiumReviewSkin
    {
        public string id;public Sprite assembled,body,rear,front,fallback;
        public Vector2 rearCenter,frontCenter,cropOrigin;public float rearRadius,frontRadius;
    }
    [Serializable] public class PremiumReviewCar
    {
        public string id;public float width,height;public PremiumReviewSkin[] skins;
        public Sprite fallbackBody;public string fallbackQuality;public bool fallbackBaked;
        public PremiumReviewSkin Skin(string key)=>skins.FirstOrDefault(s=>s.id==key);
    }
    // Editor staging asset; deliberately not a Resources catalog or a premium race prefab.
    public class PremiumSevenArtCatalog:ScriptableObject
    {
        public PremiumReviewCar[] cars;public Material bodyMaterial;
        public PremiumReviewCar Car(string id)=>cars.FirstOrDefault(c=>c.id==id);
    }
}
