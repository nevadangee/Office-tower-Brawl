using System.Collections.Generic;
using UnityEngine;

public enum CheerEvent { Greet, Random, RingOut, PlayerDied, WindowSmash, Bounce, Tackle, Throw, Ride, DoubleJump }

/// <summary>
/// A little pixel-art turtle that slides in at the bottom-left of the screen to cheer you on:
/// reacts to ring-outs, smashed windows, tackles, bounces and your own splats, and pipes up
/// now and then on its own.
/// </summary>
public class TurtleCheer : MonoBehaviour
{
    static TurtleCheer instance;

    public float showTime = 3.2f;
    public Vector2 randomCheerInterval = new Vector2(22f, 40f);

    string line = "";
    float slide;            // 0 = off screen, 1 = fully in
    float showTimer;
    float randomTimer;
    float cooldown;
    bool bigCheer;
    GUIStyle bubbleStyle;
    Texture2D bubbleTex;

    struct Confetti { public Vector2 pos, vel; public Color color; public float life, spin; }
    readonly List<Confetti> confetti = new List<Confetti>();

    static readonly Dictionary<CheerEvent, string[]> Lines = new Dictionary<CheerEvent, string[]>
    {
        { CheerEvent.Greet,       new[] { "Let's GO! Throw 'em off the roof!", "Big day at the office! Go get 'em!" } },
        { CheerEvent.Random,      new[] { "You got this!", "Go go go!", "Show 'em who's boss!", "I believe in you!",
                                          "Turtle power!", "Slow and steady... NOT today!", "Lookin' strong!" } },
        { CheerEvent.RingOut,     new[] { "INTO THE DIRT!", "Ring-out! Beautiful!", "That's a crater!", "Gravity says hi!" } },
        { CheerEvent.PlayerDied,  new[] { "Shake it off, champ!", "Nice crater though!", "Get back up there!", "Ouch... you got this!" } },
        { CheerEvent.WindowSmash, new[] { "CRASH! Love it!", "Who needs windows?", "Window seat!" } },
        { CheerEvent.Bounce,      new[] { "BOING!!", "What a ride!", "Bounced right back!" } },
        { CheerEvent.Tackle,      new[] { "WHAT A TACKLE!", "Spear!!", "Flattened!" } },
        { CheerEvent.Throw,       new[] { "Yeet!", "Nice throw!", "Send 'em!" } },
        { CheerEvent.Ride,        new[] { "Yee-haw!", "Ride 'em!", "Office surfing!" } },
        { CheerEvent.DoubleJump,  new[] { "DOUBLE JUMP!", "Used them as a springboard!", "To the sky!" } },
    };

    /// <summary>Tell the turtle something happened. Safe to call any time.</summary>
    public static void Notify(CheerEvent e)
    {
        if (instance == null) return;
        instance.Cheer(e);
    }

    void Awake()
    {
        instance = this;
        randomTimer = Random.Range(randomCheerInterval.x, randomCheerInterval.y);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Cheer(CheerEvent e)
    {
        // Everyday stuff (throws) only gets a cheer some of the time, and never over a bigger moment.
        if (e == CheerEvent.Throw && (Random.value > 0.4f || (showTimer > 0f && bigCheer))) return;
        if (cooldown > 0f && e != CheerEvent.PlayerDied && e != CheerEvent.RingOut) return;

        string[] options = Lines[e];
        line = options[Random.Range(0, options.Length)];
        showTimer = showTime;
        cooldown = 1.2f;
        randomTimer = Random.Range(randomCheerInterval.x, randomCheerInterval.y);
        bigCheer = e == CheerEvent.RingOut || e == CheerEvent.WindowSmash || e == CheerEvent.Bounce || e == CheerEvent.Tackle
                   || e == CheerEvent.DoubleJump;
        if (bigCheer) Burst();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool playing = ArenaGame.Instance != null && ArenaGame.Instance.State == GameState.Playing;
        if (!playing) { slide = 0f; showTimer = 0f; return; }

        cooldown -= dt;
        showTimer -= dt;
        randomTimer -= dt;
        if (randomTimer <= 0f) Cheer(CheerEvent.Random);
        slide = Mathf.MoveTowards(slide, showTimer > 0f ? 1f : 0f, dt * 3.5f);

        for (int i = confetti.Count - 1; i >= 0; i--)
        {
            var c = confetti[i];
            c.life -= dt;
            c.vel.y += 900f * dt;
            c.pos += c.vel * dt;
            c.spin += dt * 600f;
            if (c.life <= 0f) confetti.RemoveAt(i); else confetti[i] = c;
        }
    }

    void Burst()
    {
        Color[] colors = { new Color(1f, 0.3f, 0.3f), new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.8f, 1f), new Color(0.4f, 1f, 0.4f), new Color(1f, 0.5f, 1f) };
        for (int i = 0; i < 40; i++)
        {
            confetti.Add(new Confetti
            {
                pos = new Vector2(110f, -110f),
                vel = new Vector2(Random.Range(-150f, 450f), Random.Range(-750f, -350f)),
                color = colors[Random.Range(0, colors.Length)],
                life = Random.Range(1f, 1.8f),
                spin = Random.Range(0f, 360f),
            });
        }
    }

