using UnityEngine;

/// <summary>
/// Simple opponent: wanders the arena, chases the player when close and shoves them.
/// Steers away from the edge so it doesn't walk off on its own.
/// </summary>
public class EnemyFighter : Fighter
{
    public float chaseRange = 9f;
    public float shoveRange = 1.4f;
    public float shoveSpeed = 8f;
    public float shoveCooldown = 1.5f;
    public float edgeMargin = 2f;

    [Header("Mood")]
    [Tooltip("How long an enemy stays angry at you after you attack it.")]
    public float hostileDuration = 25f;
    public float chillSpeedMultiplier = 0.55f;

    public EnemyType Type { get; private set; }
    /// <summary>Chill by default; angry (chases and shoves you) for a while after you attack it.</summary>
    public bool IsHostile => hostileTimer > 0f;
    public float TimeSinceProvoked => Time.time - provokedAt;
    float hostileTimer, idleTimer, provokedAt = -100f;
    public bool IsChasing { get; private set; }
    public float LastShoveTime { get; private set; } = -10f;

    Vector3 wanderTarget;
    float wanderTimer, shoveTimer;

    protected override void Awake()
    {
        base.Awake();
        walkSpeed = 3.5f;
        shoveTimer = Random.Range(0.5f, shoveCooldown);
    }

    /// <summary>Give this enemy its look and its personality.</summary>
    public void Setup(EnemyType type)
    {
        Type = type;
        switch (type)
        {
            case EnemyType.Businessman: // all-rounder
                walkSpeed = 3.6f; shoveSpeed = 8f; shoveCooldown = 1.5f; chaseRange = 9f; heft = 1f; break;
            case EnemyType.Security:    // spots you from far away, shoves hard
                walkSpeed = 3.3f; shoveSpeed = 10f; shoveCooldown = 1.7f; chaseRange = 13f; heft = 1.15f; break;
            case EnemyType.ITGuy:       // quick and annoying, but light
                walkSpeed = 4.6f; shoveSpeed = 6f; shoveCooldown = 1.0f; chaseRange = 8f; heft = 0.8f; break;
            case EnemyType.Boss:        // slow, heavy, huge shove
                walkSpeed = 2.7f; shoveSpeed = 13f; shoveCooldown = 2.2f; chaseRange = 10f; heft = 1.5f; shoveRange = 1.6f; break;
        }
        CharacterLook.Build(Visual, type, this);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        IsChasing = false;
        float dt = Time.fixedDeltaTime;
        if (hostileTimer > 0f && !IsGrabbed) hostileTimer -= dt;
        if (!CanAct) return;

        shoveTimer -= dt;
        ArenaGame arena = ArenaGame.Instance;
        PlayerFighter player = arena != null ? arena.Player : null;

        Vector3 desired;
        float speed = walkSpeed;

        Vector3 toPlayer = player != null ? player.transform.position - transform.position : Vector3.positiveInfinity;
        toPlayer.y = 0f;

        bool sameLevel = player != null && Mathf.Abs(player.transform.position.y - transform.position.y) < 2f;
        if (IsHostile && player != null && !player.IsGrabbed && sameLevel && toPlayer.magnitude < chaseRange)
        {
            IsChasing = true;
            desired = toPlayer.normalized;
            speed = walkSpeed * 1.2f;

            if (toPlayer.magnitude < shoveRange && shoveTimer <= 0f && !player.IsTackling)
            {
                shoveTimer = shoveCooldown;
                LastShoveTime = Time.time;
                player.Knockback(Flat(toPlayer) * shoveSpeed + Vector3.up * 2f, this);
                player.Stun(0.35f);
                visualLean = 35f;
            }
        }
        else if (idleTimer > 0f)
        {
            // Chilling: just standing around for a bit.
            idleTimer -= dt;
            desired = Vector3.zero;
        }
        else
        {
            speed = IsHostile ? walkSpeed : walkSpeed * chillSpeedMultiplier;
            wanderTimer -= dt;
            bool arrived = (wanderTarget - transform.position).sqrMagnitude < 1f;
            if (arrived && !IsHostile) idleTimer = Random.Range(1.5f, 5f);
            if (wanderTimer <= 0f || arrived)
            {
                // Wander on whichever level we're on (roof or office).
                int level = arena != null && transform.position.y < arena.RoofY - 2f ? 1 : 0;
                wanderTarget = arena != null ? arena.RandomSpawnPoint(level, homeTower) : transform.position;
                wanderTimer = Random.Range(4f, 8f);
            }
            desired = Flat(wanderTarget - transform.position);
        }

        // Keep away from the rim.
        if (arena != null)
        {
            // Relative to our home tower (on a bridge this pulls us back home along it).
            Vector3 fromCenter = transform.position - arena.TowerCenterWorld(homeTower);
            fromCenter.y = 0f;
            float dist = fromCenter.magnitude;
            float limit = arena.TowerRadius(homeTower) - edgeMargin;
            if (dist > limit)
            {
                float t = Mathf.Clamp01((dist - limit) / edgeMargin);
                desired = Vector3.Lerp(desired, -fromCenter.normalized, t).normalized;
            }
        }

        Move(desired, speed);
        visualLean = Mathf.MoveTowards(visualLean, 0f, 120f * dt);
    }

    protected override void OnAttackedBy(Fighter attacker)
    {
        if (!(attacker is PlayerFighter)) return;
        if (!IsHostile) provokedAt = Time.time;
        hostileTimer = hostileDuration;
        idleTimer = 0f;
    }

    public override void Respawn()
    {
        base.Respawn();
        hostileTimer = 0f;   // fresh start: back to chilling
        idleTimer = 0f;
    }
}
