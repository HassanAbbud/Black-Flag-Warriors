#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ahoy.EditorTools
{
    // Ahoy > Create Ship VFX Prefabs: builds VFX_Splash and VFX_MuzzleFlash as particle prefabs, so
    // the sea-combat effects exist without an effects pack. Each is then dropped into a VfxPool.
    // Re-running replaces the two prefabs, so tune them in the Inspector afterwards, not here.
    public static class ShipVfxBuilder
    {
        private const string Folder = "Assets/Prefabs/VFX";

        [MenuItem("Ahoy/Create Ship VFX Prefabs")]
        private static void Create()
        {
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            Save(BuildSplash(), "VFX_Splash");
            Save(BuildMuzzleFlash(), "VFX_MuzzleFlash");
            AssetDatabase.SaveAssets();
            Debug.Log("Created VFX_Splash and VFX_MuzzleFlash in " + Folder);
        }

        // Water thrown up where a ball falls in: a white-blue fountain that falls back under gravity.
        private static GameObject BuildSplash()
        {
            GameObject go = new GameObject("VFX_Splash");
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startColor = new Color(0.85f, 0.95f, 1f, 0.9f);
            main.gravityModifier = 2f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.6f;
            shape.rotation = new Vector3(-90f, 0f, 0f);   // cones fire along Z; this points it up

            FadeOut(ps);
            Shrink(ps, 0.3f);
            SetMaterial(go);
            return go;
        }

        // A short orange flare along the barrel, in the direction the muzzle points.
        private static GameObject BuildMuzzleFlash()
        {
            GameObject go = new GameObject("VFX_MuzzleFlash");
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startColor = new Color(1f, 0.75f, 0.3f, 1f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.1f;

            FadeOut(ps);
            Shrink(ps, 0.2f);
            SetMaterial(go);
            return go;
        }

        private static void FadeOut(ParticleSystem ps)
        {
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
        }

        private static void Shrink(ParticleSystem ps, float endScale)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endScale));
        }

        // The project's own default particle material, so the effect is not pink under URP.
        private static void SetMaterial(GameObject go)
        {
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline != null && pipeline.defaultParticleMaterial != null)
                renderer.sharedMaterial = pipeline.defaultParticleMaterial;
        }

        private static void Save(GameObject go, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
        }
    }
}
#endif
