using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ConveyorBelt), typeof(MeshFilter), typeof(MeshRenderer))]
public class ConveyorBeltMesh : MonoBehaviour
{
    [SerializeField][Min(0.1f)] private float width = 1f;
    [SerializeField][Min(0.01f)] private float thickness = 0.2f;
    [SerializeField][Min(1)] private int segments = 30;

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();

    private Mesh mesh;

    private void Start()
    {
        BeltPath path = GetComponent<ConveyorBelt>().Path;
        if (path == null)
            return;

        float half = width / 2f;
        Vector2 topLeft = new Vector2(-half, 0f);
        Vector2 topRight = new Vector2(half, 0f);
        Vector2 bottomLeft = new Vector2(-half, -thickness);
        Vector2 bottomRight = new Vector2(half, -thickness);

        AddStrip(path, topLeft, topRight);
        AddStrip(path, topRight, bottomRight);
        AddStrip(path, bottomRight, bottomLeft);
        AddStrip(path, bottomLeft, topLeft);

        mesh = new Mesh { name = "ConveyorBelt" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void OnDestroy()
    {
        if (mesh != null)
            Destroy(mesh);
    }

    private void AddStrip(BeltPath path, Vector2 a, Vector2 b)
    {
        int first = vertices.Count;

        for (int i = 0; i <= segments; i++)
        {
            float distance = path.Length * i / segments;
            Vector3 point = path.GetPoint(distance);
            Vector3 right = Vector3.Cross(Vector3.up, path.GetDirection(distance)).normalized;

            vertices.Add(transform.InverseTransformPoint(point + right * a.x + Vector3.up * a.y));
            vertices.Add(transform.InverseTransformPoint(point + right * b.x + Vector3.up * b.y));
            uvs.Add(new Vector2(0f, distance));
            uvs.Add(new Vector2(1f, distance));

            if (i == segments)
                break;

            int n = first + i * 2;
            triangles.Add(n);
            triangles.Add(n + 2);
            triangles.Add(n + 1);
            triangles.Add(n + 1);
            triangles.Add(n + 2);
            triangles.Add(n + 3);
        }
    }
}