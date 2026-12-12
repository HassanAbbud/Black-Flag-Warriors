using UnityEngine;

namespace Ahoy.Enemies
{
    // A dragon's fire breath: a flamethrower effect from its mouth during a breath attack. It lights
    // Fire Delay seconds into the wind-up, when the animation opens the mouth, and stops when the
    // strike ends (or the wind-up is cut off). Listens to BossController's TelegraphStarted,
    // StrikeStarted and StrikeEnded, and IsWindingUp to notice a wind-up cut off (news only); the damage is the attack's own
    // hitbox, this is just the look. The effect is made once in Awake and only played and stopped
    // after that, never instantiated mid-battle (Code Patterns).
    // The jet starts between the tips of the upper and lower jaw, so it follows the mouth as it
    // opens, and points along the dragon's own forward, the way the hitbox does.
    [RequireComponent(typeof(BossController))]
    public sealed class BreathFlame : MonoBehaviour
    {
        [Tooltip("The flamethrower effect, e.g. vfx_Flamethrower_02. Made once and reused.")]
        [SerializeField] GameObject flamePrefab;
        [Tooltip("The attacks that breathe fire, e.g. ATK_Usurper_Flame. Other attacks show nothing.")]
        [SerializeField] MonsterAttackDef[] breathAttacks = new MonsterAttackDef[0];
        [Tooltip("Seconds after the wind-up starts that the fire lights, to match the mouth opening in the animation.")]
        [SerializeField] float fireDelay = 0.2f;
        [Tooltip("Bone at the tip of the upper jaw (Usurper: UpperMouth02, Terror Bringer: UpperHead2). Searched once under this dragon.")]
        [SerializeField] string upperJawBone = "UpperMouth02";
        [Tooltip("Bone at the tip of the lower jaw (Usurper: Jaw02, Terror Bringer: Jaw3). The fire starts halfway between the two.")]
        [SerializeField] string lowerJawBone = "Jaw02";
        [Tooltip("Metres along the dragon's forward from the mouth to the start of the jet.")]
        [SerializeField] float mouthForward = 0f;
        [Tooltip("Metres up (negative: down) from the mouth to the start of the jet.")]
        [SerializeField] float mouthUp = 0f;
        [Tooltip("Degrees the jet tilts down toward the ground.")]
        [SerializeField] float pitchDown = 10f;
        [Tooltip("Size of the effect. Bigger also makes the jet reach farther.")]
        [SerializeField] float flameScale = 3f;
        [Tooltip("Brightness of the glow at the start of the jet (the effect's part named below). 1: as the effect comes.")]
        [Range(0f, 1f)] [SerializeField] float mouthGlow = 0.35f;
        [Tooltip("Name of the effect's mouth-glow part. vfx_Flamethrower: Flare.")]
        [SerializeField] string mouthGlowPart = "Flare";

        BossController boss;
        Transform upperJaw, lowerJaw;
        Transform flame;
        ParticleSystem[] systems;
        bool burning;
        bool striking;
        float lightAt = -1f;    // a breath wind-up is on and the fire lights at this time; -1: none

        void Awake()
        {
            boss = GetComponent<BossController>();
            upperJaw = FindBone(transform, upperJawBone);
            lowerJaw = FindBone(transform, lowerJawBone);
            if (upperJaw == null && lowerJaw == null)
                Debug.LogWarning($"{name}: no bone named '{upperJawBone}' or '{lowerJawBone}'; the fire comes from the body", this);
            if (flamePrefab == null) return;

            flame = Instantiate(flamePrefab, transform).transform;
            flame.localScale = Vector3.one * flameScale;
            systems = flame.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in systems)
            {
                ParticleSystem.MainModule main = ps.main;
                main.playOnAwake = false;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // flameScale reaches the children
                if (ps.name == mouthGlowPart) main.startColor = Dim(main.startColor, mouthGlow);
            }
            Stop(true);
        }

        void OnEnable()
        {
            boss.TelegraphStarted += OnTelegraphStarted;
            boss.StrikeStarted += OnStrikeStarted;
            boss.StrikeEnded += OnStrikeEnded;
        }

        void OnDisable()
        {
            boss.TelegraphStarted -= OnTelegraphStarted;
            boss.StrikeStarted -= OnStrikeStarted;
            boss.StrikeEnded -= OnStrikeEnded;
            Stop(true);
        }

        void OnTelegraphStarted(MonsterAttackDef attack)
        {
            if (systems == null || System.Array.IndexOf(breathAttacks, attack) < 0) return;
            lightAt = Time.time + fireDelay;
            striking = false;
        }

        void OnStrikeStarted(MonsterAttackDef attack)
        {
            if (lightAt < 0f) return;
            striking = true;
            if (!burning) Light();   // a delay longer than the wind-up still burns during the strike
        }

        void OnStrikeEnded()
        {
            lightAt = -1f;
            striking = false;
            if (burning) Stop(false);   // the last flames die out on their own
        }

        // After the animation has moved the jaws this frame.
        void LateUpdate()
        {
            if (lightAt < 0f) return;
            if (!striking && !boss.IsWindingUp) { lightAt = -1f; if (burning) Stop(false); return; }   // cut off
            if (!burning && Time.time >= lightAt) Light();
            if (burning) Place();
        }

        void Light()
        {
            burning = true;
            Place();
            foreach (ParticleSystem ps in systems) ps.Play(false);
        }

        void Place()
        {
            Vector3 forward = transform.forward;
            Vector3 from = upperJaw != null && lowerJaw != null ? (upperJaw.position + lowerJaw.position) * 0.5f
                         : upperJaw != null ? upperJaw.position
                         : lowerJaw != null ? lowerJaw.position
                         : transform.position + Vector3.up;
            flame.SetPositionAndRotation(from + forward * mouthForward + Vector3.up * mouthUp,
                Quaternion.LookRotation(forward) * Quaternion.Euler(pitchDown, 0f, 0f));
        }

        void Stop(bool clear)
        {
            burning = false;
            if (clear) { lightAt = -1f; striking = false; }
            if (systems == null) return;
            ParticleSystemStopBehavior how = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
            foreach (ParticleSystem ps in systems) ps.Stop(false, how);
        }

        // Additive fire: less colour and alpha is less light. Only this copy's settings change,
        // never the pack's shared material.
        static ParticleSystem.MinMaxGradient Dim(ParticleSystem.MinMaxGradient c, float k)
        {
            Color Scale(Color col) => new Color(col.r * k, col.g * k, col.b * k, col.a * k);
            switch (c.mode)
            {
                case ParticleSystemGradientMode.Color: return new ParticleSystem.MinMaxGradient(Scale(c.color));
                case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(Scale(c.colorMin), Scale(c.colorMax));
                default: return c;   // gradients: left as they come
            }
        }

        static Transform FindBone(Transform root, string bone)
        {
            if (root.name == bone) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindBone(root.GetChild(i), bone);
                if (found != null) return found;
            }
            return null;
        }
    }
}
