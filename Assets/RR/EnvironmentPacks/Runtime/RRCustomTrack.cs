using System;
using UnityEngine;

[Serializable] public class RRCustomTrackData
{
    public int level_number;
    public string level_id, display_name, biome, difficulty, target_scene;
    public Terrain terrain;
    public Position start, finish;
    public Position[] checkpoints;
    public Coin[] coins;
    public Decoration[] decorations;
    public Puddle[] puddles;
    public Weather weather;
    [Serializable] public class Position { public string id; public float x; }
    [Serializable] public class Knot { public float x, y; }
    [Serializable] public class Terrain { public Knot[] knots; public float track_length_meters_approx; }
    [Serializable] public class Coin { public float x, height_above_ground_m_proposed; }
    [Serializable] public class Decoration { public string asset_id; public float x; }
    [Serializable] public class Puddle { public float from_x, to_x; }
    [Serializable] public class Weather { public float storm_intensity, fog_intensity, sand_haze; public string rain; }
}

// Isolated new-course geometry. Monotone Hermite tangents cannot overshoot a crest.
public class RRCustomTrack : MonoBehaviour
{
    public TextAsset design;
    public RRVehicleController player;
    public RRCameraAndHUD hud;
    public RRCustomTrackData Data { get; private set; }
    public int CheckpointsReached { get; private set; }
    public int PropContacts { get; set; }
    public int PuddleSplashes { get; set; }
    public float[] checkpointXs;
    public int finishCount;
    private void Awake() { Data = JsonUtility.FromJson<RRCustomTrackData>(design.text); }
    public void CrossCheckpoint(int index)
    {
        if (index != CheckpointsReached) return;
        CheckpointsReached++;
        float x = checkpointXs[index];
        float angle = Mathf.Atan2(Height(x + .2f) - Height(x - .2f), .4f) * Mathf.Rad2Deg;
        player.SetCheckpoint(new Vector2(x, Height(x) + .65f), angle);
        if (hud.hudSounds && hud.startGo) hud.hudSounds.PlayOneShot(hud.startGo, .35f);
        hud.ShowStunt("CHECKPOINT");
    }
    public float Height(float x) => Evaluate(Data.terrain.knots, x);
    public static float Evaluate(RRCustomTrackData.Knot[] p, float x)
    {
        if (x <= p[0].x) return p[0].y;
        if (x >= p[^1].x) return p[^1].y;
        int i = 0; while (i < p.Length - 2 && p[i + 1].x < x) i++;
        float h = p[i + 1].x - p[i].x, t = (x - p[i].x) / h;
        float Slope(int j) => (p[j + 1].y - p[j].y) / (p[j + 1].x - p[j].x);
        float Tangent(int j)
        {
            if (j == 0) return Slope(0);
            if (j == p.Length - 1) return Slope(j - 1);
            float a = Slope(j - 1), b = Slope(j);
            if (a * b <= 0) return 0;
            float ha = p[j].x - p[j - 1].x, hb = p[j + 1].x - p[j].x;
            float w1 = 2 * hb + ha, w2 = hb + 2 * ha;
            return (w1 + w2) / (w1 / a + w2 / b);
        }
        return (2*t*t*t-3*t*t+1)*p[i].y + (t*t*t-2*t*t+t)*h*Tangent(i)
            + (-2*t*t*t+3*t*t)*p[i+1].y + (t*t*t-t*t)*h*Tangent(i+1);
    }
}
