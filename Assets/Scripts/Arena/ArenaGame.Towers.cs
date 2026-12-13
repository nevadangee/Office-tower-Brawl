using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The skyline: the main tower plus neighbouring towers, each joined to the main roof by a railed
/// footbridge. All roofs share the same height so the bridges are flat.
/// </summary>
public partial class ArenaGame
{
    [Header("Neighbouring towers")]
    public int satelliteCount = 3;
    public float satelliteRadius = 10f;
    [Tooltip("Length of the gap each bridge spans between the roofs.")]
    public float bridgeLength = 16f;
    public float bridgeWidth = 3.2f;
    public int enemiesPerSatellite = 3;

    public class Tower
    {
        public int index;
        public Vector3 center;   // arena-local, y = 0 (roof level)
        public float radius;
    }

    public readonly List<Tower> Towers = new List<Tower>();
    Material towerWindowMat;

    /// <summary>Furthest any tower reaches from the arena centre (for the menu camera and the crater field).</summary>
    public float WorldExtent
    {
        get
        {
            float e = radius;
            foreach (var t in Towers) e = Mathf.Max(e, t.center.magnitude + t.radius);
            return e;
        }
    }

    public Vector3 TowerCenterWorld(int i) => transform.TransformPoint(Towers[Mathf.Clamp(i, 0, Towers.Count - 1)].center);
    public float TowerRadius(int i) => Towers[Mathf.Clamp(i, 0, Towers.Count - 1)].radius;

