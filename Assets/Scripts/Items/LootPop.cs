using Ahoy.Core;
using UnityEngine;

// The HP heart's jump out of a fallen boss (BossController.DropLoot): it arcs from where it was
// spawned toward Zahim, lands hovering over the ground, then hands over to
// its idle bob. It cannot be picked up mid-air. Runs again every time the pool re-enables it.
// A state and Update, not a coroutine (Code Patterns 2.2 and the banned list). Tuning in
// BalanceConfig under Boss loot.
public sealed class LootPop : MonoBehaviour
{
    enum PopState { Flying, Resting }

    // A parabola 4h·t·(1-t) peaks at h halfway through the flight.
    const float ArcPeakFactor = 4f;
    const float MinFlightSeconds = 0.01f;
    const int GroundHitCapacity = 8;

    [SerializeField] private BalanceConfig balance;
    [Tooltip("The idle bob and spin (SimpleGemsAnim). Off while flying, since it pins the heart where it started.")]
    [SerializeField] private Behaviour idleAnimation;
    [Tooltip("The pickup trigger. Off while flying, so the heart is only taken once it has landed.")]
    [SerializeField] private Collider pickupTrigger;

    [Tooltip("Tag on Zahim (his model). The heart jumps toward him, away from the portal and props behind the boss.")]
    [SerializeField] private string playerTag = "Player";

    private const float MinDirectionSqr = 0.01f;

    private readonly RaycastHit[] groundHits = new RaycastHit[GroundHitCapacity];
    private PopState state;
    private Vector3 from, to;
    private float elapsed;
    private Transform player;

    private void OnEnable()
    {
        // Looked up once per heart (it is pooled), not per frame. Not found while Zahim is at sea
        // (inactive objects are not found): the heart then jumps a random way.
        if (player == null)
        {
            GameObject tagged = GameObject.FindGameObjectWithTag(playerTag);
            if (tagged != null) player = tagged.transform;
        }
        from = transform.position;
        to = LandingPoint(from);
        elapsed = 0f;
        SetState(PopState.Flying);
    }

    private void SetState(PopState next)
    {
        state = next;
        bool resting = next == PopState.Resting;
        // Re-enabling the bob restarts it from the landing spot (SimpleGemsAnim.OnEnable).
        if (idleAnimation != null) idleAnimation.enabled = resting;
        if (pickupTrigger != null) pickupTrigger.enabled = resting;
    }

    private void Update()
    {
        if (state != PopState.Flying) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(MinFlightSeconds, balance.bossHeartPopSeconds));
        Vector3 position = Vector3.Lerp(from, to, t);
        position.y += ArcPeakFactor * balance.bossHeartPopHeight * t * (1f - t);
        transform.position = position;

        if (t >= 1f) SetState(PopState.Resting);
    }

    // A spot between the boss and Zahim, hovering over the highest ground there: the way he came
    // is open ground, so it does not land on the portal or a prop behind the boss. Never past him.
    // Bodies (the boss's own CharacterController, Zahim's) are not ground. No ground at all:
    // level with the boss's feet.
    private Vector3 LandingPoint(Vector3 start)
    {
        float distance = Random.Range(balance.bossHeartPopDistance.x, balance.bossHeartPopDistance.y);
        Vector3 direction;
        Vector3 toPlayer = player != null && player.gameObject.activeInHierarchy ? player.position - start : Vector3.zero;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > MinDirectionSqr)
        {
            direction = toPlayer.normalized;
            distance = Mathf.Min(distance, toPlayer.magnitude);
        }
        else
        {
            Vector2 circle = Random.insideUnitCircle.normalized;
            direction = new Vector3(circle.x, 0f, circle.y);
        }
        Vector3 spot = start + direction * distance;

        float probe = balance.bossHeartGroundProbeHeight;
        int count = Physics.RaycastNonAlloc(spot + Vector3.up * probe, Vector3.down, groundHits, probe * 2f,
                                            balance.bossHeartGroundMask, QueryTriggerInteraction.Ignore);
        float ground = start.y - balance.bossHeartDropHeight;
        float best = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider hit = groundHits[i].collider;
            if (hit is CharacterController || hit.transform.IsChildOf(transform)) continue;
            if (groundHits[i].point.y > best) best = groundHits[i].point.y;
        }
        if (best > float.NegativeInfinity) ground = best;

        return new Vector3(spot.x, ground + balance.bossHeartHoverHeight, spot.z);
    }
}
