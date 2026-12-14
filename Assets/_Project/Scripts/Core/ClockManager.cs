using System;
using System.Collections.Generic;

namespace Zindan.Core
{
    public sealed class ClockAdvanceOutcome
    {
        public int NewSegments { get; set; }
        public bool TriggeredRaid { get; set; }
        public string FiredEventId { get; set; } = string.Empty;
    }

    /// <summary>
    /// Manages the Golden Slice's 4-segment Threat Clock: "Şüphe ve Baskın".
    /// Prevents overflow above 4/4 and fires TRIGGER_TAVERN_RAID exactly once per completion.
    /// </summary>
    public static class ClockManager
    {
        public const string SuspicionRaidClockId = "clock_suspicion_raid";
        public const string TavernRaidEventId = "TRIGGER_TAVERN_RAID";

        public static ClockAdvanceOutcome AdvanceThreatClock(PartyState state, int amount, List<string> events)
        {
            var outcome = new ClockAdvanceOutcome();
            if (state?.ThreatClock == null || amount <= 0) return outcome;

            var clk = state.ThreatClock;
            int prev = clk.CurrentSegments;
            int next = Math.Min(clk.TotalSegments, prev + amount);
            clk.CurrentSegments = next;
            outcome.NewSegments = next;

            events?.Add($"CLOCK_ADVANCED:{prev}->{next}/{clk.TotalSegments}");

            // Trigger raid event exactly once when reaching full segments (no double-trigger on overflow)
            if (prev < clk.TotalSegments && next >= clk.TotalSegments)
            {
                clk.TriggeredCount++;
                outcome.TriggeredRaid = true;
                outcome.FiredEventId = clk.OnCompleteEventId;
                events?.Add(clk.OnCompleteEventId);
            }

            return outcome;
        }

        public static void EnsureClockFloor(PartyState state, int floorSegments, List<string> events)
        {
            if (state?.ThreatClock == null) return;
            if (floorSegments > state.ThreatClock.CurrentSegments)
            {
                AdvanceThreatClock(state, floorSegments - state.ThreatClock.CurrentSegments, events);
            }
        }
    }
}
