using System;
using Newtonsoft.Json;
using Zindan.Core.Combat;

namespace Zindan.Core
{
    [Serializable]
    public sealed class SelectCampActionCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(SelectCampActionCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
        [JsonProperty("action")] public CampActionType Action { get; set; }
        [JsonProperty("focusTargetCharacterId")] public string FocusTargetCharacterId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class AdvanceToNextChapterCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(AdvanceToNextChapterCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
    }

    [Serializable]
    public sealed class StartBossEncounterCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(StartBossEncounterCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
        [JsonProperty("bossId")] public string BossId { get; set; } = BossEncounterEngine.VaelgorBossId;
        [JsonProperty("openingTactic")] public string OpeningTactic { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class ExecuteBossPlayerActionCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(ExecuteBossPlayerActionCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "kael";
        [JsonProperty("actionType")] public BossPlayerActionType ActionType { get; set; } = BossPlayerActionType.Strike;
        [JsonProperty("stanceOverride")] public CombatStance? StanceOverride { get; set; }
        [JsonProperty("selfForesightDieId")] public string SelfForesightDieId { get; set; } = string.Empty;
        [JsonProperty("targetAllyId")] public string TargetAllyId { get; set; } = string.Empty;
        [JsonProperty("allowAssistWindow")] public bool AllowAssistWindow { get; set; } = true;
    }

    [Serializable]
    public sealed class ResolveBossTurnCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(ResolveBossTurnCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "boss";
    }

    [Serializable]
    public sealed class TriggerEndingCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(TriggerEndingCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
        [JsonProperty("endingId")] public string EndingId { get; set; } = string.Empty;
    }
}
