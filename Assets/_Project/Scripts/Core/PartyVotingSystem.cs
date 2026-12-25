using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public sealed class VoteResolutionResult
    {
        public bool Resolved { get; set; }
        public string WinningOptionId { get; set; } = string.Empty;
        public bool WasTieRollOff { get; set; }
        public string TieOptionA { get; set; } = string.Empty;
        public string TieOptionB { get; set; } = string.Empty;
        public string RollOffWinnerCharacterId { get; set; } = string.Empty;
        public string RollOffLoserCharacterId { get; set; } = string.Empty;
        public int WinnerRoll { get; set; }
        public int LoserRoll { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Act 2 4-character Party Voting System:
    /// - Majority option wins immediately.
    /// - 2-2 Tie triggers a 1d20 Will/Persuasion Roll-off between representatives of the two tied sides;
    ///   the losing side receives +1 Odak (FocusBonus) for the next turn.
    /// </summary>
    public static class PartyVotingSystem
    {
        public static bool CastVote(PartyState state, string characterId, string optionId)
        {
            if (state == null || string.IsNullOrWhiteSpace(characterId) || string.IsNullOrWhiteSpace(optionId))
                return false;
            if (state.GetCharacter(characterId) == null) return false;

            state.Votes[characterId] = optionId;
            return true;
        }

        public static VoteResolutionResult ResolveVote(PartyState state, IRandomProvider rng, List<string> events)
        {
            var result = new VoteResolutionResult();
            if (state == null || state.Votes.Count == 0)
            {
                result.Summary = "Henüz oy verilmedi.";
                return result;
            }

            var grouped = state.Votes
                .GroupBy(kv => kv.Value)
                .Select(g => new { OptionId = g.Key, Voters = g.Select(x => x.Key).ToList(), Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .ThenBy(g => g.OptionId, StringComparer.Ordinal)
                .ToList();

            // Clear majority (e.g. 4-0, 3-1, 2-1-1)
            if (grouped.Count == 1 || grouped[0].Count > grouped[1].Count)
            {
                result.Resolved = true;
                result.WinningOptionId = grouped[0].OptionId;
                result.Summary = $"Çoğunluk kararı ({grouped[0].Count} oy): {result.WinningOptionId}.";
                events?.Add($"VOTE_RESOLVED:{result.WinningOptionId}");
                return result;
            }

            // Tie (e.g. 2-2) -> 1d20 Will/Persuasion Roll-off!
            var sideA = grouped[0];
            var sideB = grouped[1];
            var repA = state.GetCharacter(sideA.Voters[0]);
            var repB = state.GetCharacter(sideB.Voters[0]);

            int bardModA = (repA != null && repA.Role == HeroRole.Bard) ? 2 : 0;
            int bardModB = (repB != null && repB.Role == HeroRole.Bard) ? 2 : 0;
            int rollA = 0, rollB = 0;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                rollA = rng.RollDie(20) + (repA?.BaseModifier ?? 0) + bardModA;
                rollB = rng.RollDie(20) + (repB?.BaseModifier ?? 0) + bardModB;
                if (rollA != rollB) break;
            }

            bool aWins = rollA >= rollB;
            var winnerSide = aWins ? sideA : sideB;
            var loserSide = aWins ? sideB : sideA;
            var winnerRep = aWins ? repA : repB;
            var loserRep = aWins ? repB : repA;

            // Grant +1 Odak to the losing side's voter(s) for next turn
            foreach (var loserId in loserSide.Voters)
            {
                var c = state.GetCharacter(loserId);
                if (c != null) c.FocusBonus += 1;
            }

            result.Resolved = true;
            result.WasTieRollOff = true;
            result.TieOptionA = sideA.OptionId;
            result.TieOptionB = sideB.OptionId;
            result.WinningOptionId = winnerSide.OptionId;
            result.RollOffWinnerCharacterId = winnerRep?.Id ?? string.Empty;
            result.RollOffLoserCharacterId = loserRep?.Id ?? string.Empty;
            result.WinnerRoll = aWins ? rollA : rollB;
            result.LoserRoll = aWins ? rollB : rollA;
            result.Summary =
                $"2–2 Eşitlik! İrade Çatışması: {winnerRep?.Name} ({result.WinnerRoll}) vs {loserRep?.Name} ({result.LoserRoll}). " +
                $"{winnerSide.OptionId} kazandı; karşı taraf sonraki tur için +1 Odak aldı.";

            events?.Add($"VOTE_TIE_ROLLOFF:{result.WinningOptionId}:{result.RollOffLoserCharacterId}");
            return result;
        }
    }
}
