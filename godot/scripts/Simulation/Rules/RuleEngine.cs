using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum Violation { RedLight, RestrictedStop, Ngetem, HornSpam, LaneChangeWithoutSignal, WrongSide, OffRoute, Blocking, Speeding, HitAndRun, RoadsideStop }
    public enum Authority { None, Dishub, Polisi, SatpolPp }

    public sealed class RuleInfo
    {
        public readonly Violation Violation;
        public readonly Authority Authority;
        public readonly string Text, Detail, Reference;
        public readonly int Reputation;
        public RuleInfo(Violation violation, Authority authority, int reputation, string text, string detail, string reference)
        {
            Violation = violation;
            Authority = authority;
            Reputation = reputation;
            Text = text;
            Detail = detail;
            Reference = reference;
        }
    }

    /// <summary>
    /// Watches driving and stopping. Each offence counts once per episode and can only count again after
    /// the situation has been clear for a while. Results are warnings and reputation, never invented fines.
    /// </summary>
    public sealed class RuleEngine
    {
        const float ClearTime = 4f;
        static readonly RuleInfo[] Rules =
        {
            new RuleInfo(Violation.RedLight, Authority.Polisi, 8, "Menerobos lampu merah", "Berhenti sebelum garis henti", "UU 22/2009 Pasal 106 ayat (4)"),
            new RuleInfo(Violation.RestrictedStop, Authority.SatpolPp, 5, "Satpol PP: jangan ngetem di sini!", "Jalan sekarang, cari halte", "Perda Kota Bogor 8/2023 Pasal 79"),
            new RuleInfo(Violation.Ngetem, Authority.Dishub, 3, "Terlalu lama ngetem", "Tutup pintu dan jalan", "Perda Kota Bogor 8/2023 Pasal 79"),
            new RuleInfo(Violation.HornSpam, Authority.None, 3, "Klakson berlebihan", "Penumpang dan warga terganggu", ""),
            new RuleInfo(Violation.LaneChangeWithoutSignal, Authority.None, 2, "Pindah lajur tanpa sein", "Pengemudi lain tidak tahu arah Anda", "UU 22/2009 Pasal 112 ayat (2)"),
            new RuleInfo(Violation.WrongSide, Authority.Polisi, 6, "Melawan arus", "Ada kendaraan di depan, kembali ke kiri", "UU 22/2009 Pasal 106 ayat (4)"),
            new RuleInfo(Violation.OffRoute, Authority.Dishub, 5, "Keluar dari trayek 03", "Terminal Bubulak sudah terlewat", "Perda Kota Bogor 8/2023 Pasal 79"),
            new RuleInfo(Violation.Blocking, Authority.None, 2, "Menghalangi lajur", "Kendaraan di belakang tertahan", ""),
            new RuleInfo(Violation.Speeding, Authority.Polisi, 4, "Terlalu kencang", "Batas 50 km/jam, dekat sekolah 30 km/jam", "UU 22/2009 Pasal 106 ayat (4), Permenhub PM 111/2015"),
            new RuleInfo(Violation.HitAndRun, Authority.Polisi, 20, "Anda kabur setelah menabrak", "Pengemudi wajib berhenti dan menolong", "UU 22/2009 Pasal 231 ayat (1)"),
            new RuleInfo(Violation.RoadsideStop, Authority.Dishub, 3, "Berhenti sembarangan", "Halte, simpang, atau zebra cross sudah dekat", "UU 22/2009 Pasal 126 huruf a"),
        };

        readonly Dictionary<Violation, float> active = new Dictionary<Violation, float>();
        readonly int[] counts = new int[Rules.Length];
        public event Action<RuleInfo> Raised = delegate { };

        public static RuleInfo Info(Violation v) { return Rules[(int)v]; }
        public int Count(Violation v) { return counts[(int)v]; }
        public int[] Counts { get { return (int[])counts.Clone(); } }
        public int Warnings { get { int n = 0; foreach (RuleInfo r in Rules) if (r.Authority != Authority.None) n += counts[(int)r.Violation]; return n; } }

        public void Restore(int[] saved) { Array.Copy(saved, counts, Math.Min(saved.Length, counts.Length)); }

        /// <summary>Call every step with the current truth. Raises once when it becomes true.</summary>
        public void Watch(Violation v, bool happening)
        {
            if (!happening) return;
            bool known = active.ContainsKey(v);
            active[v] = 0f;
            if (known) return;
            counts[(int)v]++;
            Raised(Rules[(int)v]);
        }

        public void Step(float dt)
        {
            foreach (Violation v in new List<Violation>(active.Keys))
            {
                active[v] += dt;
                if (active[v] > ClearTime) active.Remove(v);
            }
        }
    }
}
