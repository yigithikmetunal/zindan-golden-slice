using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public enum WorldClockStage
    {
        Calm = 0,
        AshRain = 2,
        CrackingSeals = 4,
        CrimsonSky = 6,
        AgeOfAsh = 8
    }

    /// <summary>
    /// Cross-chapter consequence matrix, global WorldClock ("Ejderha'nın Uyanışı [0/8]"),
    /// canonical flag/clue aliasing, Soren's fate branching, and all 4 heroes' Permanent Scar synergies.
    /// Pure C# — zero engine dependencies.
    /// </summary>
    public static class CampaignConsequenceEngine
    {
        public const string WorldClockId = "clock_dragon_awakening";
        public const string AgeOfAshEventId = "TRIGGER_AGE_OF_ASH";
        public const string AgeOfAshEndingId = "age_of_ash";
        public const string AgeOfAshSceneId = "ending_age_of_ash";

        // Canonical cross-chapter flags and clues
        public const string ClueCouncilPact = "clue_council_pact";
        public const string Ch1SorenBetrayed = "ch1_soren_betrayed";
        public const string Ch2VaelenAlly = "ch2_vaelen_ally";
        public const string ClueBrokenSeal = "clue_broken_seal";
        public const string Ch3DragonsteelBlade = "ch3_dragonsteel_blade";
        public const string Ch3GuildTruth = "ch3_guild_truth";
        public const string Ch3SecretPassage = "ch3_secret_passage";
        public const string ClueCassianBetrayal = "clue_cassian_betrayal";
        public const string Ch4CityRebellion = "ch4_city_rebellion";
        public const string Ch4CassianDefeated = "ch4_cassian_defeated";

        // Bidirectional aliases preserving compatibility with Chapter 1-4 base JSON and tests
        private static readonly Dictionary<string, string> FlagAliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { ClueCouncilPact, "clue_council_kingdom_pact" },
            { "clue_council_kingdom_pact", ClueCouncilPact },
            { Ch2VaelenAlly, "ch2_vaelen_truce" },
            { "ch2_vaelen_truce", Ch2VaelenAlly },
            { Ch3GuildTruth, "brokk_exposed" },
            { "brokk_exposed", Ch3GuildTruth }
        };

        private static readonly string[] MajorBetrayalClues =
        {
            ClueCouncilPact,
            ClueBrokenSeal,
            ClueCassianBetrayal
        };

        public static string GetCanonicalClueId(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return string.Empty;
            if (flag == "clue_council_kingdom_pact") return ClueCouncilPact;
            return flag;
        }

        public static bool HasFlag(PartyState state, string flag)
        {
            if (state == null || string.IsNullOrEmpty(flag)) return false;

            if ((state.Flags != null && state.Flags.Contains(flag)) ||
                (state.Clues != null && state.Clues.Contains(flag)))
            {
                return true;
            }

            if (FlagAliases.TryGetValue(flag, out string alias))
            {
                return (state.Flags != null && state.Flags.Contains(alias)) ||
                       (state.Clues != null && state.Clues.Contains(alias));
            }

            return false;
        }

        public static void GrantFlagOrClue(PartyState state, string flag)
        {
            if (state == null || string.IsNullOrEmpty(flag)) return;

            if (state.Flags == null) state.Flags = new List<string>();
            if (state.Clues == null) state.Clues = new List<string>();

            if (!state.Flags.Contains(flag))
                state.Flags.Add(flag);

            if (FlagAliases.TryGetValue(flag, out string alias) && !state.Flags.Contains(alias))
            {
                // Keep canonical alias mirrored for downstream checks without duplicates
                if (flag == "clue_council_kingdom_pact" || flag == "ch2_vaelen_truce" || flag == "brokk_exposed")
                    state.Flags.Add(alias);
            }

            if (flag.StartsWith("clue_", StringComparison.Ordinal))
            {
                string canonical = GetCanonicalClueId(flag);
                if (!state.Clues.Contains(canonical))
                    state.Clues.Add(canonical);
            }
        }

        public static int CountMajorBetrayalClues(PartyState state)
        {
            if (state == null) return 0;
            int count = 0;
            for (int i = 0; i < MajorBetrayalClues.Length; i++)
            {
                if (HasFlag(state, MajorBetrayalClues[i])) count++;
            }
            return count;
        }

        // ======================== GLOBAL WORLD CLOCK ========================

        public static WorldClockStage GetWorldClockStage(PartyState state)
        {
            int seg = state?.WorldClock != null ? state.WorldClock.CurrentSegments : 0;
            if (seg >= 8) return WorldClockStage.AgeOfAsh;
            if (seg >= 6) return WorldClockStage.CrimsonSky;
            if (seg >= 4) return WorldClockStage.CrackingSeals;
            if (seg >= 2) return WorldClockStage.AshRain;
            return WorldClockStage.Calm;
        }

        public static string GetWorldClockStageLabel(WorldClockStage stage)
        {
            switch (stage)
            {
                case WorldClockStage.AgeOfAsh: return "Kül Çağı";
                case WorldClockStage.CrimsonSky: return "Kızıl Gökyüzü";
                case WorldClockStage.CrackingSeals: return "Çatlayan Mühürler";
                case WorldClockStage.AshRain: return "Kül Yağmuru";
                default: return "Sakin";
            }
        }

        public static ClockAdvanceOutcome AdvanceWorldClock(
            PartyState state,
            int delta,
            List<string> events,
            GoldenSliceScenarioData scenario = null)
        {
            var outcome = new ClockAdvanceOutcome();
            if (state == null || delta == 0) return outcome;

            if (state.WorldClock == null)
            {
                state.WorldClock = new ClockState
                {
                    Id = WorldClockId,
                    Name = "Ejderha'nın Uyanışı",
                    TotalSegments = 8,
                    CurrentSegments = 0,
                    OnCompleteEventId = AgeOfAshEventId
                };
            }

            var clk = state.WorldClock;
            int prev = clk.CurrentSegments;
            int next = Math.Max(0, Math.Min(clk.TotalSegments, prev + delta));
            clk.CurrentSegments = next;
            outcome.NewSegments = next;

            if (prev != next)
            {
                events?.Add($"WORLD_CLOCK_CHANGED:{prev}->{next}/{clk.TotalSegments}");
            }

            int[] thresholds = { 2, 4, 6, 8 };
            for (int i = 0; i < thresholds.Length; i++)
            {
                int th = thresholds[i];
                if (prev < th && next >= th)
                {
                    events?.Add($"WORLD_CLOCK_STAGE:{th}");
                }
            }

            if (prev < clk.TotalSegments && next >= clk.TotalSegments)
            {
                clk.TriggeredCount++;
                outcome.TriggeredRaid = true;
                outcome.FiredEventId = AgeOfAshEventId;
                state.EndingId = AgeOfAshEndingId;
                state.ActiveCamp = null;
                if (state.ActiveBoss != null && !state.ActiveBoss.IsResolved)
                {
                    state.ActiveBoss.IsResolved = true;
                    state.ActiveBoss.ResolvedEndingId = AgeOfAshEndingId;
                }
                if (scenario?.GetScene(AgeOfAshSceneId) != null)
                {
                    state.CurrentSceneId = AgeOfAshSceneId;
                }
                events?.Add(AgeOfAshEventId);
                events?.Add($"ENDING_REACHED:{AgeOfAshEndingId}");
            }

            return outcome;
        }

        /// <summary>
        /// When WorldClock reaches 4/8 ("Çatlayan Mühürler") or higher, enemy counter-moves
        /// exert additional Lock / Poison die pressure on the party.
        /// </summary>
        public static void ApplyWorldClockCounterPressure(PartyState state, IRandomProvider rng, List<string> events)
        {
            if (state == null || rng == null) return;
            if (GetWorldClockStage(state) < WorldClockStage.CrackingSeals) return;

            var candidates = state.Characters
                .Where(c => !c.IsDowned && !c.IsPermanentlyOut)
                .SelectMany(c => c.ForesightDice
                    .Where(d => !d.Used && d.Status == ForesightDieStatus.Normal)
                    .Select(d => (Owner: c, Die: d)))
                .ToList();

            if (candidates.Count == 0) return;

            var pick = candidates[rng.NextInt(0, candidates.Count)];
            bool lockIt = rng.NextInt(0, 2) == 0;
            if (lockIt)
            {
                pick.Die.Status = ForesightDieStatus.Locked;
                pick.Die.LockTurnsRemaining = 1;
                events?.Add($"WORLD_CLOCK_COUNTER_PRESSURE:LOCK:{pick.Owner.Id}:{pick.Die.Id}");
            }
            else
            {
                pick.Die.Status = ForesightDieStatus.Poisoned;
                events?.Add($"WORLD_CLOCK_COUNTER_PRESSURE:POISON:{pick.Owner.Id}:{pick.Die.Id}");
            }
        }

        // ======================== BRANCHING & CHOICE FILTERING ========================

        public static string ResolveDynamicSceneId(
            PartyState state, string requestedSceneId, GoldenSliceScenarioData scenario)
        {
            if (state == null || string.IsNullOrEmpty(requestedSceneId)) return requestedSceneId;

            if (requestedSceneId == "act4_forest_entry" &&
                HasFlag(state, Ch1SorenBetrayed) &&
                scenario?.GetScene("act4_forest_no_soren") != null)
            {
                return "act4_forest_no_soren";
            }

            if (requestedSceneId == "act13_seal_gate" &&
                HasFlag(state, Ch1SorenBetrayed) &&
                scenario?.GetScene("act13_seal_gate_betrayed") != null)
            {
                return "act13_seal_gate_betrayed";
            }

            return requestedSceneId;
        }

        public static List<GoldenSliceChoiceData> GetAvailableChoices(PartyState state, GoldenSliceSceneData scene)
        {
            var result = new List<GoldenSliceChoiceData>();
            if (scene?.Choices == null) return result;

            bool worldStage6Plus = GetWorldClockStage(state) >= WorldClockStage.CrimsonSky;
            int clueCount = CountMajorBetrayalClues(state);

            foreach (var c in scene.Choices)
            {
                if (!string.IsNullOrEmpty(c.RequiredFlag) && !HasFlag(state, c.RequiredFlag))
                    continue;
                if (!string.IsNullOrEmpty(c.ForbiddenFlag) && HasFlag(state, c.ForbiddenFlag))
                    continue;
                if (c.RequiredMinClues > 0 && clueCount < c.RequiredMinClues)
                    continue;
                if (c.ClosedAtWorldClock6 && worldStage6Plus)
                    continue;

                result.Add(c);
            }

            return result;
        }

        // ======================== 4-HERO PERMANENT SCAR SYNERGIES ========================

        /// <summary>Kael — Derin Yanık: halves Vaelgor's flame wave damage once per campaign.</summary>
        public static int ApplyKaelDeepBurnFlameMitigation(
            CharacterState kael, int incomingFireDamage, List<string> events)
        {
            if (kael == null || incomingFireDamage <= 0) return incomingFireDamage;
            if (kael.Scars != null && kael.Scars.Contains("scar_deep_burn") && !kael.DeepBurnMitigationUsed)
            {
                kael.DeepBurnMitigationUsed = true;
                events?.Add("SCAR_SYNERGY_KAEL_FLAME_SHIELD");
                return (incomingFireDamage + 1) / 2;
            }
            return incomingFireDamage;
        }

        /// <summary>Doran — Paranoya: automatic forewarning (+1 FocusBonus) on ambush turns and lock avoidance.</summary>
        public static bool ApplyDoranParanoiaForewarning(PartyState state, List<string> events)
        {
            var scout = state?.GetCharacter("doran")
                        ?? state?.Characters?.FirstOrDefault(c => c.Role == HeroRole.Scout && !c.IsDowned && !c.IsPermanentlyOut);
            if (scout == null || scout.IsDowned || scout.IsPermanentlyOut) return false;
            if (scout.Scars != null && scout.Scars.Contains("scar_paranoia"))
            {
                scout.FocusBonus += 1;
                events?.Add("SCAR_SYNERGY_DORAN_FOREWARNING");
                return true;
            }
            return false;
        }

        /// <summary>Mira — Rün Yankısı: +3 synergy bonus on obelisk, rune, and seal-binding checks.</summary>
        public static int GetMiraRuneEchoBonus(PartyState state, bool isRuneOrSealAction, List<string> events)
        {
            if (!isRuneOrSealAction) return 0;
            var mage = state?.GetCharacter("mira")
                       ?? state?.Characters?.FirstOrDefault(c => c.Role == HeroRole.Mage && !c.IsPermanentlyOut);
            if (mage != null && mage.Scars != null && mage.Scars.Contains("scar_rune_echo"))
            {
                events?.Add("SCAR_SYNERGY_MIRA_RUNE_ECHO:3");
                return 3;
            }
            return 0;
        }

        /// <summary>Vex — Asit İzi: cleanses Vex's poisoned die for free and heals +2 HP during sulfur/toxic ash.</summary>
        public static bool ApplyVexAcidImmunityOnSulfurOrAsh(PartyState state, List<string> events)
        {
            var alch = state?.GetCharacter("vex")
                       ?? state?.Characters?.FirstOrDefault(c => c.Role == HeroRole.Alchemist && !c.IsPermanentlyOut);
            if (alch == null || alch.IsPermanentlyOut) return false;
            if (alch.Scars == null || !alch.Scars.Contains("scar_acid_mark")) return false;

            foreach (var d in alch.ForesightDice)
            {
                if (!d.Used && d.Status == ForesightDieStatus.Poisoned)
                    d.Status = ForesightDieStatus.Normal;
            }
            alch.Hp = Math.Min(alch.MaxHp, alch.Hp + 2);
            events?.Add("SCAR_SYNERGY_VEX_ACID_IMMUNITY:2");
            return true;
        }
    }
}
