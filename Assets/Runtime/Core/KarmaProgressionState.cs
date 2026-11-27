using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace KarmaPrototype
{
    /// <summary>고유화 순서와 전투 숙련도. 시간·입력·씬·이펙트에 의존하지 않음.</summary>
    public sealed class KarmaProgressionState
    {
        readonly bool[] remnants = new bool[3];
        readonly int[] battleUses = new int[3], totalUses = new int[3], firstUse = new int[3];
        int useSequence;
        readonly List<Essence> order = new List<Essence>();
        readonly ReadOnlyCollection<Essence> view;
        public KarmaProgressionState() { view = order.AsReadOnly(); }
        public IReadOnlyList<Essence> Order { get { return view; } }
        public int Count { get { return order.Count; } }
        public int BattleUses(Essence essence) => battleUses[Index(essence)];
        public void BeginBattle()
        {
            Array.Clear(battleUses, 0, battleUses.Length);
            Array.Clear(firstUse, 0, firstUse.Length);
            useSequence = 0;
        }
        public void RecordSuccessfulUse(Essence essence)
        {
            int index = Index(essence);
            if (battleUses[index]++ == 0) firstUse[index] = ++useSequence;
            totalUses[index]++;
        }
        public Essence? NextPersonalization
        {
            get
            {
                int best = -1;
                for (int i = 0; i < remnants.Length; i++)
                    if (!remnants[i] && (best < 0 || RanksAhead(i, best))) best = i;
                return best < 0 ? (Essence?)null : (Essence)best;
            }
        }
        bool RanksAhead(int candidate, int current)
        {
            if (battleUses[candidate] != battleUses[current]) return battleUses[candidate] > battleUses[current];
            if (battleUses[candidate] == 0) return totalUses[candidate] > totalUses[current];
            return firstUse[candidate] < firstUse[current];
        }
        public bool HasRemnant(Essence essence) { return remnants[Index(essence)]; }
        public bool TryInternalize(Essence essence)
        {
            int index = Index(essence);
            if (remnants[index]) return false;
            remnants[index] = true;
            order.Add(essence);
            return true;
        }
        static int Index(Essence essence)
        {
            int index = (int)essence;
            if (index < 0 || index >= 3) throw new ArgumentOutOfRangeException(nameof(essence));
            return index;
        }
    }
}
