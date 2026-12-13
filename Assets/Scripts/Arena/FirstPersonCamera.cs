using UnityEngine;

/// <summary>
/// First-person camera mounted in the player's head. Follows mouse look, but also rolls with the
/// body: get knocked down and you stare at the sky; tackle and you dip forward; land in a crater
/// and you look up out of the hole at the tower.
/// </summary>
[RequireComponent(typeof(Camera))]
public class FirstPersonCamera : MonoBehaviour
{
    public static FirstPersonCamera Instance { get; private set; }

    public PlayerFighter player;
    public float fieldOfView = 75f;
    [Tooltip("How much of the body's forward lean (running/tackling) tips the view.")]
    public float leanInfluence = 0.35f;

    [Header("Death cam")]
    [Tooltip("Seconds after hitting the ground before the camera pulls out to third person.")]
    public float deathCamDelay = 0.5f;
    public float deathCamBlendTime = 0.7f;
    public float deathCamDistance = 7f;
    public float deathCamHeight = 5.5f;

    float shake;
    Camera cam;
    bool thirdPerson;
    bool menuMode;
    float menuAngle = 200f;
    float deathBlend, orbit;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        cam.nearClipPlane = 0.05f;   // don't clip through your own hands
        cam.fieldOfView = fieldOfView;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void MenuFlyby(ArenaGame arena)
    {
        float t = Time.unscaledTime;
        menuAngle += Time.unscaledDeltaTime * 6f;
        Vector3 c = arena.transform.position;
        // Swoop slowly between low down the tower's side and high above the roof.
        float height = Mathf.Lerp(-arena.towerHeight * 0.45f, 40f, 0.5f + 0.5f * Mathf.Sin(t * 0.11f));
        float dist = arena.WorldExtent + 18f + 8f * Mathf.Sin(t * 0.19f);
        float a = menuAngle * Mathf.Deg2Rad;
        Vector3 pos = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dist + Vector3.up * height;
        Vector3 look = c + Vector3.up * Mathf.Lerp(height, 2f, 0.65f);
        transform.position = pos;
        transform.rotation = Quaternion.LookRotation(look - pos);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 55f, Time.unscaledDeltaTime * 2f);
    }

    /// <summary>Shake based on how hard something hit and how close it is to us.</summary>
    public void ShakeFrom(Vector3 point, float impactSpeed)
    {
        if (player == null) return;
        float falloff = Mathf.Clamp01(1f - Vector3.Distance(point, player.transform.position) / 40f);
        shake = Mathf.Max(shake, impactSpeed * 0.012f * falloff);
    }

    void LateUpdate()
    {
        // Main menu / loading: cinematic flyby around the tower instead of first person.
        ArenaGame arena = ArenaGame.Instance;
        bool inMenu = arena != null && arena.State != GameState.Playing;
        if (inMenu != menuMode)
        {
            menuMode = inMenu;
            if (player != null && player.Look != null) player.Look.SetFirstPerson(!inMenu);
        }
        if (inMenu) { MenuFlyby(arena); return; }

        if (player == null || player.Look == null || player.Look.EyeAnchor == null) return;

        // Body tilt (knocked over / lying in a crater) + a bit of lean, then mouse look on top.
        float tilt = -player.VisualTilt + player.VisualLean * leanInfluence;   // back-fall looks up, lean looks down
        Quaternion body = Quaternion.Euler(0f, player.Yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f);
        float pitch = player.Pitch;
        if (player.VisualTilt > 1f) pitch *= 1f - player.VisualTilt / 90f;   // flat on your back: look up

        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.5f);
        Vector3 fpPos = player.Look.EyeAnchor.position + Random.insideUnitSphere * shake * 0.3f;
        Quaternion fpRot = body * Quaternion.Euler(pitch + Random.Range(-1f, 1f) * shake * 6f, 0f, 0f);

        // Death cam: shortly after splatting, pull out to third person and circle the body in its crater.
        bool wantThird = player.HasLanded && player.TimeSinceLanded > deathCamDelay;
        if (wantThird != thirdPerson)
        {
            thirdPerson = wantThird;
            player.Look.SetFirstPerson(!thirdPerson);
            if (thirdPerson) orbit = 0f;
            else deathBlend = 0f;   // respawned: snap straight back into your eyes
        }
        if (thirdPerson)
        {
            deathBlend = Mathf.MoveTowards(deathBlend, 1f, Time.deltaTime / deathCamBlendTime);
            orbit += Time.deltaTime * 20f;
            Vector3 bodyPos = player.transform.position;
            Vector3 offset = Quaternion.Euler(0f, player.Yaw + 180f + orbit, 0f) * Vector3.forward * deathCamDistance
                             + Vector3.up * deathCamHeight;
            Vector3 tpPos = bodyPos + offset;
            Quaternion tpRot = Quaternion.LookRotation(bodyPos - tpPos);
            float k = Mathf.SmoothStep(0f, 1f, deathBlend);
            transform.position = Vector3.Lerp(fpPos, tpPos, k);
            transform.rotation = Quaternion.Slerp(fpRot, tpRot, k);
        }
        else
        {
            transform.position = fpPos;
            transform.rotation = fpRot;
        }

        // Speed rush: widen the FOV a little when sprinting or falling.
        float speed = player.Body.linearVelocity.magnitude;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fieldOfView + Mathf.Clamp(speed - 5f, 0f, 25f) * 0.6f, Time.deltaTime * 4f);
    }
}
