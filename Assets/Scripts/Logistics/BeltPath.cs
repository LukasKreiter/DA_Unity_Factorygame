using UnityEngine;

public class BeltPath
{
    private readonly Vector3[] points;
    private readonly Vector3[] directions;
    private readonly float[] distances;

    public float Length => distances[distances.Length - 1];

    public BeltPath(Vector3 start, Vector3 startDirection, Vector3 end, Vector3 endDirection, int segments = 30)
    {
        float handle = Vector3.Distance(start, end) * 0.4f;
        Vector3 startHandle = start + startDirection * handle;
        Vector3 endHandle = end + endDirection * handle;

        points = new Vector3[segments + 1];
        directions = new Vector3[segments + 1];
        distances = new float[segments + 1];

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float u = 1f - t;

            points[i] = u * u * u * start
                      + 3f * u * u * t * startHandle
                      + 3f * u * t * t * endHandle
                      + t * t * t * end;

            directions[i] = (u * u * (startHandle - start)
                           + 2f * u * t * (endHandle - startHandle)
                           + t * t * (end - endHandle)).normalized;

            if (i > 0)
                distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }
    }

    public Vector3 GetPoint(float distance)
    {
        int i = FindSegment(distance, out float t);
        return Vector3.Lerp(points[i], points[i + 1], t);
    }

    public Vector3 GetDirection(float distance)
    {
        int i = FindSegment(distance, out float t);
        return Vector3.Lerp(directions[i], directions[i + 1], t).normalized;
    }

    private int FindSegment(float distance, out float t)
    {
        int i = 0;
        while (i < distances.Length - 2 && distances[i + 1] < distance)
            i++;

        t = Mathf.InverseLerp(distances[i], distances[i + 1], distance);
        return i;
    }
}