    void OnGUI()
    {
        if (slide <= 0.001f && confetti.Count == 0) return;
        if (ArenaGame.Instance == null || ArenaGame.Instance.State != GameState.Playing) return;
        GUI.depth = -10;

        float s = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float h = 1080f;
        float t = Time.unscaledTime;

        // Slide in from the left with a little overshoot; hop while cheering.
        float px = 4f;
        float tw = TurtleArt.Width * px, th = TurtleArt.Height * px;
        float ease = slide < 1f ? 1f + 2.7f * Mathf.Pow(slide - 1f, 3f) + 1.7f * Mathf.Pow(slide - 1f, 2f) : 1f;
        float x = Mathf.Lerp(-tw - 20f, 24f, ease);
        bool cheering = showTimer > 0f;
        float hop = cheering ? Mathf.Abs(Mathf.Sin(t * (bigCheer ? 11f : 7f))) * (bigCheer ? 26f : 12f) : 0f;
        float y = h - th - 18f - hop;

        int frame = cheering ? ((int)(t * 6f) % 2 == 0 ? TurtleArt.CheerA : TurtleArt.CheerB)
                             : ((int)(t * 2f) % 2 == 0 ? TurtleArt.Idle : TurtleArt.Walk);
        // Shadow on the "floor".
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(x + tw * 0.1f, h - 26f, tw * 0.8f * (1f - hop / 60f), 12f), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.DrawTexture(new Rect(x, y, tw, th), TurtleArt.Frame(frame));

        // Speech bubble.
        if (cheering && slide > 0.6f)
        {
            if (bubbleStyle == null)
            {
                bubbleTex = new Texture2D(1, 1);
                bubbleTex.SetPixel(0, 0, Color.white);
                bubbleTex.Apply();
                bubbleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(22, 22, 14, 14), wordWrap = false
                };
                bubbleStyle.normal.background = bubbleTex;
                bubbleStyle.normal.textColor = new Color(0.1f, 0.15f, 0.1f);
            }
            Vector2 size = bubbleStyle.CalcSize(new GUIContent(line));
            float pop = Mathf.Clamp01((showTime - showTimer) / 0.12f);
            float wob = 1f + Mathf.Sin(t * 10f) * 0.02f;
            Rect bubble = new Rect(x + tw * 0.75f, y - size.y * 0.35f, size.x * pop * wob, size.y * pop * wob);
            GUI.color = new Color(0f, 0f, 0f, 0.3f);
            GUI.DrawTexture(new Rect(bubble.x + 5, bubble.y + 6, bubble.width, bubble.height), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.DrawTexture(new Rect(bubble.x - 10f, bubble.yMax - 22f, 22f, 16f), bubbleTex);   // bubble tail
            if (pop > 0.9f) GUI.Label(bubble, line, bubbleStyle);
            else GUI.DrawTexture(bubble, bubbleTex);
        }

        // Confetti.
        foreach (var c in confetti)
        {
            Matrix4x4 m = GUI.matrix;
            Vector2 p = new Vector2(c.pos.x, h + c.pos.y);
            GUIUtility.RotateAroundPivot(c.spin, p * s);
            GUI.color = new Color(c.color.r, c.color.g, c.color.b, Mathf.Clamp01(c.life * 2f));
            GUI.DrawTexture(new Rect(p.x - 6f, p.y - 3f, 12f, 6f), Texture2D.whiteTexture);
            GUI.matrix = m;
        }
        GUI.color = old;
        GUI.matrix = Matrix4x4.identity;
    }
}

/// <summary>Pixel-art turtle frames, painted in code (side view, facing right).</summary>
public static class TurtleArt
{
    public const int Width = 48, Height = 36;
    public const int Idle = 0, Walk = 1, CheerA = 2, CheerB = 3;
    static Texture2D[] frames;

