using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    /// <summary>
    /// Dynamically maps Chapter 1-5 story role requests, dialogue names, Bard/Rogue special
    /// advantages, and missing-class fallbacks onto any custom 1-5 player party.
    /// </summary>
    public static class PartyRoleResolver
    {
        private static readonly Dictionary<string, HeroRole> LegacyIdToRole = new Dictionary<string, HeroRole>(StringComparer.OrdinalIgnoreCase)
        {
            { "kael", HeroRole.Warrior },
            { "mira", HeroRole.Mage },
            { "doran", HeroRole.Scout },
            { "vex", HeroRole.Alchemist },
            { "bard", HeroRole.Bard },
            { "rogue", HeroRole.Rogue }
        };

        private static readonly Dictionary<HeroRole, HeroRole[]> ComplementaryRoles = new Dictionary<HeroRole, HeroRole[]>
        {
            { HeroRole.Warrior, new[] { HeroRole.Rogue, HeroRole.Scout, HeroRole.Bard } },
            { HeroRole.Mage, new[] { HeroRole.Bard, HeroRole.Alchemist, HeroRole.Scout } },
            { HeroRole.Scout, new[] { HeroRole.Rogue, HeroRole.Bard, HeroRole.Warrior } },
            { HeroRole.Alchemist, new[] { HeroRole.Mage, HeroRole.Bard, HeroRole.Scout } },
            { HeroRole.Bard, new[] { HeroRole.Mage, HeroRole.Scout, HeroRole.Rogue } },
            { HeroRole.Rogue, new[] { HeroRole.Scout, HeroRole.Warrior, HeroRole.Bard } }
        };

        public static HeroRole? ResolveTargetRole(string legacyOrRoleId)
        {
            if (string.IsNullOrWhiteSpace(legacyOrRoleId)) return null;
            if (LegacyIdToRole.TryGetValue(legacyOrRoleId.Trim(), out HeroRole mapped))
                return mapped;
            return null;
        }

        public static CharacterState FindBestMemberForRole(
            PartyState state, HeroRole targetRole, out bool exactRoleMatch)
        {
            exactRoleMatch = false;
            if (state == null || state.Characters == null || state.Characters.Count == 0) return null;

            var standing = state.Characters.Where(c => !c.IsPermanentlyOut).ToList();
            if (standing.Count == 0) standing = state.Characters.ToList();

            var exact = standing.FirstOrDefault(c => c.Role == targetRole && !c.IsDowned)
                        ?? standing.FirstOrDefault(c => c.Role == targetRole);
            if (exact != null)
            {
                exactRoleMatch = true;
                return exact;
            }

            if (ComplementaryRoles.TryGetValue(targetRole, out var fallbacks))
            {
                foreach (var fb in fallbacks)
                {
                    var match = standing.FirstOrDefault(c => c.Role == fb && !c.IsDowned)
                                ?? standing.FirstOrDefault(c => c.Role == fb);
                    if (match != null) return match;
                }
            }

            return standing.FirstOrDefault(c => !c.IsDowned) ?? standing[0];
        }

        public static CharacterState ResolveActorForChoice(
            PartyState state,
            GoldenSliceChoiceData choice,
            string requestedActorId,
            out bool exactRoleMatch)
        {
            exactRoleMatch = true;
            if (state == null || state.Characters == null || state.Characters.Count == 0) return null;

            CharacterState actor = !string.IsNullOrEmpty(requestedActorId)
                ? state.GetCharacter(requestedActorId)
                : null;

            HeroRole? recommendedRole = choice != null ? ResolveTargetRole(choice.RecommendedCharacterId) : null;

            if (actor == null || actor.IsPermanentlyOut)
            {
                if (recommendedRole.HasValue)
                {
                    actor = FindBestMemberForRole(state, recommendedRole.Value, out exactRoleMatch);
                }
                else
                {
                    actor = state.ActiveCharacter;
                    exactRoleMatch = actor != null;
                }
            }
            else if (recommendedRole.HasValue)
            {
                exactRoleMatch = actor.Role == recommendedRole.Value
                                 || IsBardDiplomacyChoice(choice) && actor.Role == HeroRole.Bard
                                 || IsRogueInfiltrationChoice(choice) && actor.Role == HeroRole.Rogue;
            }

            return actor;
        }

        public static int GetBardOrRogueChoiceBonus(
            PartyState state,
            CharacterState actor,
            GoldenSliceChoiceData choice,
            List<string> events)
        {
            if (actor == null || choice == null) return 0;
            int bonus = 0;

            if (actor.Role == HeroRole.Bard && IsBardDiplomacyChoice(choice))
            {
                bonus += 2;
                events?.Add("BARD_DIPLOMACY_BONUS:2");
                if (actor.Scars != null && actor.Scars.Contains("scar_hoarse_echo"))
                {
                    bonus += 3;
                    events?.Add("SCAR_SYNERGY_BONUS:scar_hoarse_echo:3");
                }
            }
            else if (actor.Role == HeroRole.Rogue && IsRogueInfiltrationChoice(choice))
            {
                bonus += 2;
                events?.Add("ROGUE_INFILTRATION_BONUS:2");
                if (actor.Scars != null && actor.Scars.Contains("scar_shadow_wound"))
                {
                    bonus += 3;
                    events?.Add("SCAR_SYNERGY_BONUS:scar_shadow_wound:3");
                }
            }

            return bonus;
        }

        public static bool IsBardDiplomacyChoice(GoldenSliceChoiceData choice)
        {
            if (choice == null) return false;
            string hay = $"{choice.Id} {choice.Label} {choice.GrantFlag}".ToLowerInvariant();
            return hay.Contains("bluff") || hay.Contains("confront") || hay.Contains("parley")
                   || hay.Contains("truce") || hay.Contains("expose") || hay.Contains("uprising")
                   || hay.Contains("bargain") || hay.Contains("writ") || hay.Contains("keep_secret");
        }

        public static bool IsRogueInfiltrationChoice(GoldenSliceChoiceData choice)
        {
            if (choice == null) return false;
            string hay = $"{choice.Id} {choice.Label} {choice.GrantFlag}".ToLowerInvariant();
            return hay.Contains("bluff") || hay.Contains("shortcut") || hay.Contains("path")
                   || hay.Contains("tunnel") || hay.Contains("countertrap") || hay.Contains("flank")
                   || hay.Contains("watch") || hay.Contains("bargain") || hay.Contains("trap");
        }

        public static string FormatTextForParty(PartyState state, string text, CharacterState activeActor = null)
        {
            if (string.IsNullOrEmpty(text) || state == null) return text ?? string.Empty;

            string actorName = activeActor?.Name ?? state.ActiveCharacter?.Name ?? "Kahraman";
            string result = text.Replace("{ActorName}", actorName);

            if (!state.IsCustomParty) return result;

            var warriorName = FindBestMemberForRole(state, HeroRole.Warrior, out _)?.Name ?? actorName;
            var mageName = FindBestMemberForRole(state, HeroRole.Mage, out _)?.Name ?? actorName;
            var scoutName = FindBestMemberForRole(state, HeroRole.Scout, out _)?.Name ?? actorName;
            var alchName = FindBestMemberForRole(state, HeroRole.Alchemist, out _)?.Name ?? actorName;

            result = ReplaceNameToken(result, "Kael", warriorName);
            result = ReplaceNameToken(result, "Mira", mageName);
            result = ReplaceNameToken(result, "Doran", scoutName);
            result = ReplaceNameToken(result, "Vex", alchName);
            return result;
        }

        private static string ReplaceNameToken(string input, string legacyName, string customName)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(customName) ||
                string.Equals(legacyName, customName, StringComparison.Ordinal))
                return input;

            return input
                .Replace(legacyName + "'in", customName + "'in")
                .Replace(legacyName + "'ın", customName + "'in")
                .Replace(legacyName + "'e", customName + "'e")
                .Replace(legacyName + "'a", customName + "'e")
                .Replace(legacyName + "'i", customName + "'i")
                .Replace(legacyName + "'ı", customName + "'i")
                .Replace(legacyName, customName);
        }
    }
}
