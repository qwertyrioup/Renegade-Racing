using System;
using System.Linq;
using UnityEngine;
namespace RR.Frontend {
    public class GarageAssets : ScriptableObject
    {
        public Font font;
        public TMPro.TMP_FontAsset titleFont, bodyFont;
        public Sprite coinIcon;
        public Sprite equippedIcon;
        public Sprite buttonFace;
        public Texture2D garageWall;
        public Sprite blueBackdrop, carCard, selectedCard, greenBuy, statGradient, originalLogo, raceFlag;
        public Sprite detailPanel;
        public AudioClip titleMusic;
        public GarageArtEntry[] cars = Array.Empty<GarageArtEntry>();
        public GarageSkinArt[] skins = Array.Empty<GarageSkinArt>();
        // Menu preview bindings; aligned Style A bodies/wheels come from modernVisuals.
        public GarageSkinArt[] garagePreviews = Array.Empty<GarageSkinArt>();
        public ModernVehicleVisualCatalog modernVisuals;
        public bool HasCompositePreview(string car,string skin)=>modernVisuals?.Car(car)?.Preview(skin)||(!(modernVisuals&&modernVisuals.Car(car)?.Body(skin))&&garagePreviews.Any(s=>s.key==GarageCatalog.SkinKey(car,skin)&&s.sprite));
        public Sprite PreviewSkin(string car,string skin)=>modernVisuals?.Car(car)?.Preview(skin)??modernVisuals?.Car(car)?.Body(skin)??garagePreviews.FirstOrDefault(s=>s.key==GarageCatalog.SkinKey(car,skin))?.sprite??Skin(car,skin);
        public GarageArtEntry Car(string id) => cars.FirstOrDefault(c => c.id == id);
        public Sprite Skin(string car, string skin) => skins.FirstOrDefault(s => s.key == GarageCatalog.SkinKey(car, skin))?.sprite ?? Car(car)?.originalPaints.FirstOrDefault(p=>p.key==skin)?.sprite ?? (skin == "default" ? Car(car)?.body : null);
    }
}