    /// <summary>Is this point inside the footprint of any tower (i.e. not over open air / a bridge)?</summary>
    public bool IsOverTower(Vector3 world)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        foreach (var t in Towers)
        {
            float dx = l.x - t.center.x, dz = l.z - t.center.z;
            if (dx * dx + dz * dz < (t.radius - 0.3f) * (t.radius - 0.3f)) return true;
        }
        return false;
    }

    public int NearestTower(Vector3 world)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        int best = 0;
        float bestD = float.MaxValue;
        foreach (var t in Towers)
        {
            float d = new Vector2(l.x - t.center.x, l.z - t.center.z).magnitude - t.radius;
            if (d < bestD) { bestD = d; best = t.index; }
        }
        return best;
    }

    void RegisterMainTower()
    {
        Towers.Clear();
        Towers.Add(new Tower { index = 0, center = Vector3.zero, radius = radius });
    }

    // ---------------- Building ----------------

    void BuildSatellites()
    {
        for (int i = 0; i < satelliteCount; i++)
        {
            float angle = (35f + i * 360f / Mathf.Max(1, satelliteCount)) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float dist = radius + bridgeLength + satelliteRadius;
            var tower = new Tower { index = Towers.Count, center = dir * dist, radius = satelliteRadius };
            Towers.Add(tower);
            BuildSatellite(tower, i);
        }
    }

    void BuildBridges()
    {
        for (int i = 1; i < Towers.Count; i++) BuildBridge(Towers[0], Towers[i]);
    }

    void BuildSatellite(Tower tw, int style)
    {
        var root = new GameObject("Tower " + tw.index).transform;
        root.SetParent(transform, false);
        root.localPosition = tw.center;
        float r = tw.radius;

        // Body (solid, roof at y = 0).
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Body";
        body.transform.SetParent(root, false);
        body.transform.localScale = new Vector3(r * 2f, towerHeight * 0.5f, r * 2f);
        body.transform.localPosition = new Vector3(0f, -towerHeight * 0.5f, 0f);
        ReplaceWithMeshCollider(body);
        Color[] tints = { new Color(0.85f, 0.95f, 1f), new Color(1f, 0.93f, 0.85f), new Color(0.9f, 1f, 0.92f) };
        var mat = new Material(towerWindowMat) { color = tints[style % tints.Length] };
        mat.mainTextureScale = new Vector2(Mathf.Round(2f * Mathf.PI * r / 24f), towerHeight / (floorHeight * 4f));
        body.GetComponent<Renderer>().sharedMaterial = mat;

        Color ledge = new Color(0.75f, 0.75f, 0.73f);
        for (float y = floorHeight; y < towerHeight; y += floorHeight)
            DiscAt(root, "Floor Ledge", r * 2f + 0.35f, 0.18f, -y, ledge);
        DiscAt(root, "Lobby", r * 2f + 0.1f, floorHeight * 0.5f, -towerHeight + floorHeight * 0.25f, new Color(0.15f, 0.2f, 0.25f));
        DiscAt(root, "Roof", r * 2f + 0.02f, 0.1f, 0.005f, roofColor);
        var edge = new GameObject("Roof Edge");
        edge.transform.SetParent(root, false);
        edge.AddComponent<MeshFilter>().sharedMesh = BuildEdgeMesh(r, -0.4f, 0.06f, 0.3f);
        edge.AddComponent<MeshRenderer>().material.color = rimColor;

        Color metal = new Color(0.7f, 0.72f, 0.75f);
        Vector3 inward = -tw.center.normalized;                         // towards the main tower
        Vector3 side = Vector3.Cross(Vector3.up, inward);
        switch (style % 3)
        {
            case 0: // Rooftop garden.
                DiscAt(root, "Lawn", r * 1.3f, 0.06f, 0.06f, new Color(0.3f, 0.6f, 0.25f));
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.1f + 0.6f;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * 0.38f;
                    Piece(root, "Trunk", p + Vector3.up * 0.9f, new Vector3(0.35f, 1.8f, 0.35f), new Color(0.45f, 0.3f, 0.18f), true);
                    var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(crown.GetComponent<Collider>());
                    crown.transform.SetParent(root, false);
                    crown.transform.localPosition = p + Vector3.up * 2.4f;
                    crown.transform.localScale = new Vector3(2.2f, 2f, 2.2f);
                    Tint(crown, new Color(0.22f, 0.52f, 0.2f));
                }
                Piece(root, "Bench", side * 3f + Vector3.up * 0.25f, new Vector3(2f, 0.5f, 0.6f), new Color(0.6f, 0.42f, 0.25f), true);
                break;

            case 1: // Billboard starring a certain turtle.
            {
                Vector3 b = -inward * r * 0.45f;
                Quaternion face = Quaternion.LookRotation(-inward);
                var boardRoot = new GameObject("Billboard").transform;
                boardRoot.SetParent(root, false);
                boardRoot.localPosition = b;
                boardRoot.localRotation = face;
                Piece(boardRoot, "Post", new Vector3(-2.5f, 2f, 0f), new Vector3(0.3f, 4f, 0.3f), metal, true);
                Piece(boardRoot, "Post", new Vector3(2.5f, 2f, 0f), new Vector3(0.3f, 4f, 0.3f), metal, true);
                var board = Piece(boardRoot, "Board", new Vector3(0f, 4.6f, 0f), new Vector3(7f, 3.6f, 0.2f), Color.white, false);
                var bm = board.GetComponent<Renderer>().material;
                bm.mainTexture = MakeBillboardTexture();
                Piece(root, "AC Unit", side * 4.5f + Vector3.up * 0.6f, new Vector3(2f, 1.2f, 1.6f), metal, true);
                break;
            }

            default: // Water tanks and a radio mast with a warning light.
                foreach (float s in new[] { -1f, 1f })
                {
                    var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tank.name = "Water Tank";
                    tank.transform.SetParent(root, false);
                    tank.transform.localScale = new Vector3(2.2f, 1.2f, 2.2f);
                    tank.transform.localPosition = side * s * 3.5f - inward * 2f + Vector3.up * 1.2f;
                    ReplaceWithMeshCollider(tank);
                    Tint(tank, new Color(0.45f, 0.5f, 0.55f));
                }
                Piece(root, "Mast", -inward * 5f + Vector3.up * 4f, new Vector3(0.25f, 8f, 0.25f), new Color(0.75f, 0.2f, 0.15f), true);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(root, false);
                bulb.transform.localPosition = -inward * 5f + Vector3.up * 8.2f;
                bulb.transform.localScale = Vector3.one * 0.4f;
                Tint(bulb, new Color(1f, 0.15f, 0.1f));
                var warn = new GameObject("Warning Light").AddComponent<Light>();
                warn.transform.SetParent(root, false);
                warn.transform.localPosition = bulb.transform.localPosition;
                warn.type = LightType.Point;
                warn.color = new Color(1f, 0.15f, 0.1f);
                warn.range = 6f;
                warn.intensity = 3f;
                break;
        }
    }

    void BuildBridge(Tower a, Tower b)
    {
        Vector3 d = (b.center - a.center);
        float dist = d.magnitude;
        d /= dist;
        float start = a.radius - 1f, end = dist - b.radius + 1f;        // deck tucks 1 m under each roof
        float gapStart = a.radius + 0.2f, gapEnd = dist - b.radius - 0.2f;

        var root = new GameObject($"Bridge {a.index}-{b.index}").transform;
        root.SetParent(transform, false);
        root.localPosition = a.center;
        root.localRotation = Quaternion.LookRotation(d);                  // local +z runs along the bridge

        Color deck = new Color(0.5f, 0.5f, 0.52f), steel = new Color(0.25f, 0.27f, 0.3f), rail = new Color(0.95f, 0.8f, 0.15f);
        float w = bridgeWidth;
        Piece(root, "Deck", new Vector3(0f, -0.205f, (start + end) * 0.5f), new Vector3(w, 0.4f, end - start), deck, true);
        Piece(root, "Walkway Stripe", new Vector3(0f, 0.0f, (gapStart + gapEnd) * 0.5f), new Vector3(0.15f, 0.01f, gapEnd - gapStart), Color.white, false);
        Piece(root, "Girder", new Vector3(0f, -0.75f, (gapStart + gapEnd) * 0.5f), new Vector3(w * 0.6f, 0.7f, gapEnd - gapStart), steel, false);

        // Railings: knee-high-plus, solid -- you can still jump, throw or tackle people over them.
        float railLen = gapEnd - gapStart, railMid = (gapStart + gapEnd) * 0.5f;
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (w * 0.5f - 0.06f);
            Piece(root, "Handrail", new Vector3(x, 1.0f, railMid), new Vector3(0.1f, 0.08f, railLen), rail, false);
            Piece(root, "Rail Guard", new Vector3(x, 0.5f, railMid), new Vector3(0.08f, 1.0f, railLen), steel * 1.4f, true);
            int posts = Mathf.Max(2, Mathf.RoundToInt(railLen / 2f));
            for (int k = 0; k <= posts; k++)
            {
                float z = Mathf.Lerp(gapStart, gapEnd, k / (float)posts);
                Piece(root, "Post", new Vector3(x, 0.5f, z), new Vector3(0.1f, 1.0f, 0.1f), steel, false);
            }
            // Lamp posts at each end.
            foreach (float z in new[] { gapStart + 0.5f, gapEnd - 0.5f })
            {
                Piece(root, "Lamp Post", new Vector3(x, 1.5f, z), new Vector3(0.12f, 3f, 0.12f), steel, false);
                Piece(root, "Lamp", new Vector3(x - s * 0.25f, 3f, z), new Vector3(0.5f, 0.12f, 0.25f), new Color(1f, 0.95f, 0.7f), false);
            }
        }
    }

    void DiscAt(Transform parent, string name, float diameter, float height, float topY, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        go.transform.localPosition = new Vector3(0f, topY - height * 0.5f, 0f);
        Destroy(go.GetComponent<Collider>());
        Tint(go, color);
    }

    static Texture2D MakeBillboardTexture()
    {
        // Sky-blue board with the cheering turtle and a stripe, scaled up pixel-perfect.
        Texture2D turtle = TurtleArt.Frame(TurtleArt.CheerA);
        int W = 70, H = 36;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            Color c = y < 4 ? new Color(0.95f, 0.8f, 0.15f) : Color.Lerp(new Color(0.45f, 0.75f, 1f), new Color(0.8f, 0.92f, 1f), y / (float)H);
            int tx = x - 11;
            if (tx >= 0 && tx < TurtleArt.Width)
            {
                Color tp = turtle.GetPixel(tx, y);
                if (tp.a > 0f) c = tp;
            }
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }
}
