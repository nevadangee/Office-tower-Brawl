using System.Collections;
using UnityEngine;

public enum GameState { Loading, Menu, Playing }

/// <summary>
/// Game flow: a real loading screen while the world is built -> an animated main menu
/// (camera swooping around the tower while the office workers mill about) -> a short loading
/// screen while the match is set up -> playing.
/// </summary>
public partial class ArenaGame
{
    public GameState State { get; private set; } = GameState.Loading;

    // Loading screen state.
    string loadingTitle = "LOADING";
    string loadingStatus = "";
    float loadingTarget, loadingShown;
    float loadingRate = 0.55f;       // how fast the bar may fill (per second) so it's readable
    int tipIndex;
    float tipTimer;

    static readonly string[] Tips =
    {
        "Run + action = tackle. Tackle near the edge for a free ride down.",
        "Throw coworkers into the office windows. They don't make them like they used to.",
        "Go over the edge holding someone and you'll bounce right back up.",
        "The Boss is heavy. The IT guy flies far.",
        "Office workers are chill... until you grab one.",
        "Space to jump. Yes, even while carrying someone.",
        "The turtle believes in you.",
    };

    static readonly string Marquee =
        "THROW COWORKERS THROUGH WINDOWS  •  RIDE THEM DOWN 60 METRES  •  BOUNCE BACK ONTO THE ROOF  •  " +
        "TACKLE THE BOSS  •  LEAVE CRATERS IN THE LAWN  •  THE TURTLE IS WATCHING  •  ";

    void Awake()
    {
        Instance = this;
        State = GameState.Loading;
        RegisterMainTower();
        gameObject.AddComponent<TurtleCheer>();
    }

    IEnumerator Start()
    {
        loadingTitle = "BUILDING THE TOWER";
        loadingRate = 0.55f;
        loadingShown = loadingTarget = 0f;
        yield return Step("Pouring 60 metres of concrete", 0.15f, BuildTowerBody);
        yield return Step("Furnishing the office", 0.35f, BuildTopFloor);
        yield return Step("Bolting down the AC units", 0.4f, BuildRoofDetails);
        yield return Step("Building the neighbours", 0.47f, BuildSatellites);
        yield return Step("Bridging the gaps", 0.51f, BuildBridges);
        yield return Step("Planting grass (very carefully)", 0.58f, BuildGround);
        yield return Step("Hiring you", 0.62f, () => SpawnPlayer());

        // (level, tower) for everyone: main roof, office floor, then each neighbouring roof.
        var roster = new System.Collections.Generic.List<(int level, int tower)>();
        for (int i = 0; i < enemyCount; i++) roster.Add((0, 0));
        for (int i = 0; i < officeWorkerCount; i++) roster.Add((1, 0));
        for (int t = 1; t < Towers.Count; t++)
            for (int i = 0; i < enemiesPerSatellite; i++) roster.Add((0, t));
        for (int i = 0; i < roster.Count; i++)
        {
            var (level, tower) = roster[i];
            int index = i;
            string what = level == 1 ? "Hiring office workers" : tower > 0 ? "Filling the other towers" : "Sending people up to the roof";
            yield return Step($"{what} ({i + 1}/{roster.Count})", 0.62f + 0.33f * (i + 1) / roster.Count,
                              () => SpawnEnemy(index, level, tower));
        }
        yield return Step("Calibrating gravity", 1f, () => { SetupCamera(); Physics.SyncTransforms(); });
        yield return new WaitForSeconds(0.25f);
        GoToMenu();
    }

    IEnumerator Step(string status, float target, System.Action work)
    {
        loadingStatus = status;
        yield return null;                    // show the status before doing the work
        work();
        loadingTarget = target;
        while (loadingShown < target - 0.005f) yield return null;
    }

    void Update()
    {
        loadingShown = Mathf.MoveTowards(loadingShown, loadingTarget, Time.unscaledDeltaTime * loadingRate);
        tipTimer -= Time.unscaledDeltaTime;
        if (tipTimer <= 0f) { tipTimer = 3.5f; tipIndex = (tipIndex + 1) % Tips.Length; }
    }

    void GoToMenu()
    {
        State = GameState.Menu;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        menuTime = 0f;
    }

    public void StartMatch() => StartCoroutine(StartMatchRoutine());

