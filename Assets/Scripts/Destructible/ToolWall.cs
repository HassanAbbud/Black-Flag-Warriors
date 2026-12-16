using System.Collections;
using System.Collections.Generic;
using Ahoy.Core;
using UnityEngine;

// W8.2: a wall only a tool opens. Bomb walls are rocks Zahim blows up on foot; harpoon walls are
// sea barricades the ship's harpoon pulls down. ToolPromptHUD and PlayerShipHarpoon find the
// closest one through Nearest.
public sealed class ToolWall : MonoBehaviour
{
    static readonly List<ToolWall> standing = new List<ToolWall>();

    [SerializeField] private ToolType tool = ToolType.Bomb;
    [Tooltip("How close the player must be for the prompt to show and, for the harpoon, to reach it. Metres.")]
    [SerializeField] private float reach = 10f;
    [Tooltip("Switched on when the wall falls, e.g. the sea dragon the barricade at 8 hides.")]
    [SerializeField] private GameObject[] revealOnBreak = new GameObject[0];
    [SerializeField] private float fallTime = 0.8f;
    [SerializeField] private AudioClip breakSound;
    [Header("Bomb walls: rock chunks thrown by the blast")]
    [SerializeField] private int chunkCount = 40;
    [SerializeField] private Vector2 chunkSize = new Vector2(0.3f, 0.9f);
    [SerializeField] private float chunkForce = 14f;
    [SerializeField] private float chunkLifetime = 4f;

    public ToolType Tool => tool;
    public bool Broken { get; private set; }

    private void Awake()
    {
        Debug.Assert(tool == ToolType.Bomb || tool == ToolType.Harpoon, "ToolWall: only bombs and the harpoon open walls", this);
    }

    private void OnEnable() => standing.Add(this);
    private void OnDisable() => standing.Remove(this);

    // The closest standing wall of this tool within its reach of the point, or null.
    public static ToolWall Nearest(ToolType tool, Vector3 from)
    {
        ToolWall best = null;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < standing.Count; i++)
        {
            ToolWall w = standing[i];
            if (w.Broken || w.tool != tool) continue;
            Vector3 d = w.transform.position - from;
            d.y = 0f;
            float sqr = d.sqrMagnitude;
            if (sqr > w.reach * w.reach || sqr >= bestSqr) continue;
            bestSqr = sqr;
            best = w;
        }
        return best;
    }

    public void Break() => Break(transform.position + Vector3.down);

    // from: where the blast came from; bomb walls throw their chunks away from it.
    public void Break(Vector3 from)
    {
        if (Broken) return;
        Broken = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (GameObject go in revealOnBreak)
            if (go != null) go.SetActive(true);
        Debug.Log($"{name}: opened by the {tool}", this);
        Sfx.Play(breakSound, transform.position);
        if (tool == ToolType.Bomb)
        {
            Shatter(from);
            return;
        }
        StartCoroutine(Fall());
    }

    // The rock disappears at once and leaves physics chunks wearing its own material, which tumble
    // away from the blast and shrink out (DebrisCleanup, shared with DestructibleRocks).
    private void Shatter(Vector3 from)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        Debug.Assert(renderers.Length > 0, "ToolWall: a bomb wall needs a rock renderer to shatter", this);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        Material rock = renderers[0].sharedMaterial;

        for (int i = 0; i < chunkCount; i++)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "RockChunk";
            chunk.GetComponent<Renderer>().sharedMaterial = rock;   // never the built-in default: it is pink in builds
            Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Random.Range(b.min.z, b.max.z));
            chunk.transform.SetPositionAndRotation(Vector3.Lerp(b.center, p, 0.8f), Random.rotation);
            float size = Random.Range(chunkSize.x, chunkSize.y);
            chunk.transform.localScale = new Vector3(size, size * Random.Range(0.6f, 1f), size * Random.Range(0.6f, 1f));

            Rigidbody rb = chunk.AddComponent<Rigidbody>();
            rb.mass = size * 2f;
            rb.AddExplosionForce(chunkForce * rb.mass, from, b.extents.magnitude * 3f, 1.5f, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 4f * rb.mass, ForceMode.Impulse);
            chunk.AddComponent<DebrisCleanup>().Begin(chunkLifetime, 1f);
        }
        gameObject.SetActive(false);
    }

    // Rocks crumble away under the explosion; a barricade is pulled down under the waves.
    private IEnumerator Fall()
    {
        Vector3 startPos = transform.position, startScale = transform.localScale;
        Vector3 endPos = tool == ToolType.Harpoon ? startPos + Vector3.down * 10f : startPos;
        Vector3 endScale = tool == ToolType.Harpoon ? startScale : Vector3.zero;
        for (float t = 0f; t < fallTime; t += Time.deltaTime)
        {
            float k = t / fallTime;
            transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, k), transform.rotation);
            transform.localScale = Vector3.Lerp(startScale, endScale, k);
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
