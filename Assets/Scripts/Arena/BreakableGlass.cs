using UnityEngine;

/// <summary>
/// An office window pane. Throw (or tackle, or get shoved) someone into it hard enough and it
/// shatters: shards rain down the side of the tower and the fighter keeps flying -- out of the building.
/// </summary>
public class BreakableGlass : MonoBehaviour
{
    [Tooltip("Impact speed that breaks it when someone just runs into it.")]
    public float breakSpeed = 11f;
    [Tooltip("Impact speed that breaks it when the fighter was thrown / knocked / tackling.")]
    public float launchedBreakSpeed = 5f;
    public Color shardColor = new Color(0.65f, 0.85f, 0.95f);

    bool broken;

    void OnCollisionEnter(Collision c)
    {
        if (broken || c.rigidbody == null) return;
        var f = c.rigidbody.GetComponent<Fighter>();
        if (f == null) return;

        Vector3 v = c.relativeVelocity;
        float speed = new Vector3(v.x, 0f, v.z).magnitude;
        bool launched = f.IsStunned || (f is PlayerFighter p && p.IsTackling);
        if (speed < (launched ? launchedBreakSpeed : breakSpeed)) return;

        Shatter(c.GetContact(0).point, speed);

        // The pane stopped them this physics step -- give the speed back, heading out of the building.
        Vector3 outward = transform.forward;   // panes face outward
        float vy = f.Body.linearVelocity.y;
        f.Body.linearVelocity = outward * speed * 0.85f + Vector3.up * Mathf.Max(vy, 1.5f);
        if (f is PlayerFighter pf) pf.NoteWindowSmash();
    }

    public void Shatter(Vector3 point, float force)
    {
        if (broken) return;
        broken = true;
        GetComponent<Collider>().enabled = false;
        GetComponent<Renderer>().enabled = false;

        // Jagged leftovers stuck in the frame.
        Vector3 s = transform.lossyScale;
        foreach (float side in new[] { -1f, 1f })
        {
            var stub = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(stub.GetComponent<Collider>());
            stub.transform.SetParent(transform.parent, true);
            stub.transform.position = transform.position + transform.right * side * s.x * 0.42f + transform.up * Random.Range(-0.3f, 0.3f) * s.y;
            stub.transform.rotation = transform.rotation * Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));
            stub.transform.localScale = new Vector3(s.x * 0.16f, s.y * Random.Range(0.4f, 0.8f), s.z * 0.5f);
            Tint(stub, shardColor);
        }

        // Flying shards.
        int n = 18;
        for (int i = 0; i < n; i++)
        {
            var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "Glass Shard";
            shard.transform.position = transform.position + transform.right * Random.Range(-0.5f, 0.5f) * s.x
                                       + transform.up * Random.Range(-0.5f, 0.5f) * s.y;
            shard.transform.rotation = Random.rotation;
            float size = Random.Range(0.12f, 0.4f);
            shard.transform.localScale = new Vector3(size, size * Random.Range(0.5f, 1.2f), 0.02f);
            Tint(shard, shardColor);
            var rb = shard.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.linearVelocity = transform.forward * Random.Range(2f, 4f + force * 0.4f)
                                + Random.insideUnitSphere * 3f + Vector3.up * Random.Range(0f, 3f);
            rb.angularVelocity = Random.insideUnitSphere * 20f;
            Destroy(shard, 6f);
        }

        if (FirstPersonCamera.Instance != null) FirstPersonCamera.Instance.ShakeFrom(point, force * 2f);
    }

    static void Tint(GameObject go, Color c)
    {
        var r = go.GetComponent<Renderer>();
        r.material.color = c;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
