using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>Smoke from the player's pipe, and from the few old engines closest ahead.</summary>
    public sealed partial class Exhaust : Node3D
    {
        const int Others = 3;
        const float Reach = 45f;
        readonly GpuParticles3D own;
        readonly GpuParticles3D[] others = new GpuParticles3D[Others];
        readonly StandardMaterial3D[] colors = new StandardMaterial3D[2];
        readonly List<Vector3> pipes = new List<Vector3>();
        float since;

        public Exhaust()
        {
            Name = "Exhaust";
            for (int i = 0; i < 2; i++)
                colors[i] = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                    AlbedoTexture = GD.Load<Texture2D>("res://art/textures/Smoke.png"), ParticlesAnimHFrames = 1, ParticlesAnimVFrames = 1, BillboardKeepScale = true, DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = 0.3f, DistanceFadeMaxDistance = 1.6f
                };
            AddChild(own = Pipe(56, 1.8f, colors[0]));
            for (int i = 0; i < Others; i++) AddChild(others[i] = Pipe(14, 1.7f, colors[1]));
        }

        static GpuParticles3D Pipe(int amount, float life, Material color)
        {
            var size = new Curve();
            size.AddPoint(new Vector2(0f, 0.22f));
            size.AddPoint(new Vector2(0.3f, 0.6f));
            size.AddPoint(new Vector2(1f, 1f));
            var fade = new Gradient { Offsets = new[] { 0f, 0.05f, 0.5f, 1f }, Colors = new[] { new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.95f), new Color(1f, 1f, 1f, 0.46f), new Color(1f, 1f, 1f, 0f) } };
            return new GpuParticles3D
            {
                Amount = amount, Lifetime = life, Preprocess = life, LocalCoords = false, Emitting = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, FixedFps = 30,
                VisibilityAabb = new Aabb(new Vector3(-6f, -1f, -6f), new Vector3(12f, 5f, 12f)),
                ProcessMaterial = new ParticleProcessMaterial
                {
                    // out of the pipe, which points backwards; the wake of the car drags the smoke along for a while
                    InheritVelocityRatio = 0.72f,
                    Direction = new Vector3(-0.25f, 0.12f, 1f), Spread = 14f, InitialVelocityMin = 0.7f, InitialVelocityMax = 1.7f, Gravity = new Vector3(0.15f, 0.62f, 0f), DampingMin = 0.5f, DampingMax = 1f,
                    AngleMin = 0f, AngleMax = 360f, AngularVelocityMin = -25f, AngularVelocityMax = 25f, ScaleMin = 0.8f, ScaleMax = 1.5f,
                    ScaleCurve = new CurveTexture { Curve = size }, ColorRamp = new GradientTexture1D { Gradient = fade }
                },
                DrawPass1 = new QuadMesh { Size = new Vector2(1.15f, 1.15f), Material = color }
            };
        }

        static void Puff(GpuParticles3D p, float smoke)
        {
            bool on = smoke > 0.02f;
            if (p.Emitting != on) p.Emitting = on;
            if (on) p.AmountRatio = Mathf.Clamp(0.2f + 0.8f * smoke, 0f, 1f);
        }

        public void Refresh(Transform3D car, EngineNote note, TrafficView traffic, float night, float dt)
        {
            own.Transform = car * new Transform3D(Basis.Identity, Space.At(0.52f, 0.30f, -2.16f));
            Puff(own, note.Smoke);
            // more smoke is also darker, but it stays lighter than the asphalt behind it
            float light = Mathf.Lerp(1f, 0.30f, night), dark = Mathf.Lerp(0.88f, 0.66f, note.Smoke);
            colors[0].AlbedoColor = new Color(dark * light, dark * 0.98f * light, dark * 0.95f * light, Mathf.Lerp(0.50f, 1f, note.Smoke));
            colors[1].AlbedoColor = new Color(0.76f * light, 0.74f * light, 0.71f * light, 0.8f);
            since -= dt;
            if (since > 0f) return;
            since = 0.25f;
            traffic.Pipes(car * Space.At(0f, 0f, 14f), Reach, Others, pipes);
            for (int i = 0; i < Others; i++)
            {
                Puff(others[i], i < pipes.Count ? 0.5f : 0f);
                if (i < pipes.Count) others[i].Position = pipes[i];
            }
        }

        public void Stop()
        {
            own.Emitting = false;
            foreach (GpuParticles3D p in others) p.Emitting = false;
        }
    }
}
