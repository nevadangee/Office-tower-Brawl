using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the arena at runtime: the roof of a round office tower over a grass field, the player, the enemies
/// and a top-down follow camera. Press Play in any scene and it sets itself up
/// (or drop this component on a GameObject to tweak the settings).
/// </summary>
public partial class ArenaGame : MonoBehaviour
{
    public static ArenaGame Instance { get; private set; }

    [Header("Arena (roof of a round office tower)")]
    public float radius = 18f;
    [Tooltip("Height of the office tower. You watch yourself fall all the way down its side.")]
    public float towerHeight = 60f;
    public float floorHeight = 4f;
    [Tooltip("Safety net: respawn if something ends up this far below the grass.")]
    public float fallBelowBottom = 10f;
    public Color roofColor = new Color(0.62f, 0.62f, 0.6f);
    public Color rimColor = new Color(0.95f, 0.8f, 0.15f);
    public Color grassColor = new Color(0.3f, 0.62f, 0.22f);

    [Header("Craters")]
    public int maxCraters = 40;
    public float minCraterSize = 1.6f;
    public float maxCraterSize = 4.5f;
    [Tooltip("Crater depth as a fraction of its radius.")]
    public float craterDepth = 0.8f;

    [Header("Fighters")]
    [Tooltip("Enemies on the roof.")]
    public int enemyCount = 8;
    [Tooltip("Office workers on the floor below the roof.")]
    public int officeWorkerCount = 6;
    public Color playerColor = new Color(0.2f, 0.5f, 1f);
    public Color enemyColor = new Color(0.95f, 0.55f, 0.15f);

    public PlayerFighter Player { get; private set; }
    public float RoofY => transform.position.y;
    public float GroundY => transform.position.y - towerHeight;
    public float KillHeight => GroundY - fallBelowBottom;
    public int RingOuts { get; private set; }
    void ResetScore() { RingOuts = 0; TimesFallen = 0; }
    public int TimesFallen { get; private set; }

