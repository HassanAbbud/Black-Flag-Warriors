using System.Collections;
using Ahoy.Core;
using Ahoy.Feel;
using UnityEngine;

public class Bomb : MonoBehaviour
{
    [SerializeField] private float fuseTime = 2f;
    [SerializeField] private float explosionRadius = 5f;
    [SerializeField] private float pushForce = 8f;
    private VfxPool explosion;
    private AudioClip explosionSound;

    // create a bomb at the specified position
    public static Bomb Spawn(Vector3 position, VfxPool explosion, AudioClip explosionSound)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Bomb";
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 0.4f;
        go.GetComponent<Renderer>().material.color = Color.black;
        go.AddComponent<Rigidbody>();
        Debug.Assert(explosion != null, "Bomb: no explosion effect assigned on the BombPlacer");
        Bomb bomb = go.AddComponent<Bomb>();
        bomb.explosion = explosion;
        bomb.explosionSound = explosionSound;
        return bomb;
    }

    private void Start()
    {
        StartCoroutine(FuseRoutine());
    }

    private IEnumerator FuseRoutine()
    {
        // flash the bomb's color between red and black to indicate it's about to explode
        Renderer r = GetComponent<Renderer>();
        float timer = 0f;
        while (timer < fuseTime)
        {
            timer += Time.deltaTime;
            r.material.color = Mathf.Repeat(timer * 6f, 1f) > 0.5f ? Color.red : Color.black;
            yield return null;
        }
        yield return Detonate();
    }

    private IEnumerator Detonate()
    {
        Vector3 pos = transform.position;

        // Turn off the bomb's collider and rigidbody to avoid affecting the debris physics
        GetComponent<Collider>().enabled = false;
        Destroy(GetComponent<Rigidbody>());

        Collider[] hits = Physics.OverlapSphere(pos, explosionRadius);
        foreach (Collider hit in hits)
        {
            DestructibleRocks rocks = hit.GetComponentInParent<DestructibleRocks>();
            if (rocks != null)
                rocks.Explode(pos, explosionRadius);

            ToolWall wall = hit.GetComponentInParent<ToolWall>();
            if (wall != null && wall.Tool == ToolType.Bomb)
                wall.Break();

            Rigidbody rb = hit.attachedRigidbody;
            if (rb != null)
                rb.AddExplosionForce(pushForce, pos, explosionRadius, 0.5f, ForceMode.Impulse);
        }

        // Myles's explosion effect, from a pool that lives on the BombPlacer.
        explosion.Play(pos, Quaternion.identity);
        Sfx.Play(explosionSound, pos);
        Destroy(gameObject);
        yield break;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}