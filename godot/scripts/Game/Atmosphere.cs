using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Dusk to night. One number from the game clock drives the sky, ambient light, fog, lamps, lit windows and
    /// exposure. Rain adds drops, wetter ground and denser fog.
    /// </summary>
    public sealed partial class Atmosphere : Node3D
    {
        /// <summary>The mobile renderer lights one mesh with at most eight lamps of a kind.</summary>
        const int StreetLights = 4, ShopLights = 6;
        const float Reach = 48f;
        readonly Materials materials;
        readonly Street street;
        readonly ShaderMaterial sky;
        readonly Godot.Environment env;
        readonly DirectionalLight3D sun;
        readonly SpotLight3D[] lamps = new SpotLight3D[StreetLights];
        readonly OmniLight3D[] shops = new OmniLight3D[ShopLights];
        readonly GpuParticles3D rain;
        float applied = -1f, sinceLamps = 1f;
        bool raining, indoors;

        public Atmosphere(Materials materials, Street street)
        {
            this.materials = materials;
            this.street = street;
            Name = "Atmosphere";
            sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/sky.gdshader") };
            sky.SetShaderParameter("dusk", GD.Load<Texture2D>("res://art/textures/SkyDusk.hdr"));
            sky.SetShaderParameter("night", GD.Load<Texture2D>("res://art/textures/SkyNight.hdr"));
            env = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size128, ProcessMode = Sky.ProcessModeEnum.Incremental },
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightSkyContribution = 0.30f,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapWhite = 6f,
                FogEnabled = true,
                FogMode = Godot.Environment.FogModeEnum.Depth,
                FogDepthBegin = 8f,
                FogDepthCurve = 0.85f,
                FogSkyAffect = 0.30f,
                FogAerialPerspective = 0.25f,
                GlowEnabled = true,
                GlowIntensity = 0.55f,
                GlowBloom = 0f,
                GlowHdrThreshold = 1.05f,
                GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
                AdjustmentEnabled = true,
                AdjustmentContrast = 1.10f,
                AdjustmentSaturation = 0.94f
            };
            AddChild(new WorldEnvironment { Environment = env });
            sun = new DirectionalLight3D
            {
                ShadowEnabled = true, ShadowOpacity = 0.94f, ShadowBlur = 1.5f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 60f,
                // low from the left and a little behind: the side the player sees is lit, and shadows lie across the road
                Basis = Basis.LookingAt(Space.At(0.74f, -0.50f, 0.45f))
            };
            AddChild(sun);
            for (int i = 0; i < lamps.Length; i++)
                AddChild(lamps[i] = new SpotLight3D { Basis = Basis.LookingAt(Vector3.Down, Vector3.Forward), LightColor = new Color(1f, 0.72f, 0.42f), SpotRange = 14f, SpotAngle = 64f, SpotAttenuation = 2f, LightSpecular = 0.6f });
            for (int i = 0; i < shops.Length; i++) AddChild(shops[i] = new OmniLight3D { OmniAttenuation = 2f, Visible = false, LightSpecular = 0.4f });
            AddChild(rain = Drops());
        }

        GpuParticles3D Drops()
        {
            return new GpuParticles3D
            {
                Amount = 1300, Lifetime = 0.85f, Preprocess = 0.85f, Emitting = false, LocalCoords = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                TransformAlign = GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity,
                VisibilityAabb = new Aabb(new Vector3(-14f, -12f, -18f), new Vector3(28f, 16f, 36f)),
                ProcessMaterial = new ParticleProcessMaterial
                {
                    EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(9f, 0.05f, 13f),
                    Direction = new Vector3(0.07f, -1f, 0f), Spread = 0f, InitialVelocityMin = 10.5f, InitialVelocityMax = 11.5f, Gravity = Vector3.Zero
                },
                DrawPass1 = new QuadMesh { Size = new Vector2(0.012f, 0.5f), Material = materials["Rain"] }
            };
        }

        /// <summary>Without shadows the sun would shine through every roof, so most of its light comes from the sky instead.</summary>
        public bool Shadows
        {
            set
            {
                if (sun.ShadowEnabled == value) return;
                sun.ShadowEnabled = value;
                applied = -1f;
            }
        }

        /// <summary>In the garage there is no sky, no fog and no street lamp.</summary>
        public bool Indoors
        {
            set
            {
                if (indoors == value) return;
                indoors = value;
                applied = -1f;
                sun.Visible = !value;
                materials.SetGround(value ? Garage.Below.Y : 0f);
                rain.Visible = raining && !value;
                env.FogEnabled = !value;
                env.BackgroundMode = value ? Godot.Environment.BGMode.Color : Godot.Environment.BGMode.Sky;
                env.BackgroundColor = new Color(0.02f, 0.022f, 0.026f);
                env.ReflectedLightSource = value ? Godot.Environment.ReflectionSource.Disabled : Godot.Environment.ReflectionSource.Sky;
                foreach (SpotLight3D l in lamps) l.Visible = false;
                foreach (OmniLight3D l in shops) l.Visible = false;
            }
        }

        public void Rain(bool falls)
        {
            if (falls == raining && applied >= 0f) return;
            applied = -1f;
            raining = falls;
            materials.SetWet(raining ? 1f : 0f);
            rain.Emitting = raining;
            rain.Visible = raining && !indoors;
        }

        public void Refresh(float night, Transform3D car, AngkotView angkot, float dt)
        {
            rain.Position = car * Space.At(0f, 9f, 6f);
            if (Mathf.Abs(night - applied) > 0.004f || applied < 0f) Apply(night, angkot);
            if (indoors) return;
            sinceLamps += dt;
            if (sinceLamps < 0.15f) return;
            sinceLamps = 0f;
            PlaceLamps(car * Space.At(0f, 0f, 9f));
        }

        static Color Mix(float r, float g, float b, float r2, float g2, float b2, float n) { return new Color(r, g, b).Lerp(new Color(r2, g2, b2), n); }

        void Apply(float night, AngkotView angkot)
        {
            applied = night;
            if (indoors)
            {
                env.AmbientLightColor = new Color(0.45f, 0.52f, 0.6f);
                env.AmbientLightEnergy = 0.38f;
                env.TonemapExposure = 1.25f;
                materials.SetNight(1f);
                angkot.SetNight(0.12f);
                return;
            }
            float n = Space.Smooth(night);
            sky.SetShaderParameter("night_share", n);
            sky.SetShaderParameter("haze", raining ? 0f : 1f - n);
            sky.SetShaderParameter("overcast", raining ? 1f : 0f);
            env.AmbientLightColor = raining ? Mix(0.56f, 0.59f, 0.63f, 0.25f, 0.28f, 0.36f, n) : Mix(0.60f, 0.62f, 0.70f, 0.27f, 0.28f, 0.37f, n);
            env.AmbientLightEnergy = Mathf.Lerp(raining ? 1.15f : 0.95f, 1.45f, n);
            env.FogLightColor = raining ? Mix(0.40f, 0.41f, 0.43f, 0.09f, 0.10f, 0.14f, n) : Mix(0.86f, 0.66f, 0.42f, 0.10f, 0.095f, 0.16f, n);
            env.FogDepthEnd = Mathf.Lerp(raining ? 220f : 330f, raining ? 220f : 420f, n);
            env.FogDensity = raining ? 1f : Mathf.Lerp(0.92f, 1f, n);
            env.TonemapExposure = Mathf.Lerp(raining ? 1.15f : 1.55f, 1.40f, n);
            sun.LightColor = Mix(1f, 0.80f, 0.54f, 0.45f, 0.55f, 0.95f, n);
            sun.LightEnergy = Mathf.Lerp(raining ? 0.18f : 3.1f, raining ? 0.05f : 0.10f, n);
            if (!sun.ShadowEnabled)
            {
                sun.LightEnergy *= 0.38f;
                env.AmbientLightEnergy *= 1.25f;
            }
            foreach (SpotLight3D l in lamps) l.LightEnergy = Mathf.Lerp(0f, 34f, Mathf.Clamp(night * 1.6f, 0f, 1f));
            materials.SetNight(n);
            angkot.SetNight(n);
        }

        /// <summary>Real lights sit under the lamps and in front of the shops nearest to the player; the others keep their painted pool.</summary>
        void PlaceLamps(Vector3 from)
        {
            List<Vector3> heads = Nearest(street.Lamps, p => p, from, lamps.Length);
            for (int i = 0; i < lamps.Length; i++)
            {
                lamps[i].Visible = i < heads.Count && applied > 0.02f;
                if (i < heads.Count) lamps[i].Position = heads[i] + Vector3.Down * 0.1f;
            }
            List<Street.Shop> near = Nearest(street.Shops, s => s.At, from, shops.Length);
            float n = Space.Smooth(applied);
            for (int i = 0; i < shops.Length; i++)
            {
                float far = i < near.Count ? near[i].At.DistanceTo(from) : Reach;
                shops[i].Visible = far < Reach;
                if (far >= Reach) continue;
                shops[i].Position = near[i].At;
                shops[i].LightColor = near[i].Color;
                shops[i].OmniRange = near[i].Range;
                shops[i].LightEnergy = Mathf.Lerp(1.2f, 7f, n) * Mathf.Clamp((Reach - far) / 12f, 0f, 1f);
            }
        }

        static List<T> Nearest<T>(List<T> all, System.Func<T, Vector3> at, Vector3 from, int count)
        {
            var best = new List<T>(count + 1);
            foreach (T item in all)
            {
                float d = at(item).DistanceSquaredTo(from);
                int i = best.Count;
                while (i > 0 && at(best[i - 1]).DistanceSquaredTo(from) > d) i--;
                if (i >= count) continue;
                best.Insert(i, item);
                if (best.Count > count) best.RemoveAt(count);
            }
            return best;
        }
    }
}
