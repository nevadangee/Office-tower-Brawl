using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Player controls.
///   Move:   WASD / arrows / left stick
///   Run:    Left Shift / left stick click / right trigger
///   Jump:   Space / gamepad South (A / Cross)
///   Ride:   Right mouse / R / gamepad East (B / Circle) while holding someone -> surf on them for 2.5 s
///   In the air holding someone + Action -> slam them down and launch yourself up (double jump)
///   Action: Left mouse / E / gamepad West (X / Square)
///     - Walking + Action near someone  -> GRAPPLE (grab them)
///     - Holding someone + Action        -> THROW them where you face
///     - Running + Action                -> TACKLE (dash forward; on hit you grab them and drive them forward)
/// </summary>
public class PlayerFighter : Fighter
{
    [Header("Run")]
    public float runSpeed = 9f;
    [Tooltip("Fraction of runSpeed you need to be moving at for Action to become a tackle.")]
    public float tackleSpeedThreshold = 0.7f;

    [Header("Grapple")]
    public float grabRange = 2.2f;
    [Tooltip("How far off the crosshair (degrees) a grab can still connect.")]
    public float grabAngle = 45f;
    [Tooltip("Walking speed while carrying someone (x walkSpeed). You're pumped -- you go faster.")]
    public float carrySpeedMultiplier = 1.3f;
    [Tooltip("Sprinting speed while carrying someone (x runSpeed).")]
    public float carryRunMultiplier = 1.1f;
    public float throwSpeed = 14f;
    public float throwUpSpeed = 5f;
    public float throwStun = 1.2f;
    [Tooltip("Held enemies break free after this long.")]
    public float maxHoldTime = 3f;

    [Header("Tackle")]
    public float tackleSpeed = 17f;
    public float tackleDuration = 0.35f;
    public float tackleHitRadius = 0.9f;
    public float tackleKnockback = 13f;
    public float tackleKnockUp = 4f;
    public float tackleStun = 1.6f;
    public float tackleMissRecovery = 0.6f;
    public float tackleHitRecovery = 0.25f;
    public float tackleCooldown = 0.8f;
    [Tooltip("After a tackle connects you grab them and keep driving forward this long.")]
    public float tackleDriveTime = 0.5f;
    public float tackleDriveSpeedMultiplier = 0.75f;

    [Header("Jump")]
    public float jumpSpeed = 6.5f;
    [Tooltip("Steering while airborne (m/s per second).")]
    public float airControl = 10f;

    [Header("Ride (surf on whoever you're holding)")]
    public float rideDuration = 2.5f;
    public float rideSpeed = 11f;

    [Header("Air slam (double jump)")]
    public float slamDownSpeed = 28f;
    public float slamLaunchUp = 15f;
    public float slamLaunchForward = 5f;

    [Header("First-person look")]
    public float mouseSensitivity = 0.12f;
    public float padLookSpeed = 160f;

    public CharacterLook Look { get; set; }
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public Fighter AimTarget { get; private set; }
    public bool CanTackleNow => IsRunning && CanAct && Holding == null && tackleCooldownTimer <= 0f
                                && HorizontalSpeed >= runSpeed * tackleSpeedThreshold;
    public bool IsDriving => driving;
    /// <summary>Surfing on the person you're holding (timed on a roof, unlimited once you're falling).</summary>
    public bool IsRiding => Holding != null && !tackleFall && (rideTimer > 0f || IsFalling);
    /// <summary>Tackled someone off an edge: you're going down with them.</summary>
    public bool IsTackleFalling => tackleFall;
    public float RideTimeLeft => rideTimer;
    /// <summary>Last death was from tackling someone off an edge.</summary>
    public bool KnockedOut { get; private set; }
    public override bool BouncesOffRide => !tackleFall;

    public bool IsTackling => tackleTimer > 0f || driving;
    public bool IsRunning { get; private set; }
    public string LastActionText { get; private set; } = "";

