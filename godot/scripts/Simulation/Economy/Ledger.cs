using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum EntryType { Fare, Fuel, Repair, Setoran, Tow, Rescue, Purchase, FleetIncome,
        /// <summary>Paid to somebody the angkot hit, and received from somebody who hit the angkot.</summary>
        Settlement, Compensation,
        /// <summary>For a trip that was driven well.</summary>
        Bonus }

    [Serializable]
    public sealed class LedgerEntry
    {
        public string id = "", time = "", reference = "";
        public EntryType type;
        /// <summary>Positive for money received, negative for money spent.</summary>
        public int amountRp;
    }

    /// <summary>
    /// Every rupiah that really moved. Cash and all totals are sums of the entries, so the HUD cannot
    /// disagree with the books. An id is accepted once.
    /// </summary>
    public sealed class Ledger
    {
        readonly List<LedgerEntry> entries = new List<LedgerEntry>();
        readonly HashSet<string> ids = new HashSet<string>();
        public int OpeningCash { get; }
        public IReadOnlyList<LedgerEntry> Entries { get { return entries; } }

        public Ledger(int openingCash, IEnumerable<LedgerEntry> saved = null)
        {
            OpeningCash = openingCash;
            if (saved == null) return;
            foreach (LedgerEntry e in saved)
                if (ids.Add(e.id)) entries.Add(e);
        }

        public int Cash { get { return OpeningCash + Sum(e => true); } }
        public int Total(EntryType type) { return Math.Abs(Sum(e => e.type == type)); }
        public int Revenue { get { return Total(EntryType.Fare); } }

        /// <summary>Fares and fleet income minus everything paid, investments not included.</summary>
        public int NetProfit { get { return Sum(e => e.type != EntryType.Purchase); } }

        /// <summary>Books an entry. False for a repeated id, a wrong sign, or when there is not enough cash.</summary>
        public bool Post(string id, EntryType type, int amountRp, string time, string reference = "")
        {
            bool income = type == EntryType.Fare || type == EntryType.FleetIncome || type == EntryType.Compensation || type == EntryType.Bonus;
            if (string.IsNullOrEmpty(id) || ids.Contains(id) || income != amountRp > 0 && amountRp != 0) return false;
            if (Cash + amountRp < 0) return false;
            ids.Add(id);
            entries.Add(new LedgerEntry { id = id, type = type, amountRp = amountRp, time = time, reference = reference });
            return true;
        }

        int Sum(Predicate<LedgerEntry> which)
        {
            int sum = 0;
            foreach (LedgerEntry e in entries) if (which(e)) sum += e.amountRp;
            return sum;
        }
    }
}
