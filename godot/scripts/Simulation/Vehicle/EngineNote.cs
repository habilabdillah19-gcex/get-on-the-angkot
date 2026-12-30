using System;

namespace Angkot3D
{
    /// <summary>What the engine sounds like and how much it smokes. It listens to the pedal and the speed, and changes neither.</summary>
    public sealed class EngineNote
    {
        public const float Idle = 850f;
        const float ShiftTime = 0.28f, Tired = 0.12f;
        /// <summary>Turns per minute for every km/h, first to fourth gear.</summary>
        static readonly float[] Gears = { 190f, 112f, 74f, 53f };
        float shifting, puff, lastGas;

        public float Rpm { get; private set; }
        /// <summary>How hard the engine pulls, 0 to 1. The sound gets rough with it.</summary>
        public float Load { get; private set; }
        /// <summary>0 no smoke, 1 a black cloud. An old engine always smokes a little.</summary>
        public float Smoke { get; private set; }
        public int Gear { get; private set; } = 1;

        public void Step(float dt, float kmh, float gas, bool running)
        {
            if (!running)
            {
                Rpm = Mathx.Toward(Rpm, 0f, 1800f * dt);
                Load = Smoke = puff = lastGas = shifting = 0f;
                Gear = 1;
                return;
            }
            // the first push on the pedal throws out what has settled in the pipe
            puff = Math.Min(1f, Math.Max(0f, puff - 0.7f * dt) + Math.Max(0f, gas - lastGas) * 0.9f);
            lastGas = gas;
            shifting = Math.Max(0f, shifting - dt);
            float turned = kmh * Gears[Gear - 1];
            if (shifting <= 0f)
            {
                int next = turned > 2300f + 1300f * gas && Gear < Gears.Length ? Gear + 1 : turned < 1250f && Gear > 1 ? Gear - 1 : Gear;
                if (next != Gear)
                {
                    Gear = next;
                    shifting = ShiftTime;
                    turned = kmh * Gears[Gear - 1];
                }
            }
            // below walking pace the clutch slips, so the engine can rev while the angkot hardly moves
            float slip = Gear == 1 ? gas * 1900f * Mathx.Clamp01(1f - kmh / 16f) : 0f;
            float wanted = Math.Max(Idle + slip, turned);
            Rpm = Mathx.Toward(Rpm, wanted, (wanted > Rpm ? 3600f : 2600f) * dt);
            Load = Mathx.Toward(Load, shifting > 0f ? 0f : gas, 5f * dt);
            Smoke = Mathx.Clamp01(Tired + 0.38f * Load + puff * 0.6f);
        }
    }
}
