using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class CampaignRaceTests
{
    public static int[] Levels = new[] { 1 }.Concat(Enumerable.Range(5, 14)).ToArray();

    [UnityTest, Timeout(180000), Explicit("Long controls-only campaign traversal. Does not move the player or finish trigger.")]
    public IEnumerator DriveCampaignFromStartingGrids([ValueSource(nameof(Levels))] int level)
    {
        Directory.CreateDirectory("Diagnostics/CampaignRoutes");
        var report = new StringBuilder("# Controls-only campaign traversal\n\nThe driver uses accelerator, tilt and jump inputs. It never moves the player, checkpoints, terrain or finish trigger. A stalled driver does not by itself prove a course is impossible.\n\n| Level | Finish crossed | Furthest x | Elapsed simulation seconds |\n|---|---|---|---|\n");
        if (level != 1 && File.Exists("Diagnostics/CAMPAIGN_ROUTE_TESTS.md")) report = new StringBuilder(File.ReadAllText("Diagnostics/CAMPAIGN_ROUTE_TESTS.md"));
        bool completed = false;
        try
        {
            {
                Time.timeScale = 1;
                yield return SceneManager.LoadSceneAsync($"Level{level:00}");
                var player = Object.FindAnyObjectByType<RRVehicleController>();
                yield return new WaitUntil(() => player.RaceStarted);
                Time.timeScale = 8;
                float furthest = player.body.position.x;
                int stalled = 0;
                int lastJump = -100;
                float lastX = furthest;
                var guide = level == 10 ? new RecordingRouteGuide(player) : null;
                bool naturalLaunches = level is 1 or 11 or 17 or 18;
                int bestGuideSample = 0;
                var trace = new StringBuilder("time,x,y,angle,speed,grounded,finished,referenceFrame,reverseInput\n");
                RRMobileControls.Accelerate = true;
                int tick;
                for (tick = 0; tick < 21000 && !player.RaceFinished; tick++)
                {
                    if (player.body.position.x > furthest + .05f) { furthest = player.body.position.x; stalled = 0; }
                    else stalled++;
                    if (lastX - player.body.position.x > 5)
                    {
                        stalled = 0; // Allow a real checkpoint recovery and another approach.
                        guide?.Reset();
                    }
                    lastX = player.body.position.x;
                    if (guide != null && tick % 6 == 0)
                    {
                        guide.Update(player.body.position);
                        if (guide.Sample > bestGuideSample + 5) { bestGuideSample = guide.Sample; stalled = 0; }
                    }
                    RRMobileControls.Brake = guide != null && guide.Reverse;
                    RRMobileControls.Accelerate = !RRMobileControls.Brake;
                    // Keep the car aligned with the direction of flight, without opposing grounded loops.
                    float target = player.body.linearVelocity.sqrMagnitude > .04f
                        ? Mathf.Atan2(player.body.linearVelocity.y, player.body.linearVelocity.x) * Mathf.Rad2Deg : player.body.rotation;
                    var landing = RoadBelow(player.body.position + Vector2.up);
                    if (!player.Grounded && Mathf.Abs(Mathf.DeltaAngle(0, player.body.rotation)) < 75 &&
                        player.body.linearVelocity.y < 0 && landing.collider && landing.distance < 2)
                        target = Mathf.Atan2(-landing.normal.x, landing.normal.y) * Mathf.Rad2Deg;
                    if (player.Grounded && SurfaceAngle(player, out float roadAngle)) target = roadAngle;
                    if (guide != null && !player.Grounded) target = guide.Heading;
                    float error = Mathf.DeltaAngle(player.body.rotation + player.body.angularVelocity * .12f, target);
                    bool steer = !player.Grounded || !naturalLaunches;
                    RRMobileControls.TiltLeft = steer && error > 12;
                    RRMobileControls.TiltRight = steer && error < -12;
                    if (player.Grounded && !RRMobileControls.Brake && tick - lastJump > 80)
                    {
                        var origin = player.body.position + Vector2.up;
                        var ground = RoadBelow(origin);
                        var ahead = RoadBelow(origin + Vector2.right * .8f);
                        bool flatApproach = Mathf.Abs(Mathf.DeltaAngle(0, player.body.rotation)) < 45;
                        bool abruptRise = ahead.collider && ahead.point.y - ground.point.y > .3f &&
                            Vector2.Dot(ground.normal, ahead.normal) < .85f;
                        bool abruptDrop = ahead.collider && ground.point.y - ahead.point.y > .5f;
                        bool obstacle = flatApproach && ground.collider && (!ahead.collider || abruptRise || abruptDrop);
                        // Losing the previous best x is not the same as being physically stuck.
                        // Repeatedly jumping during a moving run-up invalidates a climb attempt.
                        bool stuck = stalled > 90 && Mathf.Abs(player.body.linearVelocity.x) < .5f;
                        // The first Level 1 ramp already launches the car. Jump adds a
                        // backwards normal component and shortens that particular crossing.
                        if ((guide == null && !naturalLaunches && obstacle) || stuck)
                        {
                            RRMobileControls.RequestJump();
                            lastJump = tick;
                        }
                    }
                    if (tick % 60 == 0)
                        trace.AppendLine(System.FormattableString.Invariant($"{tick / 60f:F2},{player.body.position.x:F3},{player.body.position.y:F3},{player.body.rotation:F1},{player.body.linearVelocity.magnitude:F3},{player.Grounded},{player.RaceFinished},{guide?.Sample ?? -1},{RRMobileControls.Brake}"));
                    if (stalled > 2400) break;
                    yield return new WaitForFixedUpdate();
                }
                completed = player.RaceFinished;
                CampaignAcceptanceTests.CaptureWorld(level, player.RaceFinished ? "finish" : "route-stall");
                report.AppendLine($"| {level} | {player.RaceFinished} | {furthest:F2} | {tick / 60f:F1} |");
                File.WriteAllText($"Diagnostics/CampaignRoutes/Level{level:00}.csv", trace.ToString());
                File.WriteAllText("Diagnostics/CAMPAIGN_ROUTE_TESTS.md", report.ToString());
                if (completed)
                {
                    var hud = Camera.main.GetComponent<RRCameraAndHUD>();
                    float deadline = Time.time + 12;
                    while (!hud.finished && Time.time < deadline) yield return new WaitForFixedUpdate();
                    Assert.That(hud.finished, Is.True, "Finish results must open after crossing the finish line.");
                    Assert.That(hud.music.clip.name, Is.EqualTo("levelCompleteMusic"));
                    Assert.That(hud.music.loop, Is.False);
                }
                RRMobileControls.Accelerate = RRMobileControls.Brake = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
                RRMobileControls.ConsumeJump();
            }
        }
        finally
        {
            Time.timeScale = 1;
            RRMobileControls.Accelerate = RRMobileControls.Brake = RRMobileControls.TiltLeft = RRMobileControls.TiltRight = false;
            RRMobileControls.ConsumeJump();
        }
        Assert.That(completed, Is.True, "See Diagnostics/CAMPAIGN_ROUTE_TESTS.md and route traces for unresolved course traversal.");
    }

    // Test driver only. Source positions are observations used to choose keyboard-equivalent
    // inputs. They are never assigned to a player transform, velocity or physics parameter.
    private sealed class RecordingRouteGuide
    {
        private readonly Vector2[] points;
        private readonly RRReplayFrame[] frames;
        public int Sample { get; private set; }
        public float Heading => -frames[Sample].angle;
        public bool Reverse { get; private set; }
        private bool findStart = true;
        public void Reset() { findStart = true; Sample = 0; }

        public RecordingRouteGuide(RRVehicleController player)
        {
            var rival = Object.FindObjectsByType<RRReplayGhost>(FindObjectsSortMode.None)
                .OrderBy(g => JsonUtility.FromJson<RRReplayData>(g.recording.text).name == player.car.name ? -10000 :
                    Mathf.Abs(g.bodyWidthPixels - player.car.width) + Mathf.Abs(g.bodyHeightPixels - player.car.height))
                .First();
            frames = JsonUtility.FromJson<RRReplayData>(rival.recording.text).frames;
            points = frames.Select(f => new Vector2((f.x + rival.bodyWidthPixels / 2) / 100,
                (rival.originY - f.y - rival.bodyHeightPixels / 2) / 100)).ToArray();
        }

        public void Update(Vector2 position)
        {
            float best = float.PositiveInfinity;
            int closest = Sample;
            int first = findStart ? 0 : Sample;
            int last = findStart ? frames.Length - 6 : Mathf.Min(frames.Length - 6, Sample + 200);
            for (int i = first; i < last; i++)
            {
                if ((frames[i].state & (1 << 6)) != 0) continue; // Do not imitate a recorded recovery.
                Vector2 delta = points[i + 5] - points[i];
                if (delta.sqrMagnitude < .09f || delta.sqrMagnitude > 100) continue;
                float score = (points[i] - position).sqrMagnitude;
                if (score > best) continue;
                best = score;
                closest = i;
            }
            if (!findStart && best > 100) { Reset(); Update(position); return; }
            findStart = false;
            Sample = Mathf.Min(closest + (best < .49f ? 1 : 0), frames.Length - 6);
            Vector2 movement = points[Sample + 5] - points[Sample];
            var axis = new Vector2(Mathf.Cos(Heading * Mathf.Deg2Rad), Mathf.Sin(Heading * Mathf.Deg2Rad));
            Reverse = Vector2.Dot(axis, movement) < 0;
        }
    }

    private static RaycastHit2D RoadBelow(Vector2 origin)
    {
        foreach (var hit in Physics2D.RaycastAll(origin, Vector2.down, 3))
            if (!hit.collider.isTrigger && hit.collider.transform.parent &&
                hit.collider.transform.parent.name == "Terrain - ALL solid original road polygons") return hit;
        return default;
    }

    private static bool SurfaceAngle(RRVehicleController player, out float angle)
    {
        var contacts = new ContactPoint2D[8];
        foreach (var wheel in new[] { player.front.collider, player.rear.collider })
        {
            int count = wheel.GetContacts(contacts);
            for (int i = 0; i < count; i++)
            {
                var contact = contacts[i];
                var surface = contact.collider == wheel ? contact.otherCollider : contact.collider;
                if (!surface || surface.attachedRigidbody || !contact.enabled) continue;
                angle = Mathf.Atan2(-contact.normal.x, contact.normal.y) * Mathf.Rad2Deg;
                return true;
            }
        }
        angle = 0;
        return false;
    }
}
