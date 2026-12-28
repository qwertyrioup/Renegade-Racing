using System.Collections.Generic;
using UnityEngine;

// FlxBox2dMap activates b2BuoyancyEffect while a fixture overlaps the water polygon.
public class RRWaterVolume : MonoBehaviour
{
    public RRVehicleController player;
    public RRVehicleEffects effects;
    public float surfaceY, density, linearDrag, angularDrag;
    public Vector2 upwardGravity;

    private readonly HashSet<Collider2D> immersed = new HashSet<Collider2D>();
    private readonly List<Vector2> clipped = new List<Vector2>();

    public bool Contains(Collider2D shape) => immersed.Contains(shape);

    private void OnTriggerEnter2D(Collider2D shape)
    {
        if (!shape.attachedRigidbody || shape.isTrigger || !immersed.Add(shape)) return;
        bool wheel = shape == player.rear.collider || shape == player.front.collider;
        if (effects && (wheel || shape == player.chassis))
            effects.Splash(new Vector2(shape.bounds.center.x, surfaceY), wheel);
    }

    private void OnTriggerExit2D(Collider2D shape) => immersed.Remove(shape);

    private void FixedUpdate()
    {
        foreach (var shape in immersed)
        {
            if (!shape) continue;
            var body = shape.attachedRigidbody;
            if (!body || !body.IsAwake()) continue;
            float area;
            Vector2 centre;
            if (shape is CircleCollider2D circle) area = SubmergedCircle(circle, out centre);
            else if (shape is PolygonCollider2D polygon) area = SubmergedPolygon(polygon, out centre);
            else continue;
            float flashArea = area / RRVehicleController.AreaScale;
            if (flashArea < .01f) continue;

            float flashDensity = shape.density * RRVehicleController.AreaScale;
            bool wheel = shape == player.rear.collider || shape == player.front.collider;
            float liftFactor = flashDensity < .06f && wheel ? body.mass : flashDensity > .2f ? 2f : 1f;
            body.AddForceAtPosition(upwardGravity * (density * flashArea * liftFactor), centre);
            body.AddForceAtPosition(-body.GetPointVelocity(centre) * (linearDrag * flashArea), centre);
            body.AddTorque(-body.inertia / body.mass * flashArea * body.angularVelocity *
                Mathf.Deg2Rad * angularDrag);
        }
    }

    private float SubmergedCircle(CircleCollider2D shape, out Vector2 centre)
    {
        centre = shape.transform.TransformPoint(shape.offset);
        float r = shape.radius;
        float h = surfaceY - centre.y;
        if (h <= -r) return 0;
        if (h >= r) return Mathf.PI * r * r;
        float halfChord = Mathf.Sqrt(r * r - h * h);
        float area = r * r * (Mathf.Asin(h / r) + Mathf.PI / 2) + h * halfChord;
        centre.y -= (2f / 3f) * halfChord * halfChord * halfChord / area;
        return area;
    }

    private float SubmergedPolygon(PolygonCollider2D shape, out Vector2 centre)
    {
        clipped.Clear();
        Vector2[] vertices = shape == player.chassis ? player.car.vertices : shape.points;
        Vector2 previous = shape.transform.TransformPoint(vertices[vertices.Length - 1]);
        foreach (Vector2 vertex in vertices)
        {
            Vector2 current = shape.transform.TransformPoint(vertex);
            bool inside = current.y <= surfaceY;
            if (inside != (previous.y <= surfaceY))
                clipped.Add(Vector2.LerpUnclamped(previous, current,
                    (surfaceY - previous.y) / (current.y - previous.y)));
            if (inside) clipped.Add(current);
            previous = current;
        }
        centre = Vector2.zero;
        if (clipped.Count < 3) return 0;
        Vector2 origin = clipped[0];
        float signedTwiceArea = 0;
        for (int i = 1; i < clipped.Count - 1; i++)
        {
            Vector2 a = clipped[i] - origin;
            Vector2 b = clipped[i + 1] - origin;
            float cross = a.x * b.y - b.x * a.y;
            signedTwiceArea += cross;
            centre += cross * (a + b);
        }
        if (Mathf.Approximately(signedTwiceArea, 0)) return 0;
        centre = origin + centre / (3 * signedTwiceArea);
        return Mathf.Abs(signedTwiceArea) / 2;
    }
}
