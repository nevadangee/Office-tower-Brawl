using System.Collections.Generic;
using UnityEngine;

public enum EnemyType { Businessman, Security, ITGuy, Boss }
public enum CharacterType { Player, Businessman, Security, ITGuy, Boss }

/// <summary>
/// Builds a blocky office-worker character out of primitives and animates it procedurally:
/// walk cycle, shove, flailing while grabbed / falling, dizzy eyes + stars when knocked down.
/// Lives on the fighter's Visual transform (pivot at the feet).
/// </summary>
public class CharacterLook : MonoBehaviour
{
    public CharacterType type;
    public bool IsPlayer => type == CharacterType.Player;
    /// <summary>Where a first-person camera sits (between the eyes).</summary>
    public Transform EyeAnchor { get; private set; }

    Fighter fighter;
    EnemyFighter enemy;
    PlayerFighter player;
    Transform hips, torso, head, legL, legR, armL, armR, stars;
    GameObject eyesOpen, eyesDizzy;
    Transform shades;
    readonly List<Transform> brows = new List<Transform>();
    GameObject frown, smile;
    Transform alert;
    float walkPhase, blinkTimer, baseScale = 1f;

    static readonly Color[] SkinTones =
    {
        new Color(1f, 0.84f, 0.7f), new Color(0.92f, 0.7f, 0.52f),
        new Color(0.7f, 0.5f, 0.36f), new Color(0.45f, 0.31f, 0.22f)
    };
    static readonly Color[] HairColors =
    {
        new Color(0.12f, 0.1f, 0.08f), new Color(0.4f, 0.25f, 0.12f),
        new Color(0.85f, 0.7f, 0.4f), new Color(0.6f, 0.2f, 0.1f), new Color(0.55f, 0.55f, 0.55f)
    };

    // ---------------------------------------------------------------- build

    public static CharacterLook Build(Transform visual, EnemyType type, Fighter fighter) =>
        Build(visual, (CharacterType)((int)type + 1), fighter);

    public static CharacterLook Build(Transform visual, CharacterType type, Fighter fighter)
    {
        var look = visual.gameObject.AddComponent<CharacterLook>();
        look.type = type;
        look.fighter = fighter;
        look.enemy = fighter as EnemyFighter;
        look.player = fighter as PlayerFighter;
        look.BuildBody();
        return look;
    }