    public static Texture2D Frame(int i)
    {
        if (frames == null) frames = new[] { Paint(Idle), Paint(Walk), Paint(CheerA), Paint(CheerB) };
        return frames[i];
    }

    static Texture2D Paint(int frame)
    {
        var px = new Color[Width * Height];
        Color clear = new Color(0, 0, 0, 0);
        for (int i = 0; i < px.Length; i++) px[i] = clear;

        Color shellDark = new Color(0.16f, 0.42f, 0.2f), shellLight = new Color(0.36f, 0.66f, 0.3f);
        Color rim = new Color(0.78f, 0.62f, 0.26f), skin = new Color(0.56f, 0.82f, 0.42f), skinDark = new Color(0.4f, 0.66f, 0.3f);
        Color belly = new Color(0.92f, 0.82f, 0.48f), outline = new Color(0.07f, 0.14f, 0.07f), mouth = new Color(0.55f, 0.1f, 0.1f);
        bool cheer = frame == CheerA || frame == CheerB;

        void Set(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < Width && y < Height) px[y * Width + x] = c; }
        void Rect(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, c); }
        void Ellipse(float cx, float cy, float rx, float ry, Color c, System.Func<int, int, bool> mask = null)
        {
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 1f && (mask == null || mask(x, y))) Set(x, y, c);
            }
        }
        void Line(float x0, float y0, float x1, float y1, float r, Color c)
        {
            for (float k = 0f; k <= 1f; k += 0.02f) Ellipse(Mathf.Lerp(x0, x1, k), Mathf.Lerp(y0, y1, k), r, r, c);
        }

        // Legs (stubby; walking frame shuffles them).
        int step = frame == Walk ? 2 : 0;
        Rect(10 - step, 3, 14 - step, 10, skinDark);
        Rect(27 + step, 3, 31 + step, 10, skin);
        Rect(9 - step, 2, 15 - step, 3, skinDark);
        Rect(26 + step, 2, 32 + step, 3, skin);

        // Tail.
        Rect(4, 9, 8, 11, skinDark);

        // Belly plate and shell dome.
        Ellipse(21f, 11f, 15f, 3.5f, belly);
        Ellipse(21f, 11f, 15.5f, 14f, shellDark, (x, y) => y >= 12);
        Ellipse(21f, 11f, 15.5f, 14f, rim, (x, y) => y >= 11 && y <= 13);
        Ellipse(14f, 17f, 3.2f, 3f, shellLight);
        Ellipse(21.5f, 21f, 3.6f, 3.2f, shellLight);
        Ellipse(29f, 17f, 3.2f, 3f, shellLight);
        Ellipse(21.5f, 15.5f, 2.6f, 2f, shellLight);

        // Neck + head (raised when cheering).
        int lift = cheer ? 2 : 0;
        Rect(33, 11, 38, 16 + lift, skin);
        Ellipse(40.5f, 18.5f + lift, 5.5f, 5f, skin);
        Rect(41, 20 + lift, 42, 21 + lift, Color.black);                  // eye
        Set(42, 21 + lift, Color.white);
        Set(38, 17 + lift, new Color(1f, 0.6f, 0.6f));                     // cheek
        if (cheer) Rect(42, 15 + lift, 45, 16 + lift, mouth);               // open, shouting
        else { Rect(42, 16, 44, 16, outline); Set(45, 17, outline); }       // smile

        // Waving flipper when cheering.
        if (cheer)
        {
            Vector2 tip = frame == CheerA ? new Vector2(27f, 29f) : new Vector2(31f, 30f);
            Line(30f, 15f, tip.x, tip.y, 2.4f, outline);     // outlined so it reads against the shell
            Line(30f, 15f, tip.x, tip.y, 1.5f, skinDark);
        }

        // Outline pass: dark pixels around everything opaque.
        var outlined = (Color[])px.Clone();
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            if (px[y * Width + x].a > 0f) continue;
            bool edge = (x > 0 && px[y * Width + x - 1].a > 0f) || (x < Width - 1 && px[y * Width + x + 1].a > 0f) ||
                        (y > 0 && px[(y - 1) * Width + x].a > 0f) || (y < Height - 1 && px[(y + 1) * Width + x].a > 0f);
            if (edge) outlined[y * Width + x] = outline;
        }

        var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(outlined);
        tex.Apply();
        return tex;
    }
}
