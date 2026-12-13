using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The top storey of the tower: a hollow open-plan office under the roof, reached by a staircase
/// that goes down through an opening in the roof (covered by a little stair hut).
/// </summary>
public partial class ArenaGame
{
    [Header("Stairs to the floor below")]
    [Tooltip("Roof opening for the stairs, in arena-local metres (x, z, width, length). Keep x/z on a 0.25 m grid.")]
    public Rect stairOpening = new Rect(-9f, 2f, 2.5f, 7f);
    public Color carpetColor = new Color(0.33f, 0.36f, 0.42f);
    public Color ceilingColor = new Color(0.88f, 0.88f, 0.86f);

    const float RoofThickness = 0.3f;

    /// <summary>True if a point is in / near the stair hut and opening (keeps spawns and wandering out of it).</summary>
    public bool InStairArea(Vector3 world, float margin)
    {
        Vector3 l = transform.InverseTransformPoint(world);
        return l.x > stairOpening.xMin - margin && l.x < stairOpening.xMax + margin &&
               l.y > -1f &&
               l.z > stairOpening.yMin - margin && l.z < stairOpening.yMax + margin;
    }

    void BuildTopFloor()
    {
        float floorY = -floorHeight;                 // top of the solid tower = office floor
        float ceilingY = -RoofThickness;
        Rect hole = stairOpening;

        // ---------------- Roof slab with a rectangular hole ----------------
        var roof = new GameObject("Roof");
        roof.transform.SetParent(transform, false);
        Mesh roofTop = BuildSlabMesh(0f, true, hole);
        roof.AddComponent<MeshFilter>().sharedMesh = roofTop;
        roof.AddComponent<MeshRenderer>().material.color = roofColor;
        roof.AddComponent<MeshCollider>().sharedMesh = roofTop;

        var ceiling = new GameObject("Ceiling");
        ceiling.transform.SetParent(transform, false);
        Mesh ceilingMesh = BuildSlabMesh(ceilingY, false, hole);
        ceiling.AddComponent<MeshFilter>().sharedMesh = ceilingMesh;
        ceiling.AddComponent<MeshRenderer>().material.color = ceilingColor;
        ceiling.AddComponent<MeshCollider>().sharedMesh = ceilingMesh;

        // Safety-yellow edge band + painted line around the roof.
        var edge = new GameObject("Roof Edge");
        edge.transform.SetParent(transform, false);
        edge.AddComponent<MeshFilter>().sharedMesh = BuildEdgeMesh(radius, -0.4f, 0.06f, 0.35f);
        edge.AddComponent<MeshRenderer>().material.color = rimColor;

        // Faces of the slab around the opening.
        Color concrete = new Color(0.68f, 0.68f, 0.66f);
        float hy = -RoofThickness * 0.5f;
        Piece(transform, "Opening Side", new Vector3(hole.xMin, hy, hole.center.y), new Vector3(0.02f, RoofThickness, hole.height), concrete, false);
        Piece(transform, "Opening Side", new Vector3(hole.xMax, hy, hole.center.y), new Vector3(0.02f, RoofThickness, hole.height), concrete, false);
        Piece(transform, "Opening Side", new Vector3(hole.center.x, hy, hole.yMin), new Vector3(hole.width, RoofThickness, 0.02f), concrete, false);
        Piece(transform, "Opening Side", new Vector3(hole.center.x, hy, hole.yMax), new Vector3(hole.width, RoofThickness, 0.02f), concrete, false);

        BuildStairs(hole, floorY);
        BuildStairHut(hole);

        // ---------------- Outer glass wall ----------------
        float wallH = ceilingY - floorY;
        float wallMidY = floorY + wallH * 0.5f;
        int panels = Mathf.RoundToInt(2f * Mathf.PI * radius / 1.6f);
        Color glassColor = new Color(0.32f, 0.5f, 0.62f);
        Color mullionColor = new Color(0.8f, 0.82f, 0.85f);
        var wall = new GameObject("Glass Wall").transform;
        wall.SetParent(transform, false);
        for (int i = 0; i < panels; i++)
        {
            float a0 = i / (float)panels * Mathf.PI * 2f;
            float a1 = (i + 1) / (float)panels * Mathf.PI * 2f;
            float am = (a0 + a1) * 0.5f;
            Vector3 dir = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
            float chord = 2f * (radius - 0.08f) * Mathf.Sin((a1 - a0) * 0.5f);

            var glass = Piece(wall, "Glass", dir * (radius - 0.08f) + Vector3.up * wallMidY,
                              new Vector3(chord + 0.02f, wallH, 0.1f), glassColor, true);
            glass.transform.rotation = transform.rotation * Quaternion.LookRotation(dir);
            var r = glass.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // let daylight in
            SetSmoothness(r.material, 0.95f);
            glass.AddComponent<BreakableGlass>();

            Vector3 seam = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            var mullion = Piece(wall, "Mullion", seam * (radius - 0.08f) + Vector3.up * wallMidY,
                                new Vector3(0.12f, wallH, 0.2f), mullionColor, false);
            mullion.transform.rotation = transform.rotation * Quaternion.LookRotation(seam);
        }

        // ---------------- Interior ----------------
        Disc("Carpet", radius * 2f - 0.3f, 0.04f, floorY + 0.04f, carpetColor);

        // Lift core in the middle (holds up the helipad).
        var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        core.name = "Lift Core";
        core.transform.SetParent(transform, false);
        core.transform.localScale = new Vector3(4.4f, wallH * 0.5f, 4.4f);
        core.transform.localPosition = new Vector3(0f, wallMidY, 0f);
        ReplaceWithMeshCollider(core);
        Tint(core, new Color(0.78f, 0.76f, 0.72f));
        Color steel = new Color(0.72f, 0.74f, 0.78f);
        Piece(transform, "Lift Door", new Vector3(-0.36f, floorY + 1.1f, -2.17f), new Vector3(0.7f, 2.2f, 0.06f), steel, false);
        Piece(transform, "Lift Door", new Vector3(0.36f, floorY + 1.1f, -2.17f), new Vector3(0.7f, 2.2f, 0.06f), steel, false);
        Piece(transform, "Lift Button", new Vector3(0.95f, floorY + 1.2f, -2.12f), new Vector3(0.1f, 0.18f, 0.04f), new Color(1f, 0.7f, 0.2f), false);

        // Desk clusters on two rings, leaving the stair landing and the core clear.
        var rng = new System.Random(11);
        foreach (float ring in new[] { 7f, 12.5f })
        {
            int count = Mathf.RoundToInt(2f * Mathf.PI * ring / 5.5f);
            for (int i = 0; i < count; i++)
            {
                float a = (i + (ring > 10f ? 0.5f : 0f)) / count * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring;
                if (NearStairLanding(p)) continue;
                if (rng.NextDouble() < 0.2) { Plant(p, floorY); continue; }
                DeskCluster(p, a, floorY, rng);
            }
        }
        Plant(new Vector3(-12f, 0f, -4.5f), floorY);
        WaterCooler(new Vector3(-4.2f, 0f, -1.5f), floorY);

        // Ceiling lights (sunlight only comes in through the glass).
        for (int i = 0; i < 4; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 0.5f;
            AddCeilingLight(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 9.5f, ceilingY);
        }
        AddCeilingLight(new Vector3(hole.center.x, 0f, hole.yMin - 2f), ceilingY);
    }