    Vector3 moveInput;
    bool actionPressed, jumpPressed, ridePressed;
    float rideTimer;
    bool tackleFall, colliderRaised;
    float lastDriveTime = -10f;
    const float RideLift = 0.85f;   // how far the rider stands above the person underneath
    float jumpCooldown;
    float tackleTimer, tackleCooldownTimer, holdTimer;
    Vector3 tackleDir;
    bool tackleHitSomething, driving;
    float driveTimer;
    readonly HashSet<Fighter> tackleHits = new HashSet<Fighter>();

    protected override void Awake()
    {
        base.Awake();
        autoFace = false;           // we face where the mouse looks, not where we walk
        fallDirection = -1f;        // get knocked onto your back, so first person looks at the sky
        landedRespawnDelay = 3.5f;  // time to admire your crater
        Yaw = transform.eulerAngles.y;
    }

    void Update()
    {
        // No control outside of a match (loading / main menu).
        if (ArenaGame.Instance == null || ArenaGame.Instance.State != GameState.Playing)
        {
            moveInput = Vector3.zero;
            IsRunning = false;
            actionPressed = jumpPressed = ridePressed = false;
            return;
        }

        // Cursor: click to capture, Esc to release. The capturing click isn't an attack.
        var mouse = Mouse.current;
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        if (!locked && mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }
        if (locked && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Look.
        Vector2 look = Vector2.zero;
        if (locked && mouse != null) look += mouse.delta.ReadValue() * mouseSensitivity;
        if (Gamepad.current != null) look += Gamepad.current.rightStick.ReadValue() * padLookSpeed * Time.deltaTime;
        Yaw = Mathf.Repeat(Yaw + look.x, 360f);
        Pitch = Mathf.Clamp(Pitch - look.y, -85f, 85f);

        // Read input every frame; consume in FixedUpdate.
        Vector2 m = Vector2.zero;
        bool run = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x -= 1;
            run |= kb.leftShiftKey.isPressed;
            actionPressed |= kb.eKey.wasPressedThisFrame;
            jumpPressed |= kb.spaceKey.wasPressedThisFrame;
            ridePressed |= kb.rKey.wasPressedThisFrame;
        }
        if (locked && mouse != null)
        {
            actionPressed |= mouse.leftButton.wasPressedThisFrame;
            ridePressed |= mouse.rightButton.wasPressedThisFrame;
        }
        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 s = pad.leftStick.ReadValue();
            if (s.sqrMagnitude > m.sqrMagnitude) m = s;
            run |= pad.leftStickButton.isPressed || pad.rightTrigger.isPressed;
            actionPressed |= pad.buttonWest.wasPressedThisFrame;
            jumpPressed |= pad.buttonSouth.wasPressedThisFrame;
            ridePressed |= pad.buttonEast.wasPressedThisFrame;
        }
        m = Vector2.ClampMagnitude(m, 1f);

        // Movement relative to where we look.
        Quaternion yawRot = Quaternion.Euler(0f, Yaw, 0f);
        moveInput = yawRot * new Vector3(m.x, 0f, m.y);
        IsRunning = run && moveInput.sqrMagnitude > 0.01f;
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        float dt = Time.fixedDeltaTime;
        if (tackleCooldownTimer > 0f) tackleCooldownTimer -= dt;

        bool action = actionPressed;
        actionPressed = false;
        bool jump = jumpPressed;
        jumpPressed = false;
        bool ride = ridePressed;
        ridePressed = false;
        if (jumpCooldown > 0f) jumpCooldown -= dt;
        if (IsBouncing) return;

        // Jump (also works while carrying someone).
        if (jump && isGrounded && !IsStunned && !IsGrabbed && !IsTackling && jumpCooldown <= 0f && !Body.isKinematic)
        {
            Vector3 v = Body.linearVelocity;
            Body.linearVelocity = new Vector3(v.x, jumpSpeed, v.z);
            jumpCooldown = 0.35f;
        }

        // Body follows the mouse (except mid-tackle, which is locked to its direction).
        if (!IsTackling && !HasLanded)
        {
            Body.rotation = Quaternion.Euler(0f, Yaw, 0f);
            Facing = Body.rotation * Vector3.forward;
        }
        AimTarget = Holding == null && CanAct ? FindTargetInFront(grabRange, grabAngle) : null;

