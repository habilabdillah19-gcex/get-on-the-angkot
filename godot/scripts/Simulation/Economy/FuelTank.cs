using System;

namespace Angkot3D
{
    /// <summary>Fuel burnt by distance and by idling. Only a running engine uses fuel.</summary>
    public sealed class FuelTank
    {
        readonly GameRules rules;
        public float Liters { get; private set; }
        /// <summary>1 is the standard engine, lower uses less.</summary>
        public float ConsumptionFactor = 1f;

        public FuelTank(GameRules rules, float liters)
        {
            this.rules = rules;
            Liters = Mathx.Clamp(liters, 0f, rules.tankCapacityL);
        }

        public bool Empty { get { return Liters <= 0f; } }
        public bool Low { get { return Liters <= rules.warnLiters; } }
        public float Room { get { return rules.tankCapacityL - Liters; } }

        public float RangeKm(float congestion = 1f) { return Liters * KmPerLiter(congestion); }
        /// <summary>Range that leaves the reserve in the tank.</summary>
        public float SafeRangeKm(float congestion = 1f) { return Math.Max(0f, Liters - rules.reserveLiters) * KmPerLiter(congestion); }
        float KmPerLiter(float congestion) { return rules.nominalKmPerLiter / (Math.Max(1f, congestion) * ConsumptionFactor); }

        public void Burn(float km, float idleMinutes, float congestion)
        {
            if (!Mathx.Finite(km) || !Mathx.Finite(idleMinutes) || !Mathx.Finite(congestion)) return;
            float used = Math.Max(0f, km) / KmPerLiter(congestion) + Math.Max(0f, idleMinutes) * rules.idleLitersPerMinute * ConsumptionFactor;
            Liters = Math.Max(0f, Liters - used);
        }

        public void Add(float liters) { Liters = Math.Min(rules.tankCapacityL, Liters + Math.Max(0f, liters)); }
    }
}