    IEnumerator StartMatchRoutine()
    {
        State = GameState.Loading;
        loadingTitle = "GET READY";
        loadingRate = 0.8f;
        loadingShown = loadingTarget = 0f;

        var everyone = new System.Collections.Generic.List<Fighter>(Fighter.All);
        int n = everyone.Count;
        int i = 0;
        foreach (var f in everyone)
        {
            i++;
            if (f == Player || f == null) continue;
            yield return Step("Clocking everyone in", 0.8f * i / n, f.Respawn);
        }
        yield return Step("Dusting off the helipad", 0.9f, ResetScore);
        yield return Step("Stretching", 1f, () =>
        {
            Player.Respawn();
            Player.LookAt(transform.position);
        });
        yield return new WaitForSeconds(0.2f);

        State = GameState.Playing;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        TurtleCheer.Notify(CheerEvent.Greet);
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ================================================================ GUI

    const float VirtualHeight = 1080f;
    float menuTime;
    bool showControls;
    Texture2D gradientTex, stripeTex;
    GUIStyle titleStyle, bigStyle, textStyle, smallStyle, buttonTextStyle;

    void EnsureFlowStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 120, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 56, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = true };
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleLeft, richText = true };
        buttonTextStyle = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        foreach (var st in new[] { titleStyle, bigStyle, textStyle, smallStyle, buttonTextStyle }) st.normal.textColor = Color.white;

        gradientTex = new Texture2D(1, 256) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 256; y++)
            gradientTex.SetPixel(0, y, Color.Lerp(new Color(0.03f, 0.05f, 0.12f), new Color(0.12f, 0.22f, 0.42f), y / 255f));
        gradientTex.Apply();

        stripeTex = new Texture2D(32, 32) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
            stripeTex.SetPixel(x, y, ((x + y) % 32) < 16 ? Color.white : new Color(1f, 1f, 1f, 0f));
        stripeTex.Apply();
    }

    void DrawFlowGUI()
    {
        EnsureFlowStyles();
        float s = Screen.height / VirtualHeight;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float w = Screen.width / s, h = VirtualHeight;

        if (State == GameState.Loading) DrawLoading(w, h);
        else DrawMenu(w, h);

        GUI.matrix = Matrix4x4.identity;
    }

    // ---------------- Loading screen ----------------

    void DrawLoading(float w, float h)
    {
        float t = Time.unscaledTime;
        GUI.DrawTexture(new Rect(0, 0, w, h), gradientTex);

        // Slowly sliding diagonal stripes in the background.
        GUI.color = new Color(1f, 1f, 1f, 0.04f);
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), stripeTex, new Rect(t * 0.15f, 0f, w / 160f, h / 160f));
        GUI.color = Color.white;

        string dots = new string('.', 1 + (int)(t * 3f) % 3);
        Shadowed(new Rect(0, h * 0.28f, w, 90), loadingTitle + dots, bigStyle, Color.white);

        // Progress bar with moving candy stripes.
        float barW = Mathf.Min(1100f, w - 200f), barH = 46f;
        Rect bar = new Rect((w - barW) * 0.5f, h * 0.55f, barW, barH);
        Fill(new Rect(bar.x - 5, bar.y - 5, bar.width + 10, bar.height + 10), new Color(0f, 0f, 0f, 0.5f));
        Fill(bar, new Color(1f, 1f, 1f, 0.08f));
        Rect fill = new Rect(bar.x, bar.y, bar.width * loadingShown, bar.height);
        Fill(fill, new Color(0.3f, 0.75f, 0.35f));
        GUI.color = new Color(1f, 1f, 1f, 0.18f);
        GUI.DrawTextureWithTexCoords(fill, stripeTex, new Rect(-t * 1.5f, 0f, fill.width / 46f, 1f));
        GUI.color = Color.white;

        // The turtle plods along on top of the bar.
        Texture2D turtle = TurtleArt.Frame(((int)(t * 6f) % 2 == 0) ? TurtleArt.Idle : TurtleArt.Walk);
        float tw = TurtleArt.Width * 3f, th = TurtleArt.Height * 3f;
        GUI.DrawTexture(new Rect(fill.xMax - tw * 0.75f, bar.y - th + 6f + Mathf.Abs(Mathf.Sin(t * 9f)) * -4f, tw, th), turtle);

        textStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        GUI.Label(new Rect(0, bar.yMax + 20, w, 40), $"{loadingStatus}   <b>{Mathf.RoundToInt(loadingShown * 100f)}%</b>", textStyle);
        textStyle.normal.textColor = new Color(1f, 0.9f, 0.5f, 0.85f);
        GUI.Label(new Rect(w * 0.15f, h * 0.82f, w * 0.7f, 80), "TIP: " + Tips[tipIndex], textStyle);
        textStyle.normal.textColor = Color.white;
    }

    // ---------------- Main menu ----------------

    void DrawMenu(float w, float h)
    {
        menuTime += Time.unscaledDeltaTime;
        float t = menuTime;

        // Cinematic letterbox gradients over the live 3D flyby.
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.DrawTexture(new Rect(0, 0, w, h * 0.32f), gradientTex);
        GUI.DrawTexture(new Rect(0, h * 0.78f, w, h * 0.22f), gradientTex);
        GUI.color = Color.white;

        // Title: letters bounce in a wave and pop in at the start.
        float intro = Mathf.Clamp01(t / 0.8f);
        DrawWaveTitle("OFFICE TOWER", new Vector2(w * 0.5f, 120f), 96, t, intro, new Color(1f, 1f, 1f));
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Sin(t * 2.2f) * 4f, new Vector2(w * 0.5f, 235f) * (Screen.height / VirtualHeight));
        DrawWaveTitle("BRAWL", new Vector2(w * 0.5f, 235f), 140, t + 0.6f, Mathf.Clamp01((t - 0.3f) / 0.8f),
                      Color.Lerp(new Color(1f, 0.35f, 0.2f), new Color(1f, 0.8f, 0.15f), 0.5f + 0.5f * Mathf.Sin(t * 3f)));
        GUI.matrix = m;

        // Buttons slide in from the left one after another.
        float bw = 420f, bh = 86f, bx = w * 0.5f - bw * 0.5f, by = h * 0.47f;
        if (MenuButton(new Rect(bx, by, bw, bh), "PLAY", new Color(0.25f, 0.7f, 0.3f), t - 0.6f)) StartMatch();
        if (MenuButton(new Rect(bx, by + 110, bw, bh), showControls ? "HIDE CONTROLS" : "CONTROLS", new Color(0.25f, 0.45f, 0.85f), t - 0.75f))
            showControls = !showControls;
        if (MenuButton(new Rect(bx, by + 220, bw, bh), "QUIT", new Color(0.8f, 0.25f, 0.25f), t - 0.9f)) QuitGame();

        if (showControls)
        {
            Rect panel = new Rect(bx + bw + 40f, by, 600f, 400f);
            Fill(panel, new Color(0f, 0f, 0f, 0.6f));
            GUILayout.BeginArea(new Rect(panel.x + 24, panel.y + 16, panel.width - 48, panel.height - 32));
            foreach (string line in new[]
            {
                "<b>Mouse</b>  look", "<b>WASD</b>  move    <b>Shift</b>  run", "<b>Space</b>  jump",
                "<b>Click / E</b>  grab · throw · tackle (when running)",
                "<b>Right-click / R</b>  ride whoever you're holding",
                "Mid-air holding someone: <b>Click</b> = slam + double jump",
                "Go off the edge holding someone to <b>ride & bounce</b>", "<b>Esc</b>  free the mouse",
            })
                GUILayout.Label(line, smallStyle);
            GUILayout.EndArea();
        }

        // Scrolling marquee along the bottom.
        var marqueeStyle = new GUIStyle(smallStyle) { fontSize = 30, fontStyle = FontStyle.Bold };
        marqueeStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
        float mw = marqueeStyle.CalcSize(new GUIContent(Marquee)).x;
        float mx = -(t * 140f % mw);
        for (float x = mx; x < w; x += mw)
            GUI.Label(new Rect(x, h - 70f, mw + 10f, 50f), Marquee, marqueeStyle);
    }

    void DrawWaveTitle(string text, Vector2 center, int size, float t, float appear, Color color)
    {
        var st = new GUIStyle(titleStyle) { fontSize = size };
        float total = 0f;
        var widths = new float[text.Length];
        for (int i = 0; i < text.Length; i++) { widths[i] = st.CalcSize(new GUIContent(text[i].ToString())).x * 0.92f; total += widths[i]; }
        float x = center.x - total * 0.5f;
        for (int i = 0; i < text.Length; i++)
        {
            float letterAppear = Mathf.Clamp01(appear * 1.6f - i * 0.05f);
            float drop = (1f - EaseOutBack(letterAppear)) * -160f;
            float wave = Mathf.Sin(t * 3f + i * 0.5f) * 10f;
            Rect r = new Rect(x, center.y - size * 0.6f + wave + drop, widths[i] / 0.92f, size * 1.2f);
            if (letterAppear > 0f) Shadowed(r, text[i].ToString(), st, color);
            x += widths[i];
        }
    }

    bool MenuButton(Rect r, string label, Color color, float appearTime)
    {
        float a = Mathf.Clamp01(appearTime / 0.4f);
        if (a <= 0f) return false;
        r.x -= (1f - EaseOutBack(a)) * 700f;
        bool hover = r.Contains(Event.current.mousePosition);
        float grow = hover ? 1.06f + Mathf.Sin(Time.unscaledTime * 8f) * 0.015f : 1f;
        Rect g = new Rect(r.center.x - r.width * grow * 0.5f, r.center.y - r.height * grow * 0.5f, r.width * grow, r.height * grow);
        Fill(new Rect(g.x + 6, g.y + 8, g.width, g.height), new Color(0f, 0f, 0f, 0.45f));
        Fill(g, hover ? Color.Lerp(color, Color.white, 0.25f) : color);
        Fill(new Rect(g.x, g.y, g.width, 6), new Color(1f, 1f, 1f, 0.25f));
        Shadowed(g, label, buttonTextStyle, Color.white);
        return GUI.Button(g, GUIContent.none, GUIStyle.none);
    }

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void Shadowed(Rect r, string text, GUIStyle st, Color color)
    {
        Color old = st.normal.textColor;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
        GUI.Label(new Rect(r.x + 4, r.y + 5, r.width, r.height), text, st);
        st.normal.textColor = color;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
    }
}