    bool NearStairLanding(Vector3 local) =>
        local.x > stairOpening.xMin - 2.5f && local.x < stairOpening.xMax + 2.5f &&
        local.z > stairOpening.yMin - 4.5f && local.z < stairOpening.yMax + 1f;

    // ---------------- Stairs ----------------

    void BuildStairs(Rect hole, float floorY)
    {
        // Top of the flight is at the far (z = yMax) end of the opening, at roof level; it runs down to -z.
        var stairs = new GameObject("Stairs").transform;
        stairs.SetParent(transform, false);
        float rise = -floorY;                  // roof (0) down to the office floor
        int steps = Mathf.RoundToInt(rise / 0.25f);
        float stepRise = rise / steps;
        float run = hole.height / steps;
        float x = hole.center.x;
        float w = hole.width - 0.3f;
        Color stepColor = new Color(0.6f, 0.6f, 0.62f);
        Color nosing = new Color(0.95f, 0.8f, 0.15f);

        for (int i = 0; i < steps; i++)
        {
            float top = -(i + 1) * stepRise;
            float zFar = hole.yMax - i * run, zNear = zFar - run;
            float zc = (zFar + zNear) * 0.5f;
            // Solid-looking block from this tread down to the one below.
            Piece(stairs, "Step", new Vector3(x, top - stepRise * 0.5f, zc), new Vector3(w, stepRise, run), stepColor, false);
            Piece(stairs, "Nosing", new Vector3(x, top + 0.005f, zNear + 0.04f), new Vector3(w, 0.012f, 0.08f), nosing, false);
        }

        // Physics walks on a smooth hidden ramp along the step noses (rigidbodies can't climb steps).
        float len = Mathf.Sqrt(hole.height * hole.height + rise * rise);
        float angle = Mathf.Atan2(rise, hole.height) * Mathf.Rad2Deg;
        var ramp = new GameObject("Stair Ramp");
        ramp.transform.SetParent(stairs, false);
        ramp.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);   // +z goes up the flight
        Vector3 mid = new Vector3(x, -rise * 0.5f, hole.center.y);
        ramp.transform.localPosition = mid - ramp.transform.localRotation * Vector3.up * 0.1f;
        var box = ramp.AddComponent<BoxCollider>();
        box.size = new Vector3(w, 0.2f, len + 0.3f);

