using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Angkot3D
{
    /// <summary>
    /// Dusk to night. One number from the game clock drives the sky, ambient light, fog, lamps, lit windows
    /// and exposure. Rain adds drops, wetter ground and denser fog.
    /// </summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        /// <summary>A material whose glow or smoothness follows the time or the weather.</summary>
        [Serializable]
        public sealed class Glow
        {
            public Material material;
            [ColorUsage(false, true)] public Color dusk, night;
            public bool poolOfLight;
        }

        const int NearLamps = 4;
        static readonly int Blend = Shader.PropertyToID("_Blend"), Emission = Shader.PropertyToID("_EmissionColor"), BaseColor = Shader.PropertyToID("_BaseColor"), Smooth = Shader.PropertyToID("_Smoothness");
        public Material sky;
        public UnityEngine.Light sun;
        public Glow[] glows = new Glow[0];
        public Material[] wetGround = new Material[0];
        public Transform[] lampHeads = new Transform[0];
        public UnityEngine.Light[] lampLights = new UnityEngine.Light[0];
        public UnityEngine.Light[] shopLights = new UnityEngine.Light[0];
        public Volume volume;
        public ParticleSystem rain;
        public Cubemap duskReflection, nightReflection;
        Material skyCopy;
        Shift shift;
        AngkotView angkot;
        ColorAdjustments grade;
        float applied = -1f, wet;
        bool raining;

        public float Night { get; private set; }

        public void Follow(Shift s, AngkotView car)
        {
            shift = s;
            angkot = car;
            applied = -1f;
            if (skyCopy == null) skyCopy = new Material(sky);
            RenderSettings.skybox = skyCopy;
            volume.profile.TryGet(out grade);
            raining = s.Demand.Weather == Weather.Rain;
            wet = raining ? 1f : 0f;
            if (raining) rain.Play();
            else rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void LateUpdate()
        {
            if (shift == null) return;
            Night = shift.Clock.Night;
            rain.transform.position = angkot.model.position + angkot.model.forward * 6f + Vector3.up * 9f;
            if (Mathf.Abs(Night - applied) > 0.004f || applied < 0f) Apply();
            PlaceLamps();
        }

        void Apply()
        {
            applied = Night;
            float n = Mathf.SmoothStep(0f, 1f, Night);
            skyCopy.SetFloat(Blend, n);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.46f, 0.38f, 0.52f), new Color(0.085f, 0.105f, 0.20f), n);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.56f, 0.36f, 0.32f), new Color(0.115f, 0.095f, 0.125f), n);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.20f, 0.17f, 0.18f), new Color(0.055f, 0.045f, 0.045f), n);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(new Color(0.62f, 0.38f, 0.34f), new Color(0.045f, 0.045f, 0.085f), n);
            RenderSettings.fogDensity = Mathf.Lerp(0.0032f, 0.0050f, n) * (raining ? 2.2f : 1f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = n < 0.5f ? duskReflection : nightReflection;
            RenderSettings.reflectionIntensity = n < 0.5f ? Mathf.Lerp(1f, 0.35f, n * 2f) : Mathf.Lerp(0.7f, 1f, n * 2f - 1f);
            sun.color = Color.Lerp(new Color(1f, 0.60f, 0.42f), new Color(0.45f, 0.55f, 0.95f), n);
            sun.intensity = Mathf.Lerp(1.15f, 0.10f, n);
            foreach (Glow g in glows) g.material.SetColor(g.poolOfLight ? BaseColor : Emission, Color.Lerp(g.dusk, g.night, n));
            foreach (Material m in wetGround) m.SetFloat(Smooth, Mathf.Lerp(0.88f, 1.0f, wet));
            foreach (UnityEngine.Light l in lampLights) l.intensity = Mathf.Lerp(0f, 42f, Mathf.Clamp01(Night * 1.6f));
            foreach (UnityEngine.Light l in shopLights) l.intensity = Mathf.Lerp(1.2f, 7f, n);
            if (grade != null) grade.postExposure.value = Mathf.Lerp(0.10f, 0.42f, n);
            angkot.SetNight(n);
        }

        /// <summary>Real lights sit under the lamps nearest to the player; the others keep their painted pool.</summary>
        void PlaceLamps()
        {
            Vector3 from = angkot.model.position + angkot.model.forward * 9f;
            for (int i = 0; i < Mathf.Min(NearLamps, lampLights.Length); i++)
            {
                Transform best = null;
                float nearest = float.MaxValue;
                foreach (Transform head in lampHeads)
                {
                    float d = (head.position - from).sqrMagnitude;
                    if (d >= nearest || Taken(head, i)) continue;
                    nearest = d;
                    best = head;
                }
                if (best != null) lampLights[i].transform.position = best.position + Vector3.down * 0.1f;
            }
        }

        bool Taken(Transform head, int before)
        {
            for (int k = 0; k < before; k++)
                if ((lampLights[k].transform.position - head.position).sqrMagnitude < 0.5f) return true;
            return false;
        }

        void OnDestroy()
        {
            if (skyCopy != null) Destroy(skyCopy);
        }
    }
}
