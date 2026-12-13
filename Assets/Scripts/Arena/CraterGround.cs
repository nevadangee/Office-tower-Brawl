using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A deformable grass heightfield around the foot of the tower. Impacts dig real bowls into it
/// (mesh + collider), so craters have actual depth and fighters lie at the bottom of the hole.
/// Split into chunks so a dig only rebuilds the pieces it touches.
/// </summary>
public class CraterGround : MonoBehaviour
{
    public float size = 120f;       // metres per side
    public float spacing = 0.5f;    // metres between vertices
    public int chunkCells = 30;     // cells per chunk side
    public float maxDepth = 10f;

    int verts;                      // vertices per side
    float[,] h;                     // height offsets (local, 0 = flat grass)
    float half;
    readonly List<Chunk> chunks = new List<Chunk>();

    class Chunk
    {
        public int x0, z0;          // first vertex index
        public Mesh mesh;
        public MeshCollider collider;
        public Vector3[] positions;
        public Vector3[] normals;
    }

    public void Build(Material grass)
    {
        int cells = Mathf.RoundToInt(size / spacing);
        cells -= cells % chunkCells;
        verts = cells + 1;
        half = cells * spacing * 0.5f;
        h = new float[verts, verts];

        for (int cz = 0; cz < cells; cz += chunkCells)
        for (int cx = 0; cx < cells; cx += chunkCells)
            chunks.Add(MakeChunk(cx, cz, grass));
    }

    Chunk MakeChunk(int x0, int z0, Material mat)
    {
        int n = chunkCells + 1;
        var c = new Chunk { x0 = x0, z0 = z0, positions = new Vector3[n * n], normals = new Vector3[n * n] };
        var uvs = new Vector2[n * n];
        var tris = new int[chunkCells * chunkCells * 6];

        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            int i = z * n + x;
            Vector3 p = VertexLocal(x0 + x, z0 + z);
            c.positions[i] = p;
            c.normals[i] = Vector3.up;
            uvs[i] = new Vector2(p.x, p.z) * 0.25f;
        }
        int t = 0;
        for (int z = 0; z < chunkCells; z++)
        for (int x = 0; x < chunkCells; x++)
        {
            int i = z * n + x;
            tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
            tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
        }

        c.mesh = new Mesh { name = "GroundChunk" };
        c.mesh.MarkDynamic();
        c.mesh.vertices = c.positions;
        c.mesh.normals = c.normals;
        c.mesh.uv = uvs;
        c.mesh.triangles = tris;
        c.mesh.RecalculateBounds();

        var go = new GameObject($"Ground {x0}_{z0}");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = c.mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        c.collider = go.AddComponent<MeshCollider>();
        c.collider.sharedMesh = c.mesh;
        return c;
    }

    Vector3 VertexLocal(int ix, int iz) => new Vector3(ix * spacing - half, h[ix, iz], iz * spacing - half);

    /// <summary>World-space ground height at a point (bilinear). Flat ground outside the field.</summary>
    public float HeightAt(Vector3 world)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        float fx = (l.x + half) / spacing, fz = (l.z + half) / spacing;
        if (fx < 0f || fz < 0f || fx >= verts - 1 || fz >= verts - 1) return transform.position.y;
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        float a = Mathf.Lerp(h[ix, iz], h[ix + 1, iz], tx);
        float b = Mathf.Lerp(h[ix, iz + 1], h[ix + 1, iz + 1], tx);
        return transform.position.y + Mathf.Lerp(a, b, tz);
    }

    /// <summary>Dig a bowl with a raised lip. Repeated hits in one place dig deeper.</summary>
    public void Dig(Vector3 world, float radius, float depth, float rimHeight)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        float reach = radius * 1.7f;
        int minX = Mathf.Max(0, Mathf.FloorToInt((l.x - reach + half) / spacing));
        int maxX = Mathf.Min(verts - 1, Mathf.CeilToInt((l.x + reach + half) / spacing));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((l.z - reach + half) / spacing));
        int maxZ = Mathf.Min(verts - 1, Mathf.CeilToInt((l.z + reach + half) / spacing));
        if (minX > maxX || minZ > maxZ) return;

        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            float dx = x * spacing - half - l.x, dz = z * spacing - half - l.z;
            float s = Mathf.Sqrt(dx * dx + dz * dz) / radius;
            if (s > 1.7f) continue;
            float bowl = s < 1f ? -depth * (1f - s * s) * (1f - 0.25f * s * s) : 0f;   // steep sides, rounded bottom
            float lip = rimHeight * Mathf.Exp(-Mathf.Pow((s - 1f) / 0.28f, 2f));         // dirt pushed up around the edge
            h[x, z] = Mathf.Max(h[x, z] + bowl + lip, -maxDepth);
        }

        // Rebuild every chunk the dig touched (+1 for normals on chunk borders).
        foreach (var c in chunks)
        {
            if (c.x0 > maxX + 1 || c.x0 + chunkCells < minX - 1 || c.z0 > maxZ + 1 || c.z0 + chunkCells < minZ - 1) continue;
            RefreshChunk(c);
        }
    }

    void RefreshChunk(Chunk c)
    {
        int n = chunkCells + 1;
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            int gx = c.x0 + x, gz = c.z0 + z, i = z * n + x;
            c.positions[i].y = h[gx, gz];
            // Normal from the global heightfield so chunk seams light the same.
            float l = h[Mathf.Max(gx - 1, 0), gz], r = h[Mathf.Min(gx + 1, verts - 1), gz];
            float d = h[gx, Mathf.Max(gz - 1, 0)], u = h[gx, Mathf.Min(gz + 1, verts - 1)];
            c.normals[i] = new Vector3(l - r, 2f * spacing, d - u).normalized;
        }
        c.mesh.vertices = c.positions;
        c.mesh.normals = c.normals;
        c.mesh.RecalculateBounds();
        c.collider.sharedMesh = null;      // force the collider to re-cook
        c.collider.sharedMesh = c.mesh;
    }
}
