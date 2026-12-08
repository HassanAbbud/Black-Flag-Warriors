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

    public void Break()
    {
        if (Broken) return;
        Broken = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (GameObject go in revealOnBreak)
            if (go != null) go.SetActive(true);
        Debug.Log($"{name}: opened by the {tool}", this);
        Sfx.Play(breakSound, transform.position);
        StartCoroutine(Fall());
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
