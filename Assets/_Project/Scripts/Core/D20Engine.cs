using System;

namespace Zindan.Core
{
    public sealed class StanceRuleSet
    {
        public CombatStance Stance { get; }
        public int FullThresholdOffset { get; }
        public int DamageModifier { get; }
        public float FailIncomingDamageMultiplier { get; }
        public bool PreventsClockOnPartial { get; }

        public StanceRuleSet(
            CombatStance stance,
            int fullThresholdOffset,
            int damageModifier,
            float failIncomingDamageMultiplier,
            bool preventsClockOnPartial)
        {
            Stance = stance;
            FullThresholdOffset = fullThresholdOffset;
            DamageModifier = damageModifier;
            FailIncomingDamageMultiplier = failIncomingDamageMultiplier;
            PreventsClockOnPartial = preventsClockOnPartial;
        }
    }

    /// <summary>
    /// 1d20 Partial-Success resolution engine with 3 Combat Stances and Doran's natural scout advantage.
    /// - 15+ (or Natural 20): Full Success
    /// - 10-14: Partial Success (with cost)
    /// - <= 9 (or Natural 1): Failure
    /// </summary>
    public static class D20Engine
    {
        public const int StandardFullThreshold = 15;
        public const int PartialThreshold = 10;

        public static StanceRuleSet GetStanceRules(CombatStance stance)
        {
            switch (stance)
            {
                case CombatStance.Aggressive:
                    return new StanceRuleSet(CombatStance.Aggressive, -2, +2, 1.5f, false);
                case CombatStance.Defensive:
                    return new StanceRuleSet(CombatStance.Defensive, 0, -2, 1.0f, true);
                default:
                    return new StanceRuleSet(CombatStance.Balanced, 0, 0, 1.0f, false);
            }
        }

        public static int ComputeEffectiveFullThreshold(int baseDc, CombatStance stance)
        {
            int dc = baseDc > 0 ? baseDc : StandardFullThreshold;
            int offset = GetStanceRules(stance).FullThresholdOffset;
            return Math.Max(11, dc + offset);
        }

        public static D20OutcomeTier ClassifyOutcome(int rawRoll, int total, int fullThreshold = StandardFullThreshold)
        {
            if (rawRoll == 20) return D20OutcomeTier.Full;
            if (rawRoll == 1) return D20OutcomeTier.Fail;
            if (total >= fullThreshold) return D20OutcomeTier.Full;
            if (total >= PartialThreshold) return D20OutcomeTier.Partial;
            return D20OutcomeTier.Fail;
        }

        public static int CalculateIncomingDamage(int baseDamage, CombatStance stance, D20OutcomeTier outcome)
        {
            if (baseDamage <= 0) return 0;
            var rules = GetStanceRules(stance);
            if (outcome == D20OutcomeTier.Fail && rules.FailIncomingDamageMultiplier > 1f)
            {
                return (int)Math.Ceiling(baseDamage * rules.FailIncomingDamageMultiplier);
            }
            return baseDamage;
        }

        public static int GetCharacterCheckModifier(
            CharacterState actor,
            bool isScoutOrLieCheck,
            int partyInfoBonus,
            int flagBonus)
        {
            if (actor == null) return partyInfoBonus + flagBonus;
            int scoutBonus = (isScoutOrLieCheck && actor.Role == HeroRole.Scout) ? 1 : 0;
            return actor.BaseModifier + actor.FocusBonus + scoutBonus + partyInfoBonus + flagBonus;
        }
    }
}
