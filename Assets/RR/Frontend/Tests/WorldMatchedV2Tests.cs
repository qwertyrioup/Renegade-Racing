using NUnit.Framework;
using RR.Frontend;
using UnityEngine;

public class WorldMatchedV2Tests
{
    [Test] public void AllTwelveCarsUseWorldMatchedBodiesWheelsAndSixBakedPreviews()
    {
        var catalog=GarageCatalog.Load();var art=Resources.Load<GarageAssets>("RRFrontend/GarageAssets");
        Assert.AreEqual(12,art.modernVisuals.cars.Length);
        foreach(var c in catalog.original_cars)
        {
            var model=art.modernVisuals.Car(c.id);Assert.NotNull(model,c.id);
            Assert.AreEqual(c.id!="morris"&&c.id!="littlefoot",model.assemblePreview,"Use corrected assembly for restyled cars with bad source preview wheels: "+c.id);
            Assert.AreEqual(6,model.previews.Length);Assert.AreEqual(6,model.bodies.Length);
            foreach(var s in c.skins)
            {
                Assert.AreEqual(!model.assemblePreview,art.HasCompositePreview(c.id,s.id));
                var supplied=System.Array.Find(model.previews,p=>p.key==s.id).sprite;
                Assert.NotNull(supplied);Assert.AreNotSame(model.Body(s.id),supplied);
                Assert.AreSame(model.assemblePreview?model.Body(s.id):supplied,art.PreviewSkin(c.id,s.id));
#if UNITY_EDITOR
                Assert.AreEqual("Assets/RR/Cars/Game/Original/Skins/"+c.id+"/"+s.id+".png",UnityEditor.AssetDatabase.GetAssetPath(model.Body(s.id)));
                Assert.AreEqual("Assets/RR/Cars/Garage/Original/"+c.id+"/"+s.id+".png",UnityEditor.AssetDatabase.GetAssetPath(supplied));
#endif
            }
#if UNITY_EDITOR
            Assert.AreEqual("Assets/RR/Cars/Game/Original/Wheels/"+c.id+"/rear.png",UnityEditor.AssetDatabase.GetAssetPath(model.rearWheel.texture));
            Assert.AreEqual("Assets/RR/Cars/Game/Original/Wheels/"+c.id+"/front.png",UnityEditor.AssetDatabase.GetAssetPath(model.frontWheel.texture));
#endif
        }
    }
}
