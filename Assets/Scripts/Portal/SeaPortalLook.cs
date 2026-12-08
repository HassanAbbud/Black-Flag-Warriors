using Ahoy.Core;
using UnityEngine;

namespace Ahoy.Portal
{
    // Sits on a sea portal model and greys it out when its location is sealed: the swirl takes the
    // sealed colours and the minimap marker turns grey, as a PortalCamp looks on land. Listens to
    // BattleEvents.PortalPhaseChanged (Code Patterns 2.5), so it doesn't care who sealed it;
    // SeaPortalGuardian raises the event when the guardian sinks. Sea portals never reopen, so
    // there is no way back to the open look.
    public sealed class SeaPortalLook : MonoBehaviour
    {
        // Custom/URP Portal Swirl properties, as PortalCamp uses them.
        static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int SpeedId = Shader.PropertyToID("_Speed");

        [Tooltip("The sea location this portal belongs to (2, 5 or 8). Same as its SeaPortalGuardian.")]
        [SerializeField] int locationId;
        [Tooltip("Where the sealed swirl colours come from. Use the land portals' def so both look the same.")]
        [SerializeField] PortalCampDef look;

        Renderer swirl;
        MinimapMarker marker;

        // Own children are resolved once here, never per event.
        void Awake()
        {
            Debug.Assert(look != null, "SeaPortalLook needs a PortalCampDef for the sealed colours", this);
            swirl = FindSwirl(transform);
            if (swirl == null) Debug.LogWarning($"{name}: no Portal Swirl renderer found", this);
            marker = GetComponentInChildren<MinimapMarker>();
        }

        void OnEnable() => BattleEvents.PortalPhaseChanged += OnPortalPhaseChanged;
        void OnDisable() => BattleEvents.PortalPhaseChanged -= OnPortalPhaseChanged;

        void OnPortalPhaseChanged(int id, PortalPhase phase)
        {
            if (id != locationId || phase != PortalPhase.Sealed) return;
            PaintSealed();
            if (marker != null) marker.color = Color.grey;   // as PortalCamp does on land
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