    void BuildBody()
    {
        Color skin = Pick(SkinTones);
        Color hair = Pick(HairColors);
        Color black = new Color(0.06f, 0.06f, 0.07f);
        Color white = new Color(0.95f, 0.95f, 0.95f);

        // Outfit per type.
        Color top, pants, shoes;
        switch (type)
        {
            case CharacterType.Player:
                top = new Color(0.15f, 0.35f, 0.85f); pants = top * 0.8f; shoes = new Color(0.9f, 0.9f, 0.9f); break;
            case CharacterType.Security:
                top = new Color(0.55f, 0.66f, 0.82f); pants = new Color(0.1f, 0.13f, 0.28f); shoes = black; break;
            case CharacterType.ITGuy:
                top = Pick(new[] { new Color(0.3f, 0.55f, 0.35f), new Color(0.55f, 0.25f, 0.55f), new Color(0.85f, 0.45f, 0.15f) });
                pants = new Color(0.2f, 0.3f, 0.5f); shoes = white; break;
            case CharacterType.Boss:
                top = new Color(0.36f, 0.36f, 0.4f); pants = top; shoes = new Color(0.25f, 0.13f, 0.06f);
                hair = new Color(0.75f, 0.75f, 0.75f); baseScale = 1.15f; break;
            default:
                top = new Color(0.14f, 0.16f, 0.22f); pants = top; shoes = black; break;
        }
        transform.localScale = Vector3.one * baseScale;

        // Hips/torso.
        hips = Pivot("Hips", transform, new Vector3(0f, 0.95f, 0f));
        torso = Pivot("Torso", hips, Vector3.zero);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.36f, 0f), new Vector3(0.64f, 0.72f, 0.36f), top);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(0.62f, 0.08f, 0.34f), black); // belt

        // Legs.
        legL = Leg(-0.17f, pants, shoes);
        legR = Leg(0.17f, pants, shoes);

        // Arms (sleeves = top colour, hands = skin).
        armL = Arm(-0.42f, top, skin);
        armR = Arm(0.42f, top, skin);

        // Head.
        head = Pivot("Head", torso, new Vector3(0f, 0.74f, 0f));
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0f), new Vector3(0.16f, 0.12f, 0.16f), skin); // neck
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.32f, 0f), new Vector3(0.44f, 0.44f, 0.42f), skin);
        BuildFace(black, white);

        // Type-specific details.
        switch (type)
        {
            case CharacterType.Player: DressPlayer(white, hair, skin); break;
            case CharacterType.Businessman: DressBusinessman(white, hair); break;
            case CharacterType.Security: DressSecurity(black, hair); break;
            case CharacterType.ITGuy: DressITGuy(black, hair, top); break;
            case CharacterType.Boss: DressBoss(white, hair, top); break;
        }

        // Dizzy stars (hidden until knocked down).
        stars = Pivot("Stars", head, new Vector3(0f, 0.68f, 0f));
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f;
            var s = Part(stars, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.35f, 0f, Mathf.Sin(a) * 0.35f),
                         Vector3.one * 0.11f, new Color(1f, 0.9f, 0.2f));
            s.localRotation = Quaternion.Euler(45f, 45f, 0f);
        }
        stars.gameObject.SetActive(false);

        EyeAnchor = Pivot("EyeAnchor", head, new Vector3(0f, 0.37f, 0.24f));

        // First person: you don't see the inside of your own head, but it still casts a shadow.
        if (IsPlayer) SetFirstPerson(true);
    }

    /// <summary>Hide our own head from the camera in first person; show it for the third-person death cam.</summary>
    public void SetFirstPerson(bool firstPerson)
    {
        var mode = firstPerson ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (var r in head.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
    }

    void DressPlayer(Color white, Color hair, Color skin)
    {
        // Tracksuit brawler: white side stripes, red headband, fingerless gloves.
        Color red = new Color(0.85f, 0.12f, 0.12f);
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.57f, -0.02f), new Vector3(0.46f, 0.12f, 0.46f), hair);
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.47f, 0f), new Vector3(0.46f, 0.07f, 0.44f), red);
        Part(head, PrimitiveType.Cube, new Vector3(-0.1f, 0.44f, -0.26f), new Vector3(0.06f, 0.2f, 0.03f), red); // headband tails
        Part(head, PrimitiveType.Cube, new Vector3(0.06f, 0.42f, -0.26f), new Vector3(0.06f, 0.16f, 0.03f), red);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.185f), new Vector3(0.05f, 0.7f, 0.02f), white);  // zip
        Part(torso, PrimitiveType.Cube, new Vector3(-0.2f, 0.58f, 0.185f), new Vector3(0.1f, 0.1f, 0.02f), red);  // chest logo
        foreach (Transform arm in new[] { armL, armR })
        {
            float side = arm == armL ? -1f : 1f;
            Part(arm, PrimitiveType.Cube, new Vector3(0.1f * side, -0.28f, 0f), new Vector3(0.02f, 0.6f, 0.06f), white);
            Part(arm.Find("Hand"), PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.19f, 0.1f, 0.19f), new Color(0.1f, 0.1f, 0.1f));
        }
        foreach (Transform leg in new[] { legL, legR })
        {
            float side = leg == legL ? -1f : 1f;
            Part(leg, PrimitiveType.Cube, new Vector3(0.125f * side, -0.42f, 0f), new Vector3(0.02f, 0.86f, 0.06f), white);
        }
    }

    void BuildFace(Color black, Color white)
    {
        float z = 0.215f;
        // Eye root sits at eye height so blinking (squashing Y) closes them in place.
        eyesOpen = new GameObject("Eyes");
        eyesOpen.transform.SetParent(head, false);
        eyesOpen.transform.localPosition = new Vector3(0f, 0.36f, 0f);
        foreach (float x in new[] { -0.1f, 0.1f })
        {
            Part(eyesOpen.transform, PrimitiveType.Cube, new Vector3(x, 0f, z), new Vector3(0.1f, 0.09f, 0.02f), white);
            Part(eyesOpen.transform, PrimitiveType.Cube, new Vector3(x, -0.005f, z + 0.01f), new Vector3(0.05f, 0.06f, 0.02f), black);
        }
        // Angry slanted brows.
        foreach (float x in new[] { -0.1f, 0.1f })
        {
            var brow = Part(head, PrimitiveType.Cube, new Vector3(x, 0.45f, z), new Vector3(0.14f, 0.035f, 0.03f), black);
            brow.localRotation = Quaternion.Euler(0f, 0f, x < 0 ? -18f : 18f);
            brows.Add(brow);
        }

        // X_X eyes for when they're knocked out.
        eyesDizzy = new GameObject("DizzyEyes");
        eyesDizzy.transform.SetParent(head, false);
        foreach (float x in new[] { -0.1f, 0.1f })
        {
            for (int k = 0; k < 2; k++)
            {
                var bar = Part(eyesDizzy.transform, PrimitiveType.Cube, new Vector3(x, 0.36f, z), new Vector3(0.13f, 0.03f, 0.02f), black);
                bar.localRotation = Quaternion.Euler(0f, 0f, k == 0 ? 45f : -45f);
            }
        }
        eyesDizzy.SetActive(false);

        // Mouth: grumpy line when angry, little smile when chill.
        Color lips = new Color(0.35f, 0.12f, 0.1f);
        frown = Part(head, PrimitiveType.Cube, new Vector3(0f, 0.2f, z), new Vector3(0.16f, 0.03f, 0.02f), lips).gameObject;
        smile = new GameObject("Smile");
        smile.transform.SetParent(head, false);
        Part(smile.transform, PrimitiveType.Cube, new Vector3(0f, 0.19f, z), new Vector3(0.1f, 0.03f, 0.02f), lips);
        Part(smile.transform, PrimitiveType.Cube, new Vector3(-0.065f, 0.21f, z), new Vector3(0.04f, 0.03f, 0.02f), lips);
        Part(smile.transform, PrimitiveType.Cube, new Vector3(0.065f, 0.21f, z), new Vector3(0.04f, 0.03f, 0.02f), lips);

        // Red "!" that pops up over the head when they get provoked.
        alert = Pivot("Alert", head, new Vector3(0f, 1.05f, 0f));
        Color red = new Color(0.95f, 0.15f, 0.1f);
        Part(alert, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.1f, 0.3f, 0.1f), red);
        Part(alert, PrimitiveType.Cube, new Vector3(0f, -0.12f, 0f), new Vector3(0.1f, 0.1f, 0.1f), red);
        alert.gameObject.SetActive(false);
    }

    void DressBusinessman(Color white, Color hair)
    {
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.56f, -0.03f), new Vector3(0.46f, 0.1f, 0.46f), hair);       // neat hair
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.42f, -0.2f), new Vector3(0.46f, 0.26f, 0.08f), hair);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.5f, 0.17f), new Vector3(0.22f, 0.42f, 0.04f), white);     // shirt V
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0.195f), new Vector3(0.08f, 0.4f, 0.03f), new Color(0.78f, 0.1f, 0.12f)); // tie
        // Briefcase in the right hand.
        Transform hand = armR.Find("Hand");
        Part(hand, PrimitiveType.Cube, new Vector3(0f, -0.2f, 0f), new Vector3(0.12f, 0.32f, 0.44f), new Color(0.38f, 0.22f, 0.1f));
        Part(hand, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.05f, 0.05f, 0.16f), new Color(0.15f, 0.1f, 0.05f));
    }

    void DressSecurity(Color black, Color hair)
    {
        Color navy = new Color(0.1f, 0.13f, 0.28f);
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.58f, 0f), new Vector3(0.48f, 0.14f, 0.46f), navy);         // cap
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.52f, 0.28f), new Vector3(0.46f, 0.04f, 0.18f), navy);       // brim
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.6f, 0.235f), new Vector3(0.1f, 0.08f, 0.02f), new Color(0.95f, 0.78f, 0.2f)); // badge
        shades = Part(head, PrimitiveType.Cube, new Vector3(0f, 0.37f, 0.235f), new Vector3(0.42f, 0.1f, 0.03f), black); // shades
        Part(torso, PrimitiveType.Cube, new Vector3(-0.17f, 0.52f, 0.185f), new Vector3(0.1f, 0.1f, 0.02f), new Color(0.95f, 0.78f, 0.2f)); // chest badge
        Part(torso, PrimitiveType.Cube, new Vector3(0.22f, 0.03f, 0.19f), new Vector3(0.1f, 0.16f, 0.06f), black);  // radio on belt
        Part(torso, PrimitiveType.Cube, new Vector3(0.22f, 0.15f, 0.19f), new Vector3(0.015f, 0.1f, 0.015f), black);
    }

    void DressITGuy(Color black, Color hair, Color hoodie)
    {
        Part(head, PrimitiveType.Cube, new Vector3(0.03f, 0.57f, 0f), new Vector3(0.48f, 0.14f, 0.46f), hair);      // messy hair
        Part(head, PrimitiveType.Cube, new Vector3(-0.12f, 0.62f, 0.12f), new Vector3(0.14f, 0.1f, 0.14f), hair);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.72f, -0.2f), new Vector3(0.48f, 0.22f, 0.14f), hoodie * 0.85f); // hood
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0.185f), new Vector3(0.38f, 0.14f, 0.02f), hoodie * 0.8f); // pocket
        // Square nerd glasses: open frames around each eye + bridge.
        foreach (float x in new[] { -0.1f, 0.1f })
        {
            Part(head, PrimitiveType.Cube, new Vector3(x, 0.425f, 0.235f), new Vector3(0.16f, 0.025f, 0.015f), black);
            Part(head, PrimitiveType.Cube, new Vector3(x, 0.295f, 0.235f), new Vector3(0.16f, 0.025f, 0.015f), black);
            Part(head, PrimitiveType.Cube, new Vector3(x - 0.07f, 0.36f, 0.235f), new Vector3(0.025f, 0.15f, 0.015f), black);
            Part(head, PrimitiveType.Cube, new Vector3(x + 0.07f, 0.36f, 0.235f), new Vector3(0.025f, 0.15f, 0.015f), black);
        }
        // Headphones around the neck.
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(0.34f, 0.06f, 0.3f), black);
        // Lanyard + ID card.
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.19f), new Vector3(0.1f, 0.14f, 0.02f), Color.white);
    }

    void DressBoss(Color white, Color hair, Color suit)
    {
        // Bald with grey sides, big moustache.
        Part(head, PrimitiveType.Cube, new Vector3(-0.22f, 0.36f, -0.04f), new Vector3(0.04f, 0.16f, 0.3f), hair);
        Part(head, PrimitiveType.Cube, new Vector3(0.22f, 0.36f, -0.04f), new Vector3(0.04f, 0.16f, 0.3f), hair);
        Part(head, PrimitiveType.Cube, new Vector3(0f, 0.27f, 0.225f), new Vector3(0.26f, 0.06f, 0.04f), hair);
        // Belly, waistcoat, gold tie, pocket square, watch.
        Part(torso, PrimitiveType.Sphere, new Vector3(0f, 0.25f, 0.12f), new Vector3(0.6f, 0.55f, 0.42f), suit);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.52f, 0.17f), new Vector3(0.22f, 0.36f, 0.04f), white);
        Part(torso, PrimitiveType.Cube, new Vector3(0f, 0.46f, 0.2f), new Vector3(0.09f, 0.36f, 0.03f), new Color(0.95f, 0.75f, 0.15f));
        Part(torso, PrimitiveType.Cube, new Vector3(-0.2f, 0.6f, 0.19f), new Vector3(0.1f, 0.06f, 0.02f), new Color(0.8f, 0.15f, 0.2f));
        Part(armL.Find("Hand"), PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(0.2f, 0.06f, 0.22f), new Color(0.95f, 0.75f, 0.15f));
    }

    Transform Leg(float x, Color pants, Color shoes)
    {
        Transform p = Pivot(x < 0 ? "LegL" : "LegR", hips, new Vector3(x, 0f, 0f));
        Part(p, PrimitiveType.Cube, new Vector3(0f, -0.42f, 0f), new Vector3(0.24f, 0.86f, 0.26f), pants);
        Part(p, PrimitiveType.Cube, new Vector3(0f, -0.89f, 0.06f), new Vector3(0.26f, 0.12f, 0.38f), shoes);
        return p;
    }

    Transform Arm(float x, Color sleeve, Color skin)
    {
        Transform p = Pivot(x < 0 ? "ArmL" : "ArmR", torso, new Vector3(x, 0.64f, 0f));
        Part(p, PrimitiveType.Cube, new Vector3(0f, -0.28f, 0f), new Vector3(0.19f, 0.6f, 0.22f), sleeve);
        Transform hand = Pivot("Hand", p, new Vector3(0f, -0.64f, 0f));
        Part(hand, PrimitiveType.Cube, Vector3.zero, new Vector3(0.17f, 0.17f, 0.17f), skin);
        return p;
    }

    static Transform Pivot(string name, Transform parent, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    static Transform Part(Transform parent, PrimitiveType shape, Vector3 localPos, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(shape);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().material.color = color;
        return go.transform;
    }

    static Color Pick(IList<Color> list) => list[Random.Range(0, list.Count)];

    // ---------------------------------------------------------------- animate

    void LateUpdate()
    {
        if (fighter == null) return;
        float dt = Time.deltaTime;
        float t = Time.time;

        bool ko = fighter.IsStunned && !fighter.IsGrabbed;
        bool flailing = fighter.IsGrabbed || fighter.IsFalling;
        bool shoving = enemy != null && t - enemy.LastShoveTime < 0.3f;
        float speed = fighter.HorizontalSpeed;

        Quaternion legLRot, legRRot, armLRot, armRRot, headRot = Quaternion.identity;
        float bob = 0f;

        bool holding = fighter.Holding != null;
        bool driving = player != null && (player.IsDriving || player.IsTackleFalling);
        bool tackling = player != null && player.IsTackling && !driving;

        if (player != null && player.IsRiding)
        {
            // Riding someone down: surfer stance, arms out for balance.
            float wobble = Mathf.Sin(t * 9f) * 12f;
            armLRot = Quaternion.Euler(wobble, 0f, -85f);
            armRRot = Quaternion.Euler(-wobble, 0f, 85f);
            legLRot = Quaternion.Euler(-25f, 0f, -8f);
            legRRot = Quaternion.Euler(20f, 0f, 8f);
        }
        else if (player != null && !fighter.HasLanded && (holding || tackling))
        {
            float f = Mathf.Sin(t * 14f) * 6f;
            if (driving)       { armLRot = Quaternion.Euler(-95f, 0f, 30f);  armRRot = Quaternion.Euler(-95f, 0f, -30f); }  // bear hug
            else if (tackling) { armLRot = Quaternion.Euler(-110f, 0f, 12f); armRRot = Quaternion.Euler(-110f, 0f, -12f); } // dive
            else               { armLRot = Quaternion.Euler(-172f + f, 0f, -12f); armRRot = Quaternion.Euler(-172f - f, 0f, 12f); } // overhead press
            float run = driving || tackling ? Mathf.Sin(t * 22f) * 40f : Mathf.Sin(walkPhase) * 25f * Mathf.Clamp01(speed / 3f);
            walkPhase += dt * (2f + speed * 2.4f);
            legLRot = Quaternion.Euler(run, 0f, 0f);
            legRRot = Quaternion.Euler(-run, 0f, 0f);
        }
        else if (flailing)
        {
            // Panic: arms windmill, legs kick.
            float f = t * 18f;
            armLRot = Quaternion.Euler(-150f + Mathf.Sin(f) * 40f, 0f, -25f);
            armRRot = Quaternion.Euler(-150f + Mathf.Sin(f + 2f) * 40f, 0f, 25f);
            legLRot = Quaternion.Euler(Mathf.Sin(f * 1.3f) * 45f, 0f, -10f);
            legRRot = Quaternion.Euler(-Mathf.Sin(f * 1.3f) * 45f, 0f, 10f);
            if (!IsPlayer) headRot = Quaternion.Euler(-15f, Mathf.Sin(f * 0.7f) * 25f, 0f); // keep the FP camera steady
        }
        else if (ko)
        {
            // Sprawled out like a starfish.
            armLRot = Quaternion.Euler(0f, 0f, -80f);
            armRRot = Quaternion.Euler(0f, 0f, 80f);
            legLRot = Quaternion.Euler(0f, 0f, -20f);
            legRRot = Quaternion.Euler(0f, 0f, 20f);
            if (!IsPlayer) headRot = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 10f);
        }
        else if (shoving)
        {
            // Both arms shove forward, front leg planted.
            armLRot = Quaternion.Euler(-90f, 0f, 8f);
            armRRot = Quaternion.Euler(-90f, 0f, -8f);
            legLRot = Quaternion.Euler(-25f, 0f, 0f);
            legRRot = Quaternion.Euler(20f, 0f, 0f);
        }
        else
        {
            // Walk cycle scaled by speed, with a little idle sway when standing.
            float amount = Mathf.Clamp01(speed / 4f);
            if (player != null && player.IsRunning) amount *= 1.4f;
            walkPhase += dt * (2f + speed * 2.4f);
            float swing = Mathf.Sin(walkPhase) * 38f * amount;
            legLRot = Quaternion.Euler(swing, 0f, 0f);
            legRRot = Quaternion.Euler(-swing, 0f, 0f);
            // Angry, slightly raised fists when chasing.
            float guard = enemy != null && enemy.IsChasing ? -35f : 0f;
            armLRot = Quaternion.Euler(-swing * 0.9f + guard, 0f, -6f);
            armRRot = Quaternion.Euler(swing * 0.9f + guard, 0f, 6f);
            bob = Mathf.Abs(Mathf.Cos(walkPhase)) * 0.05f * amount + Mathf.Sin(t * 2f) * 0.01f;
        }

        float k = 1f - Mathf.Exp(-18f * dt);
        legL.localRotation = Quaternion.Slerp(legL.localRotation, legLRot, k);
        legR.localRotation = Quaternion.Slerp(legR.localRotation, legRRot, k);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, armLRot, k);
        armR.localRotation = Quaternion.Slerp(armR.localRotation, armRRot, k);
        head.localRotation = Quaternion.Slerp(head.localRotation, headRot, k);
        hips.localPosition = new Vector3(0f, 0.95f + bob, 0f);

        // Face: X_X + stars when down, otherwise blink now and then.
        eyesDizzy.SetActive(ko || fighter.HasLanded);
        eyesOpen.SetActive(!(ko || fighter.HasLanded));
        stars.gameObject.SetActive(ko || fighter.HasLanded);
        if (shades != null) shades.gameObject.SetActive(!(ko || fighter.HasLanded)); // knocked off to show X_X
        if (stars.gameObject.activeSelf) stars.localRotation = Quaternion.Euler(0f, t * 270f, 0f);

        // Mood: chill (raised brows + smile) or angry (slanted brows + frown, "!" pops when provoked).
        bool angry = enemy == null || enemy.IsHostile;
        for (int i = 0; i < brows.Count; i++)
        {
            float sign = brows[i].localPosition.x < 0f ? 1f : -1f;
            float target = angry ? -18f * sign : 8f * sign;
            brows[i].localRotation = Quaternion.Slerp(brows[i].localRotation, Quaternion.Euler(0f, 0f, target), k);
        }
        frown.SetActive(angry || ko || fighter.HasLanded);
        smile.SetActive(!(angry || ko || fighter.HasLanded));
        bool showAlert = enemy != null && enemy.IsHostile && enemy.TimeSinceProvoked < 1.5f && !fighter.HasLanded;
        alert.gameObject.SetActive(showAlert);
        if (showAlert)
        {
            float pop = Mathf.Clamp01(enemy.TimeSinceProvoked / 0.15f);
            alert.localScale = Vector3.one * (pop * (1f + Mathf.Sin(t * 20f) * 0.08f));
            alert.rotation = Quaternion.LookRotation(Camera.main != null ? Camera.main.transform.forward : Vector3.forward);
        }

        blinkTimer -= dt;
        if (blinkTimer <= 0f) blinkTimer = Random.Range(2f, 5f);
        Vector3 es = eyesOpen.transform.localScale;
        es.y = blinkTimer < 0.12f ? 0.15f : 1f;
        eyesOpen.transform.localScale = es;
    }
}
