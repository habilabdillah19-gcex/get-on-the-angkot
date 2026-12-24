using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Angkot3D.Editor
{
    /// <summary>
    /// Turns Art/Materials/materials.json into URP materials and puts them on imported models. The Blender
    /// scripts read the same file, so previews and game share one set of values.
    /// </summary>
    public sealed class MaterialLibrary
    {
        const string Table = "Assets/Angkot3D/Art/Materials/materials.json", Textures = "Assets/Angkot3D/Art/Textures/";
        const float MaxGlow = 9f;

        [Serializable]
        sealed class Spec
        {
            public string name = "", albedo = "", normal = "", mask = "";
            public float[] color = { 1f, 1f, 1f };
            public float smoothness = 0f, metallic = 0f, emission = 0f, night = -1f, alpha = 0f;
            public bool cutout = false, unlit = false, additive = false, nightOnly = false, wet = false;
        }

        [Serializable]
        sealed class SpecFile { public Spec[] materials = new Spec[0]; }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        public readonly List<Atmosphere.Glow> Glows = new List<Atmosphere.Glow>();
        public readonly List<Material> WetGround = new List<Material>();

        public MaterialLibrary(string folder)
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            foreach (Spec spec in JsonUtility.FromJson<SpecFile>(File.ReadAllText(Table)).materials)
            {
                string path = folder + spec.name + ".mat";
                Shader shader = Shader.Find(spec.unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP shaders are missing. Is the package installed?");
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                Fill(material, spec);
                EditorUtility.SetDirty(material);
                materials.Add(spec.name, material);
            }
        }

        public Material this[string name]
        {
            get
            {
                Material found;
                if (!materials.TryGetValue(name, out found)) throw new InvalidOperationException("Material '" + name + "' is not in materials.json");
                return found;
            }
        }

        static Texture2D Texture(string file)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + file);
            if (texture == null) throw new InvalidOperationException("Texture not imported: " + file);
            return texture;
        }

        void Fill(Material m, Spec spec)
        {
            var linear = new Color(spec.color[0], spec.color[1], spec.color[2]);
            // Colours are linear in the table; Unity expects sRGB for normal colour properties and linear for HDR ones.
            Color tint = linear.gamma;
            bool glass = spec.alpha > 0f;
            tint.a = glass ? spec.alpha : 1f;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", tint);
            if (spec.albedo.Length > 0) m.SetTexture("_BaseMap", Texture(spec.albedo));
            m.SetFloat("_Surface", glass ? 1f : 0f);
            m.SetFloat("_Blend", spec.additive ? 2f : 0f);
            m.SetFloat("_AlphaClip", spec.cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.45f);
            m.SetFloat("_Cull", (float)(spec.cutout || spec.unlit ? CullMode.Off : CullMode.Back));
            if (spec.unlit)
            {
                UnityEditor.BaseShaderGUI.SetMaterialKeywords(m);
                if (spec.nightOnly) Glows.Add(new Atmosphere.Glow { material = m, poolOfLight = true, dusk = new Color(tint.r, tint.g, tint.b, 0f), night = tint });
                return;
            }

            m.SetFloat("_Metallic", spec.metallic);
            m.SetFloat("_Smoothness", spec.smoothness);
            if (spec.normal.Length > 0) m.SetTexture("_BumpMap", Texture(spec.normal));
            if (spec.mask.Length > 0) m.SetTexture("_MetallicGlossMap", Texture(spec.mask));
            if (spec.wet) WetGround.Add(m);
            float night = spec.night >= 0f ? spec.night : spec.emission;
            bool glows = spec.emission > 0f || night > 0f;
            // BaseShaderGUI switches the _EMISSION keyword from this flag.
            m.globalIlluminationFlags = glows ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (glows)
            {
                Color dusk = linear * Mathf.Min(spec.emission, MaxGlow), dark = linear * Mathf.Min(night, MaxGlow);
                m.SetColor("_EmissionColor", dusk);
                if (spec.albedo.Length > 0) m.SetTexture("_EmissionMap", Texture(spec.albedo));
                if (night != spec.emission) Glows.Add(new Atmosphere.Glow { material = m, dusk = dusk, night = dark });
            }
            UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
        }

        /// <summary>Replaces every imported material by the one with the same name.</summary>
        public void Apply(GameObject model)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null) throw new InvalidOperationException("Empty material slot on " + renderer.name + " of " + model.name);
                    slots[i] = this[slots[i].name];
                }
                renderer.sharedMaterials = slots;
            }
        }
    }
}
