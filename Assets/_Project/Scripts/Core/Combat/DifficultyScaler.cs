using System;

namespace Zindan.Core.Combat
{
    /// <summary>
    /// Scales Boss HP and incoming damage smoothly for 1 to 5 party members.
    /// Pure C# — zero engine dependencies.
    /// </summary>
    public static class DifficultyScaler
    {
        public static float GetHpMultiplier(int partyCount)
        {
            int clamped = Math.Max(1, Math.Min(5, partyCount));
            switch (clamped)
            {
                case 1: return 0.65f;
                case 2: return 0.80f;
                case 3: return 0.90f;
                case 4: return 1.00f;
                default: return 1.20f;
            }
        }

        public static int GetCounterTargetBonus(int partyCount)
        {
            return partyCount >= 5 ? 1 : 0;
        }

        public static float GetDamageMultiplier(int partyCount)
        {
            int clamped = Math.Max(1, Math.Min(5, partyCount));
            switch (clamped)
            {
                case 1: return 0.65f;
                case 2: return 0.80f;
                case 3: return 0.90f;
                case 4: return 1.00f;
                default: return 1.12f;
            }
        }

        public static int ScaleHp(int baseFourPlayerHp, int partyCount)
        {
            return Math.Max(8, (int)Math.Round(baseFourPlayerHp * GetHpMultiplier(partyCount)));
        }

        public static int ScaleDamage(int baseFourPlayerDamage, int partyCount)
        {
            if (baseFourPlayerDamage <= 0) return 0;
            return Math.Max(1, (int)Math.Round(baseFourPlayerDamage * GetDamageMultiplier(partyCount)));
        }
    }
}
