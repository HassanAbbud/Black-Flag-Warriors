using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Portal
{
    // W7.1: a sea portal is sealed by sinking its guardian (a boss warship or a sea dragon), fought
    // from Zahim's ship. Watches the guardian through IShipDamageable and, the moment it is gone,
    // tells the battle the portal is sealed, as a PortalCamp does on land, and greys out the portal's
    // swirl and minimap marker the same way.
    // A sealed sea portal stays sealed: there are no village soldiers at sea to hold or lose it, so
    // the guardian never comes back (BattleSimulation never hands a sea location back either).
    public sealed class SeaPortalGuardian : MonoBehaviour
    {
        // Custom/URP Portal Swirl properties, as PortalCamp uses them.
        static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int SpeedId = Shader.PropertyToID("_Speed");

        [Tooltip("The sea location this guardian holds (2, 5 or 8).")]
        [SerializeField] int locationId;
        [Tooltip("The boss: anything that is an IShipDamageable (EnemyShipController, SeaDragonBoss).")]
        [SerializeField] Component guardian;

        [Header("Portal")]
        [Tooltip("The sea portal model this guardian holds. Its swirl (the child using the Portal Swirl " +
                 "shader) and its minimap marker turn grey when sealed.")]
        [SerializeField] Transform portal;
        [Tooltip("Where the sealed swirl colours come from. Use the land portals' def so both look the same.")]
        [SerializeField] PortalCampDef look;

        IShipDamageable boss;
        Renderer swirl;
        MinimapMarker marker;
        bool sealedPortal;

        void Awake()
        {
            boss = guardian as IShipDamageable;
            Debug.Assert(boss != null, "SeaPortalGuardian needs an IShipDamageable guardian", this);
            Debug.Assert(portal != null, "SeaPortalGuardian needs its portal to grey it out when sealed", this);
            Debug.Assert(look != null, "SeaPortalGuardian needs a PortalCampDef for the sealed colours", this);
            if (portal == null) return;

            swirl = FindSwirl(portal);
            if (swirl == null) Debug.LogWarning($"{name}: no Portal Swirl renderer under {portal.name}", this);
            marker = portal.GetComponentInChildren<MinimapMarker>();
        }

        void Update()
        {
            if (sealedPortal || boss == null || boss.IsAlive) return;
            sealedPortal = true;
            PaintSealed();
            if (marker != null) marker.color = Color.grey;   // as PortalCamp does on land
            Debug.Log($"{name}: the sea guardian is sunk, sea portal {locationId} is sealed", this);
            BattleEvents.RaisePortalPhaseChanged(locationId, PortalPhase.Sealed);
        }

        // Overrides the swirl's colours on this renderer only, leaving the shared material green.
        void PaintSealed()
        {
            if (swirl == null || look == null) return;
            var block = new MaterialPropertyBlock();
            swirl.GetPropertyBlock(block);
            block.SetColor(ColorAId, look.sealedColorA);
            block.SetColor(ColorBId, look.sealedColorB);
            block.SetColor(GlowId, look.sealedGlow);
            block.SetFloat(SpeedId, look.sealedSwirlSpeed);
            swirl.SetPropertyBlock(block);
        }

        // The portal models are plain imported meshes; the swirl is the one whose material has the
        // swirl shader's colour and glow properties (the frame's albedo material has neither).
        static Renderer FindSwirl(Transform root)
        {
            foreach (Renderer candidate in root.GetComponentsInChildren<Renderer>(true))
            {
                Material material = candidate.sharedMaterial;
                if (material != null && material.HasProperty(ColorAId) && material.HasProperty(GlowId))
                    return candidate;
            }
            return null;
        }
    }
}
