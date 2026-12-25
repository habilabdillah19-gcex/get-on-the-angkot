using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum ImpactZone { Front, Left, Right, Rear }

    /// <summary>One physical contact as seen by the angkot.</summary>
    public readonly struct Contact
    {
        /// <summary>Who was touched: traffic car id, wall id or pedestrian id.</summary>
        public readonly string Other;
        public readonly ImpactZone Zone;
        /// <summary>Closing speed along the direction of the impact, metres per second.</summary>
        public readonly float DeltaSpeed;
        /// <summary>True when the angkot moved into the other one, false when it was hit.</summary>
        public readonly bool PlayerMovedIn;
        public Contact(string other, ImpactZone zone, float deltaSpeed, bool playerMovedIn)
        {
            Other = other;
            Zone = zone;
            DeltaSpeed = deltaSpeed;
            PlayerMovedIn = playerMovedIn;
        }

        /// <summary>Works out zone and closing speed from positions and velocities.</summary>
        /// <param name="point">Point of contact in world metres.</param>
        public static Contact Between(string other, VehicleModel car, Pt carVelocity, Pt otherVelocity, Pt point)
        {
            Pt d = point - car.Position, forward = Pt.Forward(car.Heading), right = Pt.Right(car.Heading);
            float along = d.Dot(forward) / (VehicleModel.Length / 2f), side = d.Dot(right) / (VehicleModel.Width / 2f);
            bool ends = Math.Abs(along) >= Math.Abs(side);
            ImpactZone zone = ends ? along > 0f ? ImpactZone.Front : ImpactZone.Rear : side > 0f ? ImpactZone.Right : ImpactZone.Left;
            Pt outward = ends ? forward * Math.Sign(along) : right * Math.Sign(side);
            float mine = carVelocity.Dot(outward), theirs = -otherVelocity.Dot(outward);
            float closing = Math.Max(0f, mine + theirs);
            // Scraping along a side also costs paint, much less than a direct hit.
            if (!ends) closing += 0.2f * Math.Abs((carVelocity - otherVelocity).Dot(forward));
            return new Contact(other, zone, closing, mine >= theirs);
        }
    }

    /// <summary>
    /// Condition of the angkot. A touch counts once until both sides have been apart for a moment, so a
    /// long scrape or repeated physics callbacks never damage twice.
    /// </summary>
    public sealed class VehicleDamage
    {
        const float SeparationTime = 1.2f;
        readonly GameRules rules;
        readonly Dictionary<string, float> touching = new Dictionary<string, float>();
        readonly float[] zones = new float[4];

        public int Condition { get; private set; }
        /// <summary>Estimate only. Nothing is paid until the workshop does the work.</summary>
        public int RepairEstimate { get; private set; }
        public int Collisions { get; private set; }

        public VehicleDamage(GameRules rules, int condition = 100, int estimate = 0, int collisions = 0, float[] savedZones = null)
        {
            this.rules = rules;
            Condition = condition;
            RepairEstimate = estimate;
            Collisions = collisions;
            if (savedZones != null) Array.Copy(savedZones, zones, Math.Min(4, savedZones.Length));
        }

        /// <summary>Visible damage, 0 to 1. Drives the dents and scratches.</summary>
        public float Zone(ImpactZone zone) { return zones[(int)zone]; }
        public float[] Zones { get { return (float[])zones.Clone(); } }
        public bool Drivable { get { return Condition >= rules.minDrivableCondition; } }
        /// <summary>Steering and brake quality left, 1 is undamaged.</summary>
        public float Handling { get { return 0.5f + Condition / 200f; } }

        /// <summary>True when this contact is a new collision above the threshold.</summary>
        public bool Register(Contact contact)
        {
            if (string.IsNullOrEmpty(contact.Other) || !Mathx.Finite(contact.DeltaSpeed)) return false;
            bool known = touching.ContainsKey(contact.Other);
            touching[contact.Other] = 0f;
            if (known || contact.DeltaSpeed < rules.collisionThresholdMps) return false;
            int damage = (int)Mathx.Clamp((float)Math.Ceiling(contact.DeltaSpeed * rules.damagePerMps), 1f, 60f);
            Condition = Math.Max(0, Condition - damage);
            RepairEstimate += damage * rules.repairRpPerPoint;
            zones[(int)contact.Zone] = Mathx.Clamp01(zones[(int)contact.Zone] + 0.25f + damage / 40f);
            Collisions++;
            return true;
        }

        public void Step(float dt)
        {
            foreach (string id in new List<string>(touching.Keys))
            {
                touching[id] += dt;
                if (touching[id] > SeparationTime) touching.Remove(id);
            }
        }

        public void Repair()
        {
            Condition = 100;
            RepairEstimate = 0;
            Array.Clear(zones, 0, zones.Length);
        }
    }
}