        // Tackled someone off an edge? Then you're locked in and going down with them.
        if (driving) lastDriveTime = Time.time;
        bool overEdge = ArenaGame.Instance != null && !ArenaGame.Instance.IsOverTower(transform.position)
                        && transform.position.y < ArenaGame.Instance.RoofY - 0.5f;
        if (Holding != null && !tackleFall && overEdge && Time.time - lastDriveTime < 1f)
        {
            tackleFall = true;
            LastActionText = "Uh oh...";
        }
        if (Holding == null) rideTimer = 0f;
        SetRideCollider(IsRiding);

        if (IsTackling) { UpdateTackle(dt); return; }

        // Holding someone: carry, ride, throw / air-slam, or they break free.
        if (Holding != null)
        {
            bool surfing = rideTimer > 0f && !IsFalling;
            if (!IsFalling && !surfing) holdTimer += dt;   // nobody wriggles free mid-plummet or mid-ride
            if (IsStunned || IsGrabbed) { rideTimer = 0f; DropHeld(); }
            else if (tackleFall) { }                                        // nothing to do but scream
            else if (action && !SolidGroundBelow()) AirSlam();
            else if (action) { rideTimer = 0f; Throw(); }
            else if (ride && rideTimer <= 0f && !IsFalling) StartRide();
            else if (surfing)
            {
                rideTimer -= dt;
                if (rideTimer <= 0f) EndRide();
                else Surf();
            }
            else if (rideTimer <= 0f && holdTimer >= maxHoldTime / Holding.heft) { BreakFree(); } // heavy ones wriggle free sooner
            else { Move(moveInput, IsRunning ? runSpeed * carryRunMultiplier : walkSpeed * carrySpeedMultiplier); }
            AirSteer(IsRunning ? runSpeed : walkSpeed);
            return;
        }

        if (action && CanAct)
        {
            bool fastEnough = HorizontalSpeed >= runSpeed * tackleSpeedThreshold;
            if (IsRunning && fastEnough && tackleCooldownTimer <= 0f) { StartTackle(); return; }
            TryGrapple();
        }

