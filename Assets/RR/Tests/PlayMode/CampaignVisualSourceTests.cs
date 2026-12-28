using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class CampaignVisualSourceTests
{
    [UnityTest]
    public IEnumerator EveryLevelUsesOriginalSceneryFramesAndVectorFills()
    {
        int[] menuByXml = { 0, 1, 2, 7, 8, 11, 14, 6, 12, 16, 3, 9, 15, 4, 13, 17, 5, 10, 18 };
        var sizes = new Dictionary<string, float> { ["mudTerrain"] = 512, ["grassTerrain"] = 512,
            ["asphaltTerrain"] = 512, ["snowTerrain"] = 512, ["caveTexture"] = 700,
            ["brickTexture"] = 256, ["meshFence"] = 128 };
        for (int level = 1; level <= 18; level++)
        {
            yield return SceneManager.LoadSceneAsync($"Level{level:00}");
            int index = System.Array.IndexOf(menuByXml, level);
            var xml = XDocument.Load(Directory.GetFiles("OriginalFlash/Extracted/binaryData", $"*_Game.Registry__level_{index}.bin").Single()).Root;
            float origin = (float)xml.Element("objects").Element("playerCar").Attribute("y");
            var available = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).ToList();
            foreach (var s in xml.Element("sprites").Elements().Where(s => (string)s.Attribute("className") is "sprite" or "flag"))
            {
                string gfx = (string)s.Attribute("gfx");
                if (string.IsNullOrEmpty(gfx) || gfx is "background4d" or "lampostLight" || ((level == 1 || level >= 4) && gfx is "duck" or "trafficCone")) continue;
                float w = (float)s.Attribute("width"), h = (float)s.Attribute("height");
                float gh = (float?)s.Attribute("gfxHeight") ?? h, gw = (float?)s.Attribute("gfxWidth") ?? w;
                float renderedHeight = w / gw * gh;
                var centre = new Vector2((float)s.Attribute("x"), origin - (float)s.Attribute("y") - (renderedHeight - h) / 2) / 100;
                var r = available.Where(r => r.name.StartsWith(gfx + " ")).OrderBy(r => Vector2.Distance(r.transform.position, centre)).First();
                available.Remove(r);
                string label = "Level " + level + " " + r.name;
                Assert.That(Vector2.Distance(r.transform.position, centre), Is.LessThan(.001f), label + " centre");
                var size = r.sprite.rect.size / r.sprite.pixelsPerUnit;
                Assert.That(size.x * Mathf.Abs(r.transform.lossyScale.x), Is.EqualTo(w / 100).Within(.001f), label + " width");
                Assert.That(size.y * Mathf.Abs(r.transform.lossyScale.y), Is.EqualTo(renderedHeight / 100).Within(.001f), label + " uniform source scale");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(r.transform.eulerAngles.z, -(float)s.Attribute("angle"))), Is.LessThan(.01f), label + " angle");
                Assert.That(r.flipX ^ r.transform.lossyScale.x < 0, Is.EqualTo((bool)s.Attribute("reverse")), label + " facing");
                string[] anim = ((string)s.Attribute("animationSettings") ?? "").Split(',');
                int frame = anim.Length > 2 ? int.Parse(anim[2]) : 0;
                if (r.sprite.name.StartsWith(gfx + "-")) Assert.That(r.sprite.name, Is.EqualTo(gfx + "-" + frame), label + " selected atlas cell");
            }
            var polygons = xml.Element("objects").Elements("vectorTerrain").Concat(xml.Element("sprites").Elements("vectorSprite")).ToArray();
            foreach (Transform tile in GameObject.Find("Terrain - ALL solid original road polygons").transform)
            {
                if (!tile.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                int polygon = int.Parse(tile.name.Split(' ')[0].Substring(8)) - 1;
                var source = polygons[polygon];
                var material = tile.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.That(material.shader.isSupported, Is.True);
#if UNITY_EDITOR
                Assert.That(UnityEditor.ShaderUtil.ShaderHasError(material.shader), Is.False, material.name);
#endif
                string gfx = (string)source.Attribute("gfx");
                string edgeTextures = (string)source.Attribute("lineTextures") ?? "";
                if (((float?)source.Attribute("lineSize") ?? 0) > 0 && !string.IsNullOrEmpty(edgeTextures))
                {
                    var edges = tile.GetComponentsInChildren<LineRenderer>();
                    Assert.That(edges.Length, Is.GreaterThan(0), "Level " + level + " missing authored road edge");
                    foreach (var edge in edges)
                    {
                        Assert.That(edge.widthMultiplier, Is.EqualTo((float)source.Attribute("lineSize") / 100).Within(.0001f));
                        var edgeTexture = edge.sharedMaterial.mainTexture;
                        Assert.That(edgeTexture.width / (float)edgeTexture.height, Is.EqualTo(16).Within(.01f),
                            "Road edges must use the separate 512x32 strips, including snow.");
                        string authored = edge.gameObject.name.Split(' ').Last();
                        Assert.That(edgeTextures.Split(','), Does.Contain(authored), "Unrelated grass/asphalt edge substituted");
                    }
                }
                if (string.IsNullOrEmpty(gfx))
                {
                    Assert.That(material.shader.name, Is.EqualTo("RR/SourceVectorFill"), "Untextured Flash vectors must retain their color fill.");
                    Assert.That(material.GetFloat("_StopCount"), Is.EqualTo(((string)source.Attribute("fillColors")).Split(',').Length));
                }
                else
                {
                    float dimension = sizes[gfx];
                    Vector3 v = filter.sharedMesh.vertices[0];
                    Vector2 uv = filter.sharedMesh.uv[0];
                    Assert.That(uv.x, Is.EqualTo(v.x * 100 / dimension).Within(.0001f), "Level " + level + " source texture width");
                    Assert.That(uv.y, Is.EqualTo(1 - (origin - v.y * 100) / dimension).Within(.0001f), "Level " + level + " seamless bitmap origin");
                }
            }
            yield return null;
            CampaignAcceptanceTests.CaptureWorld(level, "world-repaired-grid");
        }
    }
}
