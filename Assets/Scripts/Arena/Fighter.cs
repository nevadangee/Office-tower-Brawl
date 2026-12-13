using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared body for the player and the enemies: movement, facing, stun, knockback,
/// being grabbed / thrown, ring-out and respawn.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class Fighter : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 5f;
    public float acceleration = 40f;
    public float turnSpeed = 720f;
    [Tooltip("How hard this fighter is to knock around / throw. 1 = normal, higher = heavier.")]
    public float heft = 1f;

    [Header("Grab hold")]
    public float holdDistance = 1.1f;
    public float holdHeight = 0.7f;

    public Rigidbody Body { get; private set; }
    public Collider Col { get; private set; }
    public Transform Visual { get; set; }

    public bool IsStunned => stunTimer > 0f;
    public bool IsGrabbed => GrabbedBy != null;
    public bool CanAct => !IsStunned && !IsGrabbed && isGrounded;
    public Fighter GrabbedBy { get; private set; }
    public Fighter Holding { get; protected set; }
    public Vector3 Facing { get; protected set; } = Vector3.forward;

    /// <summary>Who last knocked/threw us (for ring-out scoring).</summary>
    public Fighter LastHitBy { get; private set; }
    float lastHitTime;

    public System.Action<Fighter, Fighter> OnRingOut; // (victim, attacker or null)

    protected float stunTimer;
    protected bool isGrounded;
    protected float visualTilt;      // 0 = upright, 90 = knocked flat
    protected float visualLean;      // forward lean (tackle)
    public float VisualTilt => visualTilt;
    public float VisualLean => visualLean;
    /// <summary>Turn to face the direction we move in (off for the mouse-look player).</summary>
    protected bool autoFace = true;
    /// <summary>1 = fall forward onto the face, -1 = fall backward onto the back.</summary>
    protected float fallDirection = 1f;

    // Falling off the tower / landing in the grass.
    public bool IsFalling { get; private set; }
    public bool HasLanded => landedTimer >= 0f;
    public float landedRespawnDelay = 2.5f;
    float landedTimer = -1f;
    public float TimeSinceLanded => HasLanded ? landedRespawnDelay - landedTimer : -1f;
    /// <summary>Being flung back up onto the roof after riding someone down.</summary>
    public bool IsBouncing { get; private set; }
    Coroutine bounceRoutine;
    /// <summary>0 = roof, 1 = office floor below. Where this fighter respawns.</summary>
    public int homeLevel;
    /// <summary>Which tower this fighter lives on (0 = main).</summary>
    public int homeTower;
    float prevY;
    Fighter fallAttacker;

    protected virtual void Awake()
    {
        Body = GetComponent<Rigidbody>();
        Col = GetComponent<CapsuleCollider>();
        Body.constraints = RigidbodyConstraints.FreezeRotation;
        Body.interpolation = RigidbodyInterpolation.Interpolate;
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Body.mass = 1f;
        Facing = transform.forward;
        prevY = transform.position.y;
    }

    protected virtual void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (stunTimer > 0f) stunTimer -= dt;

        isGrounded = !IsGrabbed && Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 1.3f,   // long enough for the stairs' slope
            ~0, QueryTriggerInteraction.Ignore);

        // Ground friction while knocked down (colliders are frictionless so movement feels snappy).
        if (isGrounded && IsStunned && !Body.isKinematic)
        {
            Vector3 v = Body.linearVelocity;
            Vector3 h = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), Vector3.zero, 14f * dt);
            Body.linearVelocity = new Vector3(h.x, v.y, h.z);
        }

        // Carry whoever we're holding.
        if (Holding != null)
        {
            GetHoldPose(out Vector3 hold, out Quaternion holdRot);
            Holding.Body.MovePosition(hold);
            Holding.Body.MoveRotation(holdRot);
        }

        UpdateFall(dt);
    }

    /// <summary>Where and how the fighter we're holding is carried.</summary>
    protected virtual void GetHoldPose(out Vector3 position, out Quaternion rotation)
    {
        position = transform.position + Facing * holdDistance + Vector3.up * holdHeight;
        rotation = Quaternion.LookRotation(-Facing);
    }

    void UpdateFall(float dt)
    {
        float y = transform.position.y;
        float fallSpeed = (prevY - y) / dt;   // position-based, so it also works while being carried (kinematic)
        prevY = y;

        if (IsBouncing) return;

        // Lying in our crater: wait, then respawn on the roof.
        if (HasLanded)
        {
            landedTimer -= dt;
            Stun(0.1f);
            if (landedTimer < 0f) Respawn();
            return;
        }

        ArenaGame arena = ArenaGame.Instance;
        if (arena != null)
        {
            // Went over the edge: remember who's responsible.
            bool outsideTower = !arena.IsOverTower(transform.position);   // dropping down the stairwell doesn't count
            if (!IsFalling && outsideTower && y < arena.RoofY - 3f)
            {
                IsFalling = true;
                fallAttacker = (LastHitBy != null && Time.time - lastHitTime < 6f) ? LastHitBy : null;
                if (GrabbedBy != null && fallAttacker == null) fallAttacker = GrabbedBy;
            }
            // Was falling but came down on a roof or bridge instead (e.g. after a double jump): not falling any more.
            if (IsFalling && isGrounded && Holding == null && y - 1f > arena.GroundHeightAt(transform.position) + 3f)
            {
                IsFalling = false;
                fallAttacker = null;
            }
            // Hit the grass.
            if (IsFalling && y - 1f <= arena.GroundHeightAt(transform.position) + 0.25f)
            {
                Land(arena, Mathf.Max(fallSpeed, 0f));
                return;
            }
        }

        // Safety net in case something slipped through the ground.
        float killY = arena != null ? arena.KillHeight : -50f;
        if (y < killY)
        {
            OnRingOut?.Invoke(this, IsFalling ? fallAttacker : null);
            Respawn();
        }
    }

    void Land(ArenaGame arena, float impactSpeed)
    {
        // Someone riding us down lets go -- and bounces off us, all the way back up onto the roof
        // (unless they tackled us off the edge: then they're going down too).
        Fighter rider = GrabbedBy;
        bool ridden = rider != null && rider.IsFalling && rider.BouncesOffRide;
        if (rider != null)
        {
            rider.Release(Vector3.zero, landedRespawnDelay);
            if (ridden) rider.BounceBack();
        }
        DropHeld();

        // Getting ridden into the ground leaves a much bigger hole.
        arena.SpawnCrater(transform.position, impactSpeed, ridden ? 1.8f : 1f);
        if (FirstPersonCamera.Instance != null) FirstPersonCamera.Instance.ShakeFrom(transform.position, impactSpeed);

        // Lie on top of the ground (not sunk into it) so the body is visible from the death cam.
        // The visual pivots at the feet and tips toward the head, so sample the ground along the whole body.
        Body.linearVelocity = Vector3.zero;
        Body.isKinematic = true;
        Vector3 p = transform.position;
        Vector3 headDir = Flat(Body.rotation * Vector3.forward) * fallDirection;
        float bodyLen = 2.2f * (Visual != null ? Visual.localScale.y : 1f);
        float rest = float.MinValue;
        for (int i = 0; i <= 4; i++)
            rest = Mathf.Max(rest, arena.GroundHeightAt(p + headDir * bodyLen * i / 4f));
        p.y = rest + 0.22f + 1f;   // body half-thickness above the dirt; root sits 1 m above the feet pivot
        Body.position = p;
        transform.position = p;
        visualTilt = 88f;

        IsFalling = false;
        landedTimer = landedRespawnDelay;
        Stun(landedRespawnDelay);
        OnLanded();
        OnRingOut?.Invoke(this, fallAttacker);
    }

    /// <summary>Scripted arc from the bottom of the tower back up and over the edge onto the roof.</summary>
    public void BounceBack()
    {
        if (bounceRoutine != null) StopCoroutine(bounceRoutine);
        bounceRoutine = StartCoroutine(BounceRoutine());
    }

    System.Collections.IEnumerator BounceRoutine()
    {
        ArenaGame arena = ArenaGame.Instance;
        if (arena == null) yield break;
        IsBouncing = true;
        IsFalling = false;
        fallAttacker = null;
        Body.linearVelocity = Vector3.zero;
        Body.isKinematic = true;
        OnBounce();

        // Arc back onto whichever tower is closest to where we hit the ground.
        Vector3 start = Body.position;
        int towerIndex = arena.NearestTower(start);
        Vector3 center = arena.TowerCenterWorld(towerIndex);
        float towerR = arena.TowerRadius(towerIndex);
        Vector3 outward = Flat(start - center);
        float r0 = Mathf.Max(new Vector2(start.x - center.x, start.z - center.z).magnitude, towerR);
        // Control point well outside and high above the edge so the arc clears the wall; land mid-roof.
        Vector3 ctrl = new Vector3(center.x, arena.RoofY + 45f, center.z) + outward * (r0 + 4f);
        Vector3 target = new Vector3(center.x, arena.RoofY + 1.1f, center.z) + outward * towerR * 0.45f;
        if (arena.InStairArea(target, 1.5f)) target = arena.RandomSpawnPoint(0, towerIndex);

        const float duration = 2f;
        for (float t = 0f; t < 1f; t += Time.fixedDeltaTime / duration)
        {
            float u = Mathf.SmoothStep(0f, 1f, t);
            Vector3 p = (1 - u) * (1 - u) * start + 2f * (1 - u) * u * ctrl + u * u * target;
            Body.MovePosition(p);
            yield return new WaitForFixedUpdate();
        }
        Body.position = target;
        Body.isKinematic = false;
        Body.linearVelocity = Vector3.down * 2f;
        prevY = target.y;
        Stun(0.3f);
        IsBouncing = false;
        bounceRoutine = null;
    }

    protected virtual void OnBounce() { }

    /// <summary>Whether riding someone into the ground bounces us back up (false = we go splat too).</summary>
    public virtual bool BouncesOffRide => true;

    /// <summary>Hook for subclasses (e.g. cancel a tackle) when we slam into the ground.</summary>
    protected virtual void OnLanded() { }

    protected virtual void LateUpdate()
    {
        if (Visual == null) return;
        // Short stuns (a shove) just stagger; real knockdowns tip you over.
        bool knockedDown = IsStunned && !IsGrabbed && (stunTimer > 0.45f || visualTilt > 20f);
        float targetTilt = HasLanded ? 88f : knockedDown ? 80f : 0f;   // dead = flat out
        visualTilt = Mathf.MoveTowards(visualTilt, targetTilt, 480f * Time.deltaTime);
        Visual.localRotation = Quaternion.Euler(visualTilt * fallDirection + visualLean, 0f, 0f);
    }

    /// <summary>Steer horizontal velocity toward dir * speed. Does nothing if we can't act.</summary>
    protected void Move(Vector3 dir, float speed)
    {
        if (!CanAct || Body.isKinematic) return;
        dir.y = 0f;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        Vector3 v = Body.linearVelocity;
        Vector3 horiz = new Vector3(v.x, 0f, v.z);
        horiz = Vector3.MoveTowards(horiz, dir * speed, acceleration * Time.fixedDeltaTime);
        Body.linearVelocity = new Vector3(horiz.x, v.y, horiz.z);

        if (autoFace && dir.sqrMagnitude > 0.01f) FaceTowards(dir);
    }

    protected void FaceTowards(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir.normalized);
        Body.rotation = Quaternion.RotateTowards(Body.rotation, target, turnSpeed * Time.fixedDeltaTime);
        Facing = Body.rotation * Vector3.forward;
    }

    public float HorizontalSpeed
    {
        get { Vector3 v = Body.linearVelocity; v.y = 0f; return v.magnitude; }
    }

    // ---------------- Hits ----------------

    public void Stun(float seconds) => stunTimer = Mathf.Max(stunTimer, seconds);

    public void Knockback(Vector3 velocity, Fighter attacker)
    {
        if (IsGrabbed || HasLanded || Body.isKinematic) return;
        DropHeld();
        MarkHit(attacker);
        Body.linearVelocity = new Vector3(velocity.x / heft, velocity.y, velocity.z / heft);
    }

    void MarkHit(Fighter attacker)
    {
        if (attacker == null) return;
        LastHitBy = attacker;
        lastHitTime = Time.time;
        OnAttackedBy(attacker);
    }

    /// <summary>Someone grabbed, threw, tackled or shoved us.</summary>
    protected virtual void OnAttackedBy(Fighter attacker) { }

    // ---------------- Grab ----------------

    public bool TryGrab(Fighter target)
    {
        if (target == null || target == this || target.IsGrabbed || target.HasLanded || HasLanded || target.Holding != null || Holding != null) return false;
        Holding = target;
        target.GrabbedBy = this;
        target.OnAttackedBy(this);
        target.Body.isKinematic = true;
        Physics.IgnoreCollision(Col, target.Col, true);
        return true;
    }

    /// <summary>Let go of the held fighter, optionally launching them.</summary>
    public void Release(Vector3 launchVelocity, float stun)
    {
        Fighter t = Holding;
        if (t == null) return;
        Holding = null;
        t.GrabbedBy = null;
        t.Body.isKinematic = false;
        t.Body.rotation = Quaternion.LookRotation(Flat(t.transform.forward));
        t.Body.linearVelocity = new Vector3(launchVelocity.x / t.heft, launchVelocity.y, launchVelocity.z / t.heft);
        t.Stun(stun);
        t.MarkHit(this);
        StartCoroutine(ReenableCollision(t));
    }

    System.Collections.IEnumerator ReenableCollision(Fighter t)
    {
        yield return new WaitForSeconds(0.35f);
        if (t != null) Physics.IgnoreCollision(Col, t.Col, false);
    }

    /// <summary>Drop whatever we hold with no throw (e.g. we got hit).</summary>
    public void DropHeld()
    {
        if (Holding != null) Release(Facing * 2f, 0.3f);
    }

    // ---------------- Respawn ----------------

    public virtual void Respawn()
    {
        DropHeld();
        if (GrabbedBy != null) GrabbedBy.DropHeld();
        if (bounceRoutine != null) { StopCoroutine(bounceRoutine); bounceRoutine = null; }
        IsBouncing = false;
        landedTimer = -1f;
        IsFalling = false;
        fallAttacker = null;
        Body.isKinematic = false;
        Body.linearVelocity = Vector3.zero;
        Body.position = ArenaGame.Instance != null ? ArenaGame.Instance.RandomSpawnPoint(homeLevel, homeTower) : Vector3.up;
        transform.position = Body.position;
        stunTimer = 0.5f;
        visualTilt = 0f;
        prevY = Body.position.y;
        LastHitBy = null;
    }

    protected static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
    }

    /// <summary>Nearest other fighter inside range and within a cone in front of us.</summary>
    protected Fighter FindTargetInFront(float range, float maxAngle)
    {
        Fighter best = null;
        float bestDist = float.MaxValue;
        foreach (Fighter f in All)
        {
            if (f == this || f.IsGrabbed || f.HasLanded) continue;
            Vector3 to = f.transform.position - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d > range || d < 0.001f) continue;
            if (Vector3.Angle(Facing, to) > maxAngle) continue;
            if (d < bestDist) { bestDist = d; best = f; }
        }
        return best;
    }

    public static readonly List<Fighter> All = new List<Fighter>();
    protected virtual void OnEnable() => All.Add(this);
    protected virtual void OnDisable() => All.Remove(this);
}
