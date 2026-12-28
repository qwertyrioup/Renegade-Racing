using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class SceneryPlacementTests
{
    [UnityTest]
    public IEnumerator LevelOneTreesPolesAndCablesMatchOriginalFrames()
    {
        yield return SceneManager.LoadSceneAsync("Level01");
        var xml = XDocument.Load("OriginalFlash/Extracted/binaryData/1756_Game.Registry__level_1.bin").Root;
        float origin = (float)xml.Element("objects").Element("playerCar").Attribute("y");
        var available = new List<SpriteRenderer>(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None));
        foreach (var source in xml.Element("sprites").Elements().Where(e =>
            (string)e.Attribute("gfx") is "trees" or "telephonePole" or "telephoneCables"))
        {
            string gfx = (string)source.Attribute("gfx");
            float nativeHeight = (float)source.Attribute("width") / (float)source.Attribute("gfxWidth") * (float)source.Attribute("gfxHeight");
            Vector2 expected = new Vector2((float)source.Attribute("x"), origin - (float)source.Attribute("y") - (nativeHeight - (float)source.Attribute("height")) / 2) / 100;
            var renderer = available.Where(r => r.name.StartsWith(gfx + " "))
                .OrderBy(r => Vector2.Distance(r.transform.position, expected)).First();
            available.Remove(renderer);
            Assert.That(Vector2.Distance(renderer.transform.position, expected), Is.LessThan(.001f), renderer.name);
            Vector2 size = renderer.sprite.rect.size / renderer.sprite.pixelsPerUnit;
            Assert.That(size.x * Mathf.Abs(renderer.transform.lossyScale.x), Is.EqualTo((float)source.Attribute("width") / 100).Within(.001f), renderer.name + " frame width");
            Assert.That(size.y * Mathf.Abs(renderer.transform.lossyScale.y), Is.EqualTo(nativeHeight / 100).Within(.001f), renderer.name + " frame height");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(renderer.transform.eulerAngles.z, -(float)source.Attribute("angle"))), Is.LessThan(.01f));
            Assert.That(renderer.flipX ^ renderer.transform.lossyScale.x < 0, Is.EqualTo((bool)source.Attribute("reverse")));
            var animation = ((string)source.Attribute("animationSettings") ?? "").Split(',');
            int frame = animation.Length > 2 ? int.Parse(animation[2]) : 0;
            Assert.That(renderer.sprite.name, Is.EqualTo(gfx + "-" + frame));
        }
        var camera = Camera.main;
        camera.GetComponent<RRCameraAndHUD>().enabled = false;
        var views = new[] { new Vector3(7.87f, 1.4f, -10), new Vector3(18.15f, 1.5f, -10),
            new Vector3(161.5f, 3.3f, -10), new Vector3(235.34f, 10.5f, -10) };
        for (int i = 0; i < views.Length; i++)
        {
            camera.transform.position = views[i];
            camera.orthographicSize = i == 2 ? 4.1f : 2.6f;
            yield return null;
            CampaignAcceptanceTests.CaptureWorld(1, "scenery-fixed-" + i);
        }
    }
}
