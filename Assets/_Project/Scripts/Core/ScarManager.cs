using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public sealed class ScarDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Advantage { get; }
        public string Disadvantage { get; }

        public ScarDefinition(string id, string name, string advantage, string disadvantage)
        {
            Id = id;
            Name = name;
            Advantage = advantage;
            Disadvantage = disadvantage;
        }
    }

    public sealed class DamageResolution
    {
        public string ActualTargetId { get; set; } = string.Empty;
        public bool InterceptedByKael { get; set; }
        public int DamageDealt { get; set; }
        public bool TriggeredScar { get; set; }
        public string AwardedScarId { get; set; } = string.Empty;
        public bool BecameDowned { get; set; }
        public bool PermanentlyOut { get; set; }
    }

    /// <summary>
    /// Handles 0 HP -> Permanent Scar -> Downed (40% recovery) lifecycle for all 4 party members.
    /// First 3 drops grant unique starter scars (Derin Yanık, Çatlak Kaburga, Paranoya);
    /// 4th drop permanently incapacitates the character for the rest of the slice.
    /// </summary>
    public static class ScarManager
    {
        public const int MaxScars = 3;
        public const double RecoveryRatio = 0.40;

        public static readonly IReadOnlyList<ScarDefinition> StarterScars = new List<ScarDefinition>
        {
            new ScarDefinition("scar_deep_burn", "Derin Yanık", "+2 Hasar (Ateş öfkesi)", "-3 Maksimum Can"),
            new ScarDefinition("scar_cracked_rib", "Çatlak Kaburga", "+1 Savunma iradesi", "Agresif duruşta +1 alınan hasar"),
            new ScarDefinition("scar_paranoia", "Paranoya", "Pusu ve yalanları +1 kolay sezme", "Sosyal zarlarda -1 güven")
        };

        public static ScarDefinition GetScar(string scarId)
        {
            return StarterScars.FirstOrDefault(s => s.Id == scarId);
        }

        public static DamageResolution ApplyDamage(
            PartyState state,
            CharacterState intendedTarget,
            int amount,
            List<string> events)
        {
            var res = new DamageResolution();
            if (intendedTarget == null || amount <= 0) return res;

            // Check if Kael is actively guarding this ally
            CharacterState actualTarget = intendedTarget;
            if (state != null)
            {
                var kael = state.Characters.FirstOrDefault(
                    c => c.Role == HeroRole.Warrior && !c.IsDowned && !c.IsPermanentlyOut &&
                         c.GuardingAllyId == intendedTarget.Id && c.Id != intendedTarget.Id);
                if (kael != null)
                {
                    actualTarget = kael;
                    kael.GuardingAllyId = string.Empty;
                    res.InterceptedByKael = true;
                    events?.Add($"KAEL_INTERCEPTED_DAMAGE:{intendedTarget.Id}");
                }
            }

            res.ActualTargetId = actualTarget.Id;
            res.DamageDealt = amount;
            actualTarget.Hp = Math.Max(0, actualTarget.Hp - amount);

            if (actualTarget.Hp > 0) return res;

            // 0 HP reached -> check Scar limit
            if (actualTarget.Scars.Count >= MaxScars)
            {
                actualTarget.IsDowned = true;
                actualTarget.IsPermanentlyOut = true;
                res.BecameDowned = true;
                res.PermanentlyOut = true;
                events?.Add($"CHARACTER_PERMANENTLY_OUT:{actualTarget.Id}");
                return res;
            }

            var nextScar = StarterScars.FirstOrDefault(s => !actualTarget.Scars.Contains(s.Id)) ?? StarterScars[0];
            actualTarget.Scars.Add(nextScar.Id);
            actualTarget.IsDowned = true;
            actualTarget.Hp = Math.Max(1, (int)Math.Round(actualTarget.MaxHp * RecoveryRatio));

            res.TriggeredScar = true;
            res.AwardedScarId = nextScar.Id;
            res.BecameDowned = true;
            events?.Add($"SCAR_AWARDED:{actualTarget.Id}:{nextScar.Id}");
            return res;
        }
    }
}