    [Tooltip("Automatically create an ArenaGame when entering Play mode if the scene has none.")]
    public static bool AutoBootstrap = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!AutoBootstrap || FindAnyObjectByType<ArenaGame>() != null) return;
        new GameObject("ArenaGame").AddComponent<ArenaGame>();
    }

    // Startup (loading screen -> menu -> match) lives in ArenaGame.Flow.cs.

    PlayerFighter SpawnPlayer()
    {
        Player = SpawnFighter<PlayerFighter>("Player", playerColor, new Vector3(0f, 1.1f, -radius * 0.4f), defaultBody: false);
        Player.Look = CharacterLook.Build(Player.Visual, CharacterType.Player, Player);
        Player.OnRingOut += (victim, attacker) => { TimesFallen++; TurtleCheer.Notify(CheerEvent.PlayerDied); };
        return Player;
    }

    EnemyFighter SpawnEnemy(int index, int level, int tower = 0)
    {
        int types = System.Enum.GetValues(typeof(EnemyType)).Length;
        EnemyType type = (EnemyType)((index + level + tower) % types);
        Vector3 p = RandomSpawnPoint(level, tower) - transform.position;
        string name = (level == 1 ? "Office " : tower > 0 ? $"Tower{tower} " : "") + type + " " + (index + 1);
        var e = SpawnFighter<EnemyFighter>(name, enemyColor, p, defaultBody: false);
        e.homeLevel = level;
        e.homeTower = tower;
        e.Setup(type);
        e.OnRingOut += (victim, attacker) =>
        {
            if (attacker != Player) return;
            RingOuts++;
            TurtleCheer.Notify(CheerEvent.RingOut);
        };
        return e;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------- Arena ----------------

    void BuildTowerBody()
    {
        // --- Tower body: solid up to the floor of the top storey; the top storey itself is hollow (an office).
        // Primitive cylinder is 2 tall at scale 1.
        float solidHeight = towerHeight - floorHeight;
        GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tower.name = "Office Tower";
        tower.transform.SetParent(transform, false);
        tower.transform.localScale = new Vector3(radius * 2f, solidHeight * 0.5f, radius * 2f);
        tower.transform.localPosition = new Vector3(0f, -floorHeight - solidHeight * 0.5f, 0f);
        ReplaceWithMeshCollider(tower);
        // Window texture: 8 windows across x 4 storeys tall per tile, ~3 m per window.
        var towerMat = tower.GetComponent<Renderer>().material;
        towerMat.color = Color.white;
        towerMat.mainTexture = MakeWindowTexture();
        float circumference = 2f * Mathf.PI * radius;
        towerMat.mainTextureScale = new Vector2(Mathf.Round(circumference / 24f), solidHeight / (floorHeight * 4f));
        SetSmoothness(towerMat, 0.85f);
        towerWindowMat = towerMat;

        // Concrete floor-slab ledges between storeys.
        for (float y = floorHeight; y < towerHeight; y += floorHeight)
            Disc("Floor Ledge", radius * 2f + 0.35f, 0.18f, -y, new Color(0.75f, 0.75f, 0.73f));

        // Lobby: darker band of glass at street level.
        Disc("Lobby", radius * 2f + 0.1f, floorHeight * 0.5f, -towerHeight + floorHeight * 0.25f, new Color(0.15f, 0.2f, 0.25f));

    }

    void BuildRoofDetails()
    {
        // --- Roof markings.
        Disc("Helipad", 9f, 0.02f, 0.012f, new Color(0.25f, 0.25f, 0.27f));
        Disc("Helipad Ring", 8.2f, 0.022f, 0.014f, rimColor);
        Disc("Helipad Inner", 7.6f, 0.024f, 0.016f, new Color(0.25f, 0.25f, 0.27f));
        Box("H Left",  new Vector3(-1.1f, 0.03f, 0f), new Vector3(0.5f, 0.02f, 3.2f), Color.white, false);
        Box("H Right", new Vector3( 1.1f, 0.03f, 0f), new Vector3(0.5f, 0.02f, 3.2f), Color.white, false);
        Box("H Mid",   new Vector3( 0f,   0.03f, 0f), new Vector3(1.7f, 0.02f, 0.5f), Color.white, false);

        // Rooftop clutter you can bump into.
        Color metal = new Color(0.7f, 0.72f, 0.75f);
        Box("AC Unit", new Vector3(8f, 0.6f, 8f), new Vector3(2f, 1.2f, 1.6f), metal, true);
        Box("AC Unit", new Vector3(10.5f, 0.6f, 5f), new Vector3(1.6f, 1.2f, 2f), metal, true);
        Box("AC Unit", new Vector3(-8f, 0.6f, -8f), new Vector3(1.6f, 1.2f, 2f), metal, true);
        GameObject tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tank.name = "Water Tank";
        tank.transform.SetParent(transform, false);
        tank.transform.localScale = new Vector3(2.4f, 1.3f, 2.4f);
        tank.transform.localPosition = new Vector3(9f, 1.3f, -7f);
        ReplaceWithMeshCollider(tank);
        Tint(tank, new Color(0.45f, 0.5f, 0.55f));

    }

    void BuildGround()
    {
        // --- Grass ground far below: a diggable field around the tower + a big flat lawn beyond it.
        GameObject lawn = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lawn.name = "Lawn";
        lawn.transform.SetParent(transform, false);
        lawn.transform.localScale = new Vector3(600f, 2f, 600f);
        lawn.transform.localPosition = new Vector3(0f, -towerHeight - 1.02f, 0f); // just under the field
        var grassMat = lawn.GetComponent<Renderer>().material;
        grassMat.color = Color.white;
        grassMat.mainTexture = MakeGrassTexture();
        grassMat.mainTextureScale = new Vector2(150f, 150f);
        SetSmoothness(grassMat, 0.05f);

        var fieldMat = new Material(grassMat) { mainTextureScale = Vector2.one };  // field UVs are already in 4 m tiles
        ground = new GameObject("Crater Field").AddComponent<CraterGround>();
        ground.size = Mathf.Ceil((WorldExtent + 35f) * 2f / 15f) * 15f;   // cover the whole skyline's footprint
        ground.transform.SetParent(transform, false);
        ground.transform.localPosition = new Vector3(0f, -towerHeight, 0f);
        ground.Build(fieldMat);

        craterMat = new Material(grassMat) { mainTexture = MakeCraterTexture(), mainTextureScale = Vector2.one };

        craterRoot = new GameObject("Craters").transform;
        craterRoot.SetParent(transform, false);
    }

    GameObject Disc(string name, float diameter, float height, float topY, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        go.transform.localPosition = new Vector3(0f, topY - height * 0.5f, 0f);
        Destroy(go.GetComponent<Collider>());
        Tint(go, color);
        return go;
    }

    GameObject Box(string name, Vector3 center, Vector3 size, Color color, bool solid)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = center;
        go.transform.localScale = size;
        if (!solid) Destroy(go.GetComponent<Collider>());
        Tint(go, color);
        return go;
    }

    static void SetSmoothness(Material m, float v)
    {
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", v);
    }

    static Texture2D MakeWindowTexture()
    {
        const int cols = 8, rows = 4, cw = 32, ch = 64;
        var tex = new Texture2D(cols * cw, rows * ch, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        Color frame = new Color(0.82f, 0.83f, 0.85f);
        Color slab = new Color(0.6f, 0.6f, 0.62f);
        var rng = new System.Random(7);
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            double roll = rng.NextDouble();
            Color glass = roll < 0.15 ? new Color(1f, 0.88f, 0.55f)                       // lit office
                        : Color.Lerp(new Color(0.16f, 0.27f, 0.4f), new Color(0.35f, 0.5f, 0.65f), (float)rng.NextDouble());
            for (int y = 0; y < ch; y++)
            for (int x = 0; x < cw; x++)
            {
                Color px;
                if (y < 10) px = slab;                                   // spandrel between storeys
                else if (x < 3 || x >= cw - 3 || y >= ch - 3) px = frame; // mullions
                else px = Color.Lerp(glass, Color.white, (y - 10) / (float)(ch - 10) * 0.25f); // sky reflection
                tex.SetPixel(c * cw + x, r * ch + y, px);
            }
        }
        tex.Apply(true);
        return tex;
    }

    static Texture2D MakeGrassTexture()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var rng = new System.Random(3);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float t = (float)rng.NextDouble();
            tex.SetPixel(x, y, Color.Lerp(new Color(0.22f, 0.5f, 0.16f), new Color(0.42f, 0.72f, 0.28f), t));
        }
        tex.Apply(true);
        return tex;
    }

    // ---------------- Craters ----------------

    CraterGround ground;
    Transform craterRoot;
    Material craterMat;

    class Crater
    {
        public GameObject go;
        public Vector3 center;
        public float radius;
        public Mesh mesh;
        public readonly List<Transform> clods = new List<Transform>();
        public readonly List<float> clodLift = new List<float>();
    }
    readonly List<Crater> craters = new List<Crater>();

    /// <summary>Height of the (possibly cratered) grass under a point.</summary>
    public float GroundHeightAt(Vector3 p) => ground != null ? ground.HeightAt(p) : GroundY;

    /// <summary>Blast a crater into the grass. impactSpeed in m/s decides how big and deep it is.</summary>
    public void SpawnCrater(Vector3 point, float impactSpeed, float sizeMultiplier = 1f)
    {
        float r = Mathf.Clamp(impactSpeed * 0.15f, minCraterSize, maxCraterSize) * sizeMultiplier;
        Vector3 c = new Vector3(point.x, GroundY, point.z);
        ground.Dig(c, r, r * craterDepth, r * 0.22f);

        var crater = new Crater { center = c, radius = r };
        crater.go = new GameObject("Crater");
        crater.go.transform.SetParent(craterRoot, false);
        crater.go.transform.position = c;
        crater.mesh = new Mesh { name = "CraterDirt" };
        crater.go.AddComponent<MeshFilter>().sharedMesh = crater.mesh;
        crater.go.AddComponent<MeshRenderer>().sharedMaterial = craterMat;

        // Clods of dirt and turf thrown onto the lip.
        int count = Mathf.RoundToInt(10 + r * 3f);
        for (int i = 0; i < count; i++)
        {
            var clod = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(clod.GetComponent<Collider>());
            clod.transform.SetParent(crater.go.transform, false);
            float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            float d = r * Random.Range(0.95f, 1.35f);
            float sz = Random.Range(0.25f, 0.55f) * Mathf.Sqrt(r);
            clod.transform.localPosition = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            clod.transform.localRotation = Random.rotation;
            clod.transform.localScale = new Vector3(sz, sz * 0.6f, sz);
            Tint(clod, Random.value < 0.35f ? grassColor * 0.8f : new Color(0.33f, 0.24f, 0.14f));
            crater.clods.Add(clod.transform);
            crater.clodLift.Add(sz * 0.2f);
        }

        craters.Add(crater);
        // The dig may have reshaped neighbouring craters too: re-fit every overlay it touched.
        foreach (var k in craters)
            if (Vector3.Distance(k.center, c) < (k.radius + r) * 1.7f) Reshape(k);
        while (craters.Count > maxCraters) { Destroy(craters[0].go); craters.RemoveAt(0); }

        StartCoroutine(Debris(c, r));
    }

    /// <summary>Drape the dirt overlay and clods over the current ground shape.</summary>
    void Reshape(Crater k)
    {
        const int rings = 16, segs = 40;
        float extent = 1.3f;   // overlay covers the bowl and the lip
        var v = new Vector3[1 + rings * segs];
        var uv = new Vector2[v.Length];
        var tris = new List<int>(segs * 3 + (rings - 1) * segs * 6);
        Vector3 c = k.center;

        v[0] = new Vector3(0f, GroundHeightAt(c) - c.y + 0.04f, 0f);
        uv[0] = new Vector2(0f, 0.5f);
        for (int ring = 1; ring <= rings; ring++)
        for (int j = 0; j < segs; j++)
        {
            float s = extent * ring / rings;
            float a = j / (float)segs * Mathf.PI * 2f;
            float wob = 1f + 0.06f * Mathf.Sin(a * 5f + k.radius * 3f);   // slightly irregular outline
            Vector3 local = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (s * k.radius * wob);
            local.y = GroundHeightAt(c + local) - c.y + 0.04f;
            int idx = 1 + (ring - 1) * segs + j;
            v[idx] = local;
            uv[idx] = new Vector2(s / extent, 0.5f);
        }
        for (int j = 0; j < segs; j++)
        {
            int jn = (j + 1) % segs;
            tris.Add(0); tris.Add(1 + jn); tris.Add(1 + j);
        }
        for (int ring = 1; ring < rings; ring++)
        for (int j = 0; j < segs; j++)
        {
            int jn = (j + 1) % segs;
            int a = 1 + (ring - 1) * segs + j, b = 1 + (ring - 1) * segs + jn;
            int cc = 1 + ring * segs + j, d = 1 + ring * segs + jn;
            tris.Add(a); tris.Add(b); tris.Add(cc);
            tris.Add(b); tris.Add(d); tris.Add(cc);
        }
        k.mesh.Clear();
        k.mesh.vertices = v;
        k.mesh.uv = uv;
        k.mesh.SetTriangles(tris, 0);
        k.mesh.RecalculateNormals();
        k.mesh.RecalculateBounds();

        for (int i = 0; i < k.clods.Count; i++)
        {
            Transform t = k.clods[i];
            Vector3 p = t.position;
            p.y = GroundHeightAt(p) + k.clodLift[i];
            t.position = p;
        }
    }

    /// <summary>Dirt chunks flung out of the hole on impact.</summary>
    System.Collections.IEnumerator Debris(Vector3 c, float r)
    {
        var bits = new List<GameObject>();
        int n = Mathf.RoundToInt(8 + r * 3f);
        for (int i = 0; i < n; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Debris";
            b.transform.position = c + Random.insideUnitSphere * r * 0.4f + Vector3.up * 0.5f;
            b.transform.rotation = Random.rotation;
            b.transform.localScale = Vector3.one * Random.Range(0.12f, 0.3f);
            Tint(b, Random.value < 0.3f ? grassColor : new Color(0.3f, 0.22f, 0.13f));
            var rb = b.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            Vector2 dir = Random.insideUnitCircle.normalized;
            rb.linearVelocity = new Vector3(dir.x, 0f, dir.y) * Random.Range(2f, 6f) + Vector3.up * Random.Range(5f, 11f);
            rb.angularVelocity = Random.insideUnitSphere * 15f;
            bits.Add(b);
        }
        yield return new WaitForSeconds(3f);
        foreach (var b in bits) if (b != null) Destroy(b);
    }

    static Texture2D MakeCraterTexture()
    {
        // Radial gradient (u = distance from centre): scorched pit -> churned soil -> light dirt lip -> grass.
        var tex = new Texture2D(64, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color pit = new Color(0.08f, 0.06f, 0.04f), soil = new Color(0.26f, 0.18f, 0.1f),
              lip = new Color(0.42f, 0.31f, 0.19f), grass = new Color(0.3f, 0.55f, 0.2f);
        for (int x = 0; x < 64; x++)
        {
            float u = x / 63f;
            Color col = u < 0.45f ? Color.Lerp(pit, soil, u / 0.45f)
                      : u < 0.78f ? Color.Lerp(soil, lip, (u - 0.45f) / 0.33f)
                      : Color.Lerp(lip, grass, (u - 0.78f) / 0.22f);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, col);
        }
        tex.Apply();
        return tex;
    }

    static void ReplaceWithMeshCollider(GameObject go)
    {
        // The primitive cylinder ships with a capsule collider (rounded top). Use the real mesh instead.
        DestroyImmediate(go.GetComponent<Collider>());
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
    }

    static void Tint(GameObject go, Color c)
    {
        var r = go.GetComponent<Renderer>();
        if (r != null) r.material.color = c;
    }

    /// <summary>Random free point on a level (0 = roof, 1 = office below), clear of the edge, clutter and stairs.</summary>
    public Vector3 RandomSpawnPoint(int level = 0, int tower = 0)
    {
        Physics.SyncTransforms();   // make sure freshly built / moved colliders are where they look
        if (tower != 0) level = 0;  // only the main tower has an office floor
        Tower tw = Towers.Count > 0 ? Towers[Mathf.Clamp(tower, 0, Towers.Count - 1)] : new Tower { radius = radius };
        float y = level == 0 ? 1.1f : -floorHeight + 1.1f;
        Vector3 p = transform.TransformPoint(tw.center + new Vector3(0f, y, 0f));
        for (int i = 0; i < 30; i++)
        {
            Vector2 c = Random.insideUnitCircle * (tw.radius - 3f);
            if (level == 1 && c.magnitude < 3.2f) continue;   // lift core
            Vector3 candidate = transform.TransformPoint(tw.center + new Vector3(c.x, y, c.y));
            if (level == 0 && InStairArea(candidate, 1.2f)) continue;
            if (level == 1 && NearStairLanding(new Vector3(c.x, 0f, c.y))) continue;
            if (Physics.CheckCapsule(candidate + Vector3.up * 0.4f, candidate - Vector3.up * 0.4f, 0.55f, ~0, QueryTriggerInteraction.Ignore))
                continue;
            p = candidate;
            break;
        }
        return p;
    }

    // ---------------- Fighters ----------------

    T SpawnFighter<T>(string name, Color color, Vector3 position, bool defaultBody = true) where T : Fighter
    {
        var root = new GameObject(name);
        root.transform.position = transform.position + position;
        root.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(-position, Vector3.up).normalized + Vector3.forward * 0.001f);

        var col = root.AddComponent<CapsuleCollider>();
        col.height = 2f;
        col.radius = 0.5f;
        var slippery = new PhysicsMaterial("Fighter")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0f
        };
        col.sharedMaterial = slippery;
        root.AddComponent<Rigidbody>();

        // Visual pivots at the feet so tilting looks like falling over.
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        visual.localPosition = new Vector3(0f, -1f, 0f);

        if (defaultBody)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(visual, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            Tint(body, color);

            // "Nose" so you can see which way they face.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(nose.GetComponent<Collider>());
            nose.transform.SetParent(visual, false);
            nose.transform.localPosition = new Vector3(0f, 1.45f, 0.45f);
            nose.transform.localScale = new Vector3(0.5f, 0.2f, 0.3f);
            Tint(nose, Color.white * 0.95f);
        }

        var fighter = root.AddComponent<T>();
        fighter.Visual = visual;
        return fighter;
    }

    void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        var fp = cam.GetComponent<FirstPersonCamera>();
        if (fp == null) fp = cam.gameObject.AddComponent<FirstPersonCamera>();
        fp.player = Player;
    }

    // ---------------- HUD ----------------

    GUIStyle style;

    void OnGUI()
    {
        if (State != GameState.Playing) { DrawFlowGUI(); return; }

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 18, richText = true };
            style.normal.textColor = Color.white;
        }

        // Crosshair.
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.DrawTexture(new Rect(cx - 2, cy - 2, 4, 4), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (Player != null)
        {
            // What the action button would do right now.
            string prompt = Player.Holding != null && Player.IsTackleFalling ? "" :
                            Player.Holding != null && Player.IsFalling ? "[Action] SLAM + DOUBLE JUMP" :
                            Player.Holding != null && Player.RideTimeLeft <= 0f ? "[Action] THROW   [Right-click / R] RIDE" :
                            Player.Holding != null ? "[Action] THROW" :
                            Player.CanTackleNow ? "[Action] TACKLE" :
                            Player.AimTarget != null ? $"[Action] GRAB {Player.AimTarget.name}" : "";
            if (prompt != "")
            {
                var centered = new GUIStyle(style) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(cx - 250, cy + 24, 500, 30), $"<b>{prompt}</b>", centered);
            }
        }

        GUI.Box(new Rect(8, 8, 640, 250), GUIContent.none);
        GUI.Box(new Rect(8, 8, 640, 250), GUIContent.none);
        GUILayout.BeginArea(new Rect(16, 12, 620, 270));
        GUILayout.Label("<b>Office Tower Brawl</b>", style);
        GUILayout.Label("Mouse look · WASD move · Shift run · Space jump · Click / E = action", style);
        GUILayout.Label("Walk + action = <b>Grapple</b>, again = <b>Throw</b> (smash windows!)", style);
        GUILayout.Label("Holding: <b>Right-click / R</b> ride them (2.5 s) · off an edge = <b>ride & bounce</b>", style);
        GUILayout.Label("In the air holding someone: action = <b>slam + double jump</b>", style);
        GUILayout.Label("Run + action = <b>Tackle</b> (off an edge = you go down too!)", style);
        GUILayout.Label($"Ring-outs: <b>{RingOuts}</b>    Times fallen: <b>{TimesFallen}</b>", style);
        if (Player != null) GUILayout.Label(Player.LastActionText, style);
        GUILayout.EndArea();
        // Big death banner while you lie in your crater.
        if (Player != null && Player.HasLanded)
        {
            var banner = new GUIStyle(style) { alignment = TextAnchor.MiddleCenter, fontSize = 64, fontStyle = FontStyle.Bold };
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.04f;
            banner.fontSize = Mathf.RoundToInt(64 * pulse);
            string msg = Player.KnockedOut ? "KNOCKED OUT!" : "SPLAT!";
            banner.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(cx - 400 + 4, Screen.height * 0.22f + 5, 800, 100), msg, banner);
            banner.normal.textColor = Player.KnockedOut ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.3f, 0.25f);
            GUI.Label(new Rect(cx - 400, Screen.height * 0.22f, 800, 100), msg, banner);
        }
        // Ride timer.
        if (Player != null && Player.RideTimeLeft > 0f && !Player.IsFalling)
        {
            float frac = Player.RideTimeLeft / Player.rideDuration;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(cx - 152, cy + 60, 304, 18), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.9f, 0.4f), frac);
            GUI.DrawTexture(new Rect(cx - 150, cy + 62, 300 * frac, 14), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            var centered = new GUIStyle(style) { alignment = TextAnchor.MiddleCenter, fontSize = 24 };
            GUI.Label(new Rect(cx - 250, cy - 60, 500, 40), "<b>Click to play</b>  (Esc frees the mouse)", centered);
        }
    }
}
