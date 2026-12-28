using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

internal static class RRFlashLevelSource
{
    private const string DirectoryPath = "OriginalFlash/Extracted/binaryData";
    private static readonly int[] MenuLevelByXmlIndex = { 0, 1, 2, 7, 8, 11, 14, 6, 12, 16, 3, 9, 15, 4, 13, 17, 5, 10, 18 };

    internal static XElement Open(int level)
    {
        if (level < 1 || level > 18) throw new ArgumentOutOfRangeException(nameof(level));
        int xmlIndex = Array.IndexOf(MenuLevelByXmlIndex, level);
        return XDocument.Load(Directory.GetFiles(DirectoryPath, $"*_Game.Registry__level_{xmlIndex}.bin").Single()).Root;
    }

    internal static RRPoint Point(XElement item) =>
        new RRPoint { x = (float)item.Attribute("x"), y = (float)item.Attribute("y") };

    internal static RRLevelData Read(int level, XElement xml)
    {
        var objects = xml.Element("objects");
        var sprites = xml.Element("sprites");
        var exit = xml.Element("box2dShapes").Elements("forceShape")
            .First(e => (string)e.Attribute("userData") == "exit");
        return new RRLevelData
        {
            index = level,
            title = (string)xml.Attribute("title"),
            gravity = (float)xml.Attribute("gravityY"),
            spawn = Point(objects.Element("playerCar")),
            finish = Point(exit),
            coins = objects.Elements("coin").Select(Point).ToArray(),
            terrain = objects.Elements("vectorTerrain").Concat(sprites.Elements("vectorSprite")).Select(Terrain).ToArray(),
            scenery = sprites.Elements().Where(e => e.Attribute("gfx") != null &&
                (string)e.Attribute("className") is "sprite" or "flag").Select(Scenery).ToArray()
        };
    }

    private static RRTerrain Terrain(XElement element)
    {
        var points = new[] { Point(element) }.Concat(element.Elements("node").Select(Point)).ToArray();
        if (points.Length > 1 && points[0].x == points[^1].x && points[0].y == points[^1].y)
            Array.Resize(ref points, points.Length - 1);
        return new RRTerrain
        {
            visualOnly = element.Name.LocalName == "vectorSprite",
            layer = (string)element.Attribute("layer"),
            gfx = (string)element.Attribute("gfx"),
            lineSize = (float?)element.Attribute("lineSize") ?? 0,
            friction = (float?)element.Attribute("friction") ?? .5f,
            lineTextures = ((string)element.Attribute("lineTextures") ?? "").Split(','),
            tint = Tint(element),
            points = points
        };
    }

    private static RRScenery Scenery(XElement element)
    {
        var sequence = ((string)element.Attribute("animationSettings") ?? "").Split(',');
        int frame = 0;
        if (sequence.Length > 2) int.TryParse(sequence[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame);
        RRFlashVisuals.SceneryLayout(element, 0, out var centre, out var size);
        return new RRScenery
        {
            gfx = (string)element.Attribute("gfx"),
            layer = (string)element.Attribute("layer"),
            x = (float)element.Attribute("x"),
            y = -centre.y * 100,
            width = size.x * 100,
            height = size.y * 100,
            angle = (float?)element.Attribute("angle") ?? 0,
            reverse = (bool?)element.Attribute("reverse") ?? false,
            tint = Tint(element),
            variant = frame
        };
    }

    internal static Color Tint(XElement element)
    {
        var value = (string)element.Attribute("color");
        Color tint = Color.white;
        if (!string.IsNullOrEmpty(value) && value.StartsWith("0x") && value.Length is 8 or 10 &&
            ColorUtility.TryParseHtmlString("#" + value.Substring(value.Length == 10 ? 4 : 2), out var rgb))
            tint = rgb;
        tint.a = (float?)element.Attribute("alpha") ?? 1;
        return tint;
    }

    internal static string DecodeReplay(XElement rival, int variant)
    {
        var compressed = Convert.FromBase64String((string)rival.Attribute("raceRecording" + variant));
        using var stream = new MemoryStream(compressed, 2, compressed.Length - 6);
        using var decoder = new DeflateStream(stream, CompressionMode.Decompress);
        using var output = new MemoryStream();
        decoder.CopyTo(output);
        byte[] bytes = output.ToArray();
        int stride = bytes[0];
        if (stride is not (7 or 8) || (bytes.Length - 1) % stride != 0)
            throw new InvalidDataException("Unexpected Flash replay frame format.");
        var frames = new RRReplayFrame[(bytes.Length - 1) / stride];
        for (int i = 0, offset = 1; i < frames.Length; i++, offset += stride)
        {
            int wheels = bytes[offset + 4];
            frames[i] = new RRReplayFrame
            {
                x = (bytes[offset] << 8) | bytes[offset + 1],
                y = (bytes[offset + 2] << 8) | bytes[offset + 3],
                rear = wheels >> 4,
                front = wheels & 15,
                angle = bytes[offset + 5] * (360f / 255f),
                state = bytes[offset + stride - 1]
            };
        }
        return JsonUtility.ToJson(new RRReplayData
        {
            name = (string)rival.Attribute("name"),
            carType = (int)rival.Attribute("carType"),
            frameRate = 10,
            frames = frames
        });
    }
}
