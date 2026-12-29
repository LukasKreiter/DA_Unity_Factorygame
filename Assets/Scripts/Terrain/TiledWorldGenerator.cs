using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(NoiseSystem))]
public class TiledWorldGenerator : MonoBehaviour
{
    [Header("Tile Settings")]
    [Min(0.01f)]
    public float chunkSize = 12.5f;

    [Tooltip("Tile count")]
    [Min(1)]
    public int tilesX = 4;
    [Min(1)]
    public int tilesY = 4;

    [Min(1)]
    public int verticesPerUnit = 32;

    [Header("Noise Domain")]
    [Min(0.01f)]
    public float noiseDomainSize = 50f;

    [Header("Height Settings")]
    public float heightMultiplier = 3f;

    [Header("Rendering")]
    public Material material;

    private NoiseSystem noiseSystem;

    private TerrainTile[,] tiles;
    private List<GameObject> tileObjects = new List<GameObject>();
    private List<Mesh> tileMeshes = new List<Mesh>();

    // prevents a tile the gpu cant hold
    const int MaxEdgeVertices = 4096;

    // vertices along one edge of a tile, derived from world-space density
    public int EdgeVertexCount
    {
        get
        {
            int res = Mathf.RoundToInt(chunkSize * verticesPerUnit) + 1;
            return Mathf.Clamp(res, 2, MaxEdgeVertices);
        }
    }

    // world-space distance between two neighbouring vertices
    public float VertexSpacing => chunkSize / (EdgeVertexCount - 1);

    // total world extent in world units
    public Vector2 WorldExtent => new Vector2(chunkSize * tilesX, chunkSize * tilesY);

    // absolute world position of a point inside a tile
    public Vector2 TileWorldPosition(int tileX, int tileY, float localU, float localV)
    {
        return new Vector2(
            (tileX * chunkSize) + (localU * chunkSize),
            (tileY * chunkSize) + (localV * chunkSize)
        );
    }

    // absolute world position over the fixed noise domain (world coordinates)
    public Vector2 NoiseCoords(int tileX, int tileY, float localU, float localV)
    {
        Vector2 worldPos = TileWorldPosition(tileX, tileY, localU, localV);

        return new Vector2(
            worldPos.x / noiseDomainSize,
            worldPos.y / noiseDomainSize
        );
    }

    void Awake()
    {
        noiseSystem = GetComponent<NoiseSystem>();
    }

    void Start()
    {
        Generate();
    }

    void OnValidate()
    {
        if (!isActiveAndEnabled) return;

        noiseSystem = GetComponent<NoiseSystem>();
    }

    public void Generate()
    {
        if (noiseSystem == null)
        {
            noiseSystem = GetComponent<NoiseSystem>();
        }

        if (noiseSystem != null && (noiseSystem.GetOutputNode() == null || noiseSystem.GraphNeedsRebuild()))
        {
            noiseSystem.Rebuild();
        }
        if (noiseSystem == null || noiseSystem.GetOutputNode() == null)
        {
            Debug.LogWarning("Noise graph not ready.");
            return;
        }

        ClearTiles();
        BuildTiles();
    }

    public void Regenerate()
    {
        Generate();
    }

    void BuildTiles()
    {
        tiles = new TerrainTile[tilesX, tilesY];

        // node instance for all tiles
        var node = noiseSystem.GetOutputNode();

        for (int ty = 0; ty < tilesY; ty++)
        {
            for (int tx = 0; tx < tilesX; tx++)
            {
                TerrainTile tile = BuildTile(tx, ty, node);
                tiles[tx, ty] = tile;

                GameObject go = new GameObject($"Tile_{tx}_{ty}");
                go.transform.parent = transform;

                // positions tiles according to local space
                go.transform.position = new Vector3(
                    tx * chunkSize,
                    0,
                    ty * chunkSize
                );

                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();

                mf.sharedMesh = tile.mesh;
                tileMeshes.Add(tile.mesh);
                mr.sharedMaterial = material;

                tileObjects.Add(go);
            }
        }
    }

    TerrainTile BuildTile(int tileX, int tileY, Node_Blueprint node)
    {
        TerrainTile tile = new TerrainTile
        {
            x = tileX,
            y = tileY
        };

        int res = EdgeVertexCount;

        Vector3[] vertices = new Vector3[res * res];
        Vector2[] uvs = new Vector2[res * res];
        int[] triangles = new int[(res - 1) * (res - 1) * 6];

        int vertIndex = 0;

        for (int yIndex = 0; yIndex < res; yIndex++)
        {
            for (int xIndex = 0; xIndex < res; xIndex++)
            {
                // normalize coords
                float localU = xIndex / (float)(res - 1);
                float localV = yIndex / (float)(res - 1);

                // dont normalise here, otherwise the world gets stretched
                Vector2 noiseCoords = NoiseCoords(tileX, tileY, localU, localV);

                float height = node.Evaluate(noiseCoords.x, noiseCoords.y);

                // mesh vertices are local
                vertices[vertIndex] = new Vector3(
                    localU * chunkSize,
                    height * heightMultiplier,
                    localV * chunkSize
                );

                uvs[vertIndex] = noiseCoords;
                vertIndex++;
            }
        }

        // grid triangulation
        int triIndex = 0;

        for (int yIndex = 0; yIndex < res - 1; yIndex++)
        {
            for (int xIndex = 0; xIndex < res - 1; xIndex++)
            {
                int i = yIndex * res + xIndex;

                triangles[triIndex++] = i;
                triangles[triIndex++] = i + res;
                triangles[triIndex++] = i + 1;

                triangles[triIndex++] = i + 1;
                triangles[triIndex++] = i + res;
                triangles[triIndex++] = i + res + 1;
            }
        }

        Mesh mesh = new Mesh();

        // required because large tiles can exceed 65k vertices
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;

        mesh.RecalculateNormals(); // lighting
        mesh.RecalculateBounds();  // culling

        tile.mesh = mesh;
        return tile;
    }

    void ClearTiles()
    {
        for (int i = 0; i < tileObjects.Count; i++)
        {
            if (tileObjects[i] != null)
                DestroyTileObject(tileObjects[i]);
        }

        tileObjects.Clear();

        // destroy tiles to prevent leaking on rebuild
        for (int i = 0; i < tileMeshes.Count; i++)
        {
            if (tileMeshes[i] != null)
                DestroyMesh(tileMeshes[i]);
        }

        tileMeshes.Clear();
        tiles = null;
    }

    static void DestroyTileObject(GameObject go)
    {
#if UNITY_EDITOR
        // destroy tiles in the editor
        if (!Application.isPlaying)
        {
            DestroyImmediate(go);
            return;
        }
#endif
        Destroy(go);
    }

    static void DestroyMesh(Mesh mesh)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            DestroyImmediate(mesh);
            return;
        }
#endif
        Destroy(mesh);
    }
}