        Move(moveInput, IsRunning ? runSpeed : walkSpeed);
        AirSteer(IsRunning ? runSpeed : walkSpeed);
        visualLean = Mathf.MoveTowards(visualLean, IsRunning ? 12f : 0f, 90f * dt);
    }

    // ---------------- Air ----------------

    /// <summary>A bit of steering while airborne (so a double jump can carry you back onto a roof).</summary>
    void AirSteer(float speed)
    {
        if (SolidGroundBelow() || IsStunned || IsGrabbed || Body.isKinematic) return;
        if (Holding != null && IsFalling && !tackleFall) return;   // riding: Move() already steers via the person underneath
        Vector3 v = Body.linearVelocity;
        Vector3 h = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), moveInput * speed, airControl * Time.fixedDeltaTime);
        Body.linearVelocity = new Vector3(h.x, v.y, h.z);
    }

    /// <summary>Real ground under our feet -- not counting the person we're standing on.</summary>
    bool SolidGroundBelow()
    {
        float reach = 1.3f + (colliderRaised ? RideLift : 0f);
        var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.1f, Vector3.down, reach, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h.collider == Col) continue;
            if (Holding != null && h.collider == Holding.Col) continue;
            return true;
        }
        return false;
    }

    /// <summary>Airborne with someone: hurl them straight down and kick off them like a double jump.</summary>
    void AirSlam()
    {
        rideTimer = 0f;
        Release(Vector3.down * slamDownSpeed + Facing * 2f, 2f);
        SetRideCollider(false);
        Body.linearVelocity = Facing * slamLaunchForward + Vector3.up * slamLaunchUp;
        LastActionText = "SLAM! Double jump!";
        TurtleCheer.Notify(CheerEvent.DoubleJump);
    }

    // ---------------- Ride ----------------

    void StartRide()
    {
        rideTimer = rideDuration;
        LastActionText = "RIDE!";
        TurtleCheer.Notify(CheerEvent.Ride);
    }

    void Surf()
    {
        // Charge where you look, a little sideways steering from A/D.
        Vector3 right = Vector3.Cross(Vector3.up, Facing);
        float strafe = Vector3.Dot(moveInput, right);
        Vector3 target = Facing * rideSpeed + right * strafe * 3f;
        Vector3 v = Body.linearVelocity;
        Vector3 h = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), target, 30f * Time.fixedDeltaTime);
        Body.linearVelocity = new Vector3(h.x, v.y, h.z);
        visualLean = 20f;
    }

    void EndRide()
    {
        rideTimer = 0f;
        // Hop off; they tumble away dazed.
        Release(Facing * 5f + Vector3.up * 2f, 1.2f);
        LastActionText = "Ride over!";
    }

    /// <summary>
    /// While riding, raise our collider so we stand on top of the person underneath instead of
    /// pressing them into the floor. On the ground we shift the body so our feet don't jump.
    /// </summary>
    void SetRideCollider(bool raised)
    {
        if (raised == colliderRaised) return;
        var cap = (CapsuleCollider)Col;
        bool onGround = SolidGroundBelow();
        colliderRaised = raised;
        cap.center = new Vector3(0f, raised ? -RideLift : 0f, 0f);
        if (onGround && !Body.isKinematic)
            Body.position += Vector3.up * (raised ? RideLift : -RideLift);
    }

    void ResetRideState()
    {
        rideTimer = 0f;
        tackleFall = false;
        colliderRaised = false;
        ((CapsuleCollider)Col).center = Vector3.zero;
    }

    // ---------------- Grapple ----------------

    void TryGrapple()
    {
        Fighter target = FindTargetInFront(grabRange, grabAngle);
        if (target != null) target.DropHeld();
        if (target != null && TryGrab(target))
        {
            holdTimer = 0f;
            LastActionText = "Grabbed!";
        }
        else LastActionText = "Grab missed";
    }

    void Throw()
    {
        // Throw where you're looking; aiming up lobs them higher.
        Vector3 dir = Facing;
        float lob = Mathf.Clamp(-Pitch, -10f, 45f) / 45f;
        Release(dir * throwSpeed + Vector3.up * (throwUpSpeed + lob * 6f), throwStun);
        LastActionText = "Thrown!";
        TurtleCheer.Notify(CheerEvent.Throw);
    }

    void BreakFree()
    {
        Fighter t = Holding;
        Release(Facing * 3f + Vector3.up * 2f, 0.1f);
        // They shove us back a bit as they escape.
        Knockback(-Facing * 5f + Vector3.up * 1.5f, t);
        Stun(0.4f);
        LastActionText = "They broke free!";
    }

    // ---------------- Tackle ----------------

    void StartTackle()
    {
        tackleDir = Facing;   // charge where you're looking
        Body.rotation = Quaternion.LookRotation(tackleDir);
        Facing = tackleDir;
        tackleTimer = tackleDuration;
        tackleHitSomething = false;
        tackleHits.Clear();
        visualLean = 50f;
        LastActionText = "TACKLE!";
    }

    void UpdateTackle(float dt)
    {
        if (driving) { UpdateDrive(dt); return; }

        tackleTimer -= dt;
        SetHorizontalVelocity(tackleDir * tackleSpeed);
        TackleHitCheck(canGrab: true);

        if (driving) return;               // connected: switch to the drive
        if (tackleTimer <= 0f) EndTackleMiss();
    }

    /// <summary>Tackle connected: we hold them and keep running them forward, wherever that leads.</summary>
    void UpdateDrive(float dt)
    {
        if (Holding == null) { driving = false; EndTackleMiss(); return; } // got knocked off them

        driveTimer -= dt;
        float t = Mathf.Clamp01(driveTimer / tackleDriveTime);
        SetHorizontalVelocity(tackleDir * tackleSpeed * tackleDriveSpeedMultiplier * Mathf.Lerp(0.35f, 1f, t));
        TackleHitCheck(canGrab: false);    // bowl over anyone else in the way

        if (driveTimer <= 0f)
        {
            driving = false;
            tackleCooldownTimer = tackleCooldown;
            holdTimer = 0f;
            visualLean = 0f;
            SetHorizontalVelocity(Flat(Body.linearVelocity) * HorizontalSpeed * 0.3f);
            LastActionText = "Tackled & grabbed! Action to throw";
        }
    }

    void TackleHitCheck(bool canGrab)
    {
        Vector3 center = transform.position + tackleDir * 0.7f;
        foreach (Fighter f in All)
        {
            if (f == this || tackleHits.Contains(f) || f.IsGrabbed || f.HasLanded) continue;
            Vector3 to = f.transform.position - center;
            to.y = 0f;
            if (to.magnitude > tackleHitRadius + 0.5f) continue;

            tackleHits.Add(f);
            tackleHitSomething = true;

            if (canGrab && Holding == null)
            {
                f.DropHeld();
                if (TryGrab(f))
                {
                    tackleTimer = 0f;
                    driving = true;
                    driveTimer = tackleDriveTime;
                    LastActionText = "TACKLE GRAB!";
                    TurtleCheer.Notify(CheerEvent.Tackle);
                    continue;
                }
            }

            Vector3 push = Flat(tackleDir + to.normalized * 0.4f);
            f.Knockback(push * tackleKnockback + Vector3.up * tackleKnockUp, this);
            f.Stun(tackleStun);
        }
    }

    void EndTackleMiss()
    {
        tackleTimer = 0f;
        tackleCooldownTimer = tackleCooldown;
        SetHorizontalVelocity(Flat(Body.linearVelocity) * HorizontalSpeed * 0.45f);
        Stun(tackleHitSomething ? tackleHitRecovery : tackleMissRecovery); // whiffing leaves you on the floor
        visualLean = 0f;
        LastActionText = tackleHitSomething ? "Tackle hit!" : "Tackle missed";
    }

    void SetHorizontalVelocity(Vector3 h)
    {
        Body.linearVelocity = new Vector3(h.x, Body.linearVelocity.y, h.z);
    }

    /// <summary>
    /// First person: while driving a tackle we carry them low in front (bear hug at the waist),
    /// otherwise they're pressed overhead, lying across our hands, out of our line of sight.
    /// </summary>
    protected override void GetHoldPose(out Vector3 position, out Quaternion rotation)
    {
        Vector3 right = Vector3.Cross(Vector3.up, Facing);
        if (IsRiding)
        {
            // Riding: flip them under your feet like a sled (on a roof, or all the way down).
            position = transform.position - Vector3.up * 1.35f;
            rotation = Quaternion.LookRotation(Vector3.up, Facing);   // on their back, head forward
            return;
        }
        if (driving || tackleFall)
        {
            position = transform.position + Facing * 1.05f + Vector3.up * 0.05f;
            rotation = Quaternion.LookRotation(Vector3.down, right);   // horizontal, face down
        }
        else
        {
            // Overhead -- but lower indoors so they don't go through the office ceiling.
            bool indoors = ArenaGame.Instance != null && transform.position.y < ArenaGame.Instance.RoofY - 1f;
            position = transform.position + Facing * 0.2f + Vector3.up * (indoors ? 1.6f : 2.35f);
            rotation = Quaternion.LookRotation(Vector3.up, right);     // horizontal, face up
        }
    }

    public void NoteWindowSmash()
    {
        LastActionText = "CRASH! Through the window";
        TurtleCheer.Notify(CheerEvent.WindowSmash);
    }

    /// <summary>Turn the view to face a point (used when a match starts).</summary>
    public void LookAt(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        Yaw = Quaternion.LookRotation(d).eulerAngles.y;
        Pitch = 0f;
        Body.rotation = Quaternion.Euler(0f, Yaw, 0f);
        Facing = Body.rotation * Vector3.forward;
    }

    protected override void OnBounce()
    {
        tackleTimer = 0f;
        driving = false;
        ResetRideState();
        LastActionText = "BOUNCE! Back on the roof";
        TurtleCheer.Notify(CheerEvent.Bounce);
    }

    protected override void OnLanded()
    {
        tackleTimer = 0f;
        driving = false;
        KnockedOut = tackleFall;
        ResetRideState();
        LastActionText = KnockedOut ? "KNOCKED OUT!" : "SPLAT!";
    }

    public override void Respawn()
    {
        tackleTimer = 0f;
        driving = false;
        ResetRideState();
        KnockedOut = false;
        base.Respawn();
    }
}