        // Handrails along both walls of the flight.
        foreach (float side in new[] { -1f, 1f })
        {
            var rail = Piece(stairs, "Handrail", new Vector3(x + side * (w * 0.5f - 0.05f), -rise * 0.5f + 0.9f, hole.center.y),
                             new Vector3(0.06f, 0.06f, len), new Color(0.3f, 0.3f, 0.32f), false);
            rail.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
        }
    }

    void BuildStairHut(Rect hole)
    {
        // Small rooftop hut over the opening: walls on three sides, open doorway facing +z.
        var hut = new GameObject("Stair Hut").transform;
        hut.SetParent(transform, false);
        Color hutColor = new Color(0.55f, 0.53f, 0.5f);
        float h = 2.7f, t = 0.25f;
        float zMid = hole.center.y - t * 0.5f;
        float len = hole.height + t;
        Piece(hut, "Hut Wall", new Vector3(hole.xMin - t * 0.5f, h * 0.5f, zMid), new Vector3(t, h, len), hutColor, true);
        Piece(hut, "Hut Wall", new Vector3(hole.xMax + t * 0.5f, h * 0.5f, zMid), new Vector3(t, h, len), hutColor, true);
        Piece(hut, "Hut Wall", new Vector3(hole.center.x, h * 0.5f, hole.yMin - t * 0.5f), new Vector3(hole.width + 2f * t, h, t), hutColor, true);
        Piece(hut, "Hut Roof", new Vector3(hole.center.x, h + 0.1f, zMid), new Vector3(hole.width + 2f * t + 0.3f, 0.2f, len + 0.3f), hutColor * 0.85f, true);
        Piece(hut, "Hut Lintel", new Vector3(hole.center.x, h - 0.25f, hole.yMax - 0.1f), new Vector3(hole.width + 2f * t, 0.5f, 0.2f), hutColor, true);
        Piece(hut, "Exit Sign", new Vector3(hole.center.x, h - 0.25f, hole.yMax + 0.03f), new Vector3(0.7f, 0.25f, 0.05f), new Color(0.1f, 0.8f, 0.3f), false);
        Piece(hut, "Antenna", new Vector3(hole.center.x, h + 1.7f, zMid - 2f), new Vector3(0.12f, 3f, 0.12f), new Color(0.3f, 0.3f, 0.3f), false);

        var lamp = new GameObject("Hut Light").AddComponent<Light>();
        lamp.transform.SetParent(hut, false);
        lamp.transform.localPosition = new Vector3(hole.center.x, h - 0.4f, hole.center.y);
        lamp.type = LightType.Point;
        lamp.range = 6f;
        lamp.intensity = 1.5f;
        lamp.color = new Color(1f, 0.95f, 0.85f);
    }

    // ---------------- Furniture ----------------

    void DeskCluster(Vector3 p, float angle, float floorY, System.Random rng)
    {
        var c = new GameObject("Desk Cluster").transform;
        c.SetParent(transform, false);
        c.localPosition = new Vector3(p.x, floorY, p.z);
        c.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg - 90f, 0f);   // desks run along the ring

        Color wood = new Color(0.62f, 0.47f, 0.32f);
        Color fabric = new Color(0.45f, 0.5f, 0.55f);
        Color dark = new Color(0.08f, 0.08f, 0.1f);
        Color chair = new Color(0.15f, 0.15f, 0.18f);
        foreach (float side in new[] { -1f, 1f })
        {
            Piece(c, "Desk", new Vector3(0f, 0.37f, side * 0.45f), new Vector3(1.8f, 0.74f, 0.8f), wood, true);
            Piece(c, "Monitor", new Vector3(0f, 0.98f, side * 0.18f), new Vector3(0.62f, 0.4f, 0.04f), dark, false);
            Piece(c, "Screen", new Vector3(0f, 0.98f, side * 0.205f), new Vector3(0.56f, 0.34f, 0.01f),
                  rng.NextDouble() < 0.5 ? new Color(0.3f, 0.55f, 0.9f) : new Color(0.85f, 0.9f, 0.95f), false);
            Piece(c, "Keyboard", new Vector3(0f, 0.75f, side * 0.5f), new Vector3(0.45f, 0.02f, 0.15f), dark, false);
            if (rng.NextDouble() < 0.5)
                Piece(c, "Mug", new Vector3(0.6f, 0.79f, side * 0.55f), new Vector3(0.08f, 0.1f, 0.08f), new Color(0.9f, 0.3f, 0.25f), false);
            // Office chair (no collider, so it doesn't snag fights).
            Piece(c, "Chair Seat", new Vector3(0f, 0.48f, side * 1.2f), new Vector3(0.5f, 0.08f, 0.5f), chair, false);
            Piece(c, "Chair Back", new Vector3(0f, 0.82f, side * 1.43f), new Vector3(0.48f, 0.6f, 0.07f), chair, false);
            Piece(c, "Chair Post", new Vector3(0f, 0.22f, side * 1.2f), new Vector3(0.06f, 0.44f, 0.06f), dark, false);
        }
        Piece(c, "Partition", new Vector3(0f, 0.65f, 0f), new Vector3(1.9f, 1.3f, 0.06f), fabric, true);
    }

    void Plant(Vector3 p, float floorY)
    {
        Piece(transform, "Pot", new Vector3(p.x, floorY + 0.25f, p.z), new Vector3(0.5f, 0.5f, 0.5f), new Color(0.75f, 0.45f, 0.3f), true);
        var leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        leaves.name = "Plant";
        Destroy(leaves.GetComponent<Collider>());
        leaves.transform.SetParent(transform, false);
        leaves.transform.localPosition = new Vector3(p.x, floorY + 1f, p.z);
        leaves.transform.localScale = new Vector3(0.9f, 1.1f, 0.9f);
        Tint(leaves, new Color(0.2f, 0.5f, 0.2f));
    }

    void WaterCooler(Vector3 p, float floorY)
    {
        Piece(transform, "Water Cooler", new Vector3(p.x, floorY + 0.5f, p.z), new Vector3(0.4f, 1f, 0.4f), new Color(0.92f, 0.92f, 0.92f), true);
        var bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(bottle.GetComponent<Collider>());
        bottle.transform.SetParent(transform, false);
        bottle.transform.localPosition = new Vector3(p.x, floorY + 1.25f, p.z);
        bottle.transform.localScale = new Vector3(0.34f, 0.25f, 0.34f);
        Tint(bottle, new Color(0.45f, 0.7f, 0.95f));
    }

    void AddCeilingLight(Vector3 p, float ceilingY)
    {
        Piece(transform, "Ceiling Light", new Vector3(p.x, ceilingY - 0.03f, p.z), new Vector3(1.2f, 0.05f, 0.6f), new Color(1f, 1f, 0.95f), false);
        var l = new GameObject("Office Light").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = new Vector3(p.x, ceilingY - 0.4f, p.z);
        l.type = LightType.Point;
        l.range = 13f;
        l.intensity = 2.2f;
        l.color = new Color(1f, 0.97f, 0.9f);
    }

    GameObject Piece(Transform parent, string name, Vector3 localPos, Vector3 size, Color color, bool solid)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        if (!solid) Destroy(go.GetComponent<Collider>());
        Tint(go, color);
        return go;
    }

    // ---------------- Meshes ----------------

    /// <summary>
    /// Flat disc of the given radius with an exact rectangular hole, built from thin vertical strips
    /// (strip edges line up with the hole, so its edges are straight).
    /// </summary>
    Mesh BuildSlabMesh(float y, bool faceUp, Rect hole)
    {
        const float strip = 0.25f;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>();
        float r = radius;
        int cols = Mathf.RoundToInt(2f * r / strip);

        void Quad(float xl, float xr, float bl, float br, float tl, float tr)
        {
            if (tl - bl < 0.001f && tr - br < 0.001f) return;
            int i = v.Count;
            v.Add(new Vector3(xl, y, bl)); v.Add(new Vector3(xl, y, tl));
            v.Add(new Vector3(xr, y, tr)); v.Add(new Vector3(xr, y, br));
            foreach (var p in v.GetRange(i, 4)) uv.Add(new Vector2(p.x, p.z) * 0.5f);
            if (faceUp) { tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            else        { tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); }
        }

        for (int c = 0; c < cols; c++)
        {
            float xl = -r + c * strip, xr = xl + strip;
            float zl = Mathf.Sqrt(Mathf.Max(0f, r * r - xl * xl));
            float zr = Mathf.Sqrt(Mathf.Max(0f, r * r - xr * xr));
            bool inHole = xl >= hole.xMin - 0.001f && xr <= hole.xMax + 0.001f;
            if (inHole)
            {
                Quad(xl, xr, -zl, -zr, hole.yMin, hole.yMin);
                Quad(xl, xr, hole.yMax, hole.yMax, zl, zr);
            }
            else Quad(xl, xr, -zl, -zr, zl, zr);
        }

        var m = new Mesh { name = faceUp ? "RoofSlab" : "CeilingSlab" };
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>Outward-facing band around the roof edge plus a painted stripe on top.</summary>
    static Mesh BuildEdgeMesh(float r, float bottom, float top, float stripeWidth)
    {
        const int segs = 128;
        var v = new List<Vector3>();
        var tris = new List<int>();
        float ro = r + 0.03f, ri = r - stripeWidth;
        for (int i = 0; i < segs; i++)
        {
            float a0 = i / (float)segs * Mathf.PI * 2f, a1 = (i + 1) / (float)segs * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

            int k = v.Count;   // side band
            v.Add(d0 * ro + Vector3.up * bottom); v.Add(d0 * ro + Vector3.up * top);
            v.Add(d1 * ro + Vector3.up * top);    v.Add(d1 * ro + Vector3.up * bottom);
            tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });

            k = v.Count;       // top stripe
            v.Add(d0 * ri + Vector3.up * 0.01f); v.Add(d0 * ro + Vector3.up * top);
            v.Add(d1 * ri + Vector3.up * 0.01f); v.Add(d1 * ro + Vector3.up * top);
            tris.AddRange(new[] { k, k + 2, k + 1, k + 2, k + 3, k + 1 });
        }
        var m = new Mesh { name = "RoofEdge" };
        m.SetVertices(v);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
