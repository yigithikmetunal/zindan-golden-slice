using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Zindan.Core
{
    /// <summary>
    /// JSON-serializable player/system action contract ready for Solo, Hotseat, and future Online Co-op.
    /// </summary>
    public interface IGameCommand
    {
        string CommandType { get; }
        string ActorId { get; }
    }

    [Serializable]
    public sealed class SetStanceCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(SetStanceCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("stance")] public CombatStance Stance { get; set; } = CombatStance.Balanced;
    }

    [Serializable]
    public sealed class KaelBoostDieCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(KaelBoostDieCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "kael";
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
        [JsonProperty("boost")] public int Boost { get; set; } = 1;
    }

    [Serializable]
    public sealed class KaelGuardAllyCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(KaelGuardAllyCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "kael";
        [JsonProperty("allyId")] public string AllyId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class MiraMergeDiceCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(MiraMergeDiceCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "mira";
        [JsonProperty("firstDieId")] public string FirstDieId { get; set; } = string.Empty;
        [JsonProperty("secondDieId")] public string SecondDieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class MiraOverloadDieCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(MiraOverloadDieCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "mira";
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class UnlockDieCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(UnlockDieCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class VexCleanseDieCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(VexCleanseDieCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "vex";
        [JsonProperty("targetCharacterId")] public string TargetCharacterId { get; set; } = string.Empty;
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class VexReviveAllyCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(VexReviveAllyCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "vex";
        [JsonProperty("targetCharacterId")] public string TargetCharacterId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class CastVoteCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(CastVoteCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("optionId")] public string OptionId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class ResolveVoteCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(ResolveVoteCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
    }

    [Serializable]
    public sealed class ExecuteD20CheckCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(ExecuteD20CheckCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("choiceId")] public string ChoiceId { get; set; } = string.Empty;
        [JsonProperty("selfForesightDieId")] public string SelfForesightDieId { get; set; } = string.Empty;
        [JsonProperty("allowAssistWindow")] public bool AllowAssistWindow { get; set; } = true;
    }

    [Serializable]
    public sealed class AssistRollCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(AssistRollCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty; // Helper character ID
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class FinalizePendingRollCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(FinalizePendingRollCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
    }

    [Serializable]
    public sealed class TriggerEnemyCounterCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(TriggerEnemyCounterCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "enemy_spellhunter";
    }

    [Serializable]
    public sealed class ApplyDamageCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(ApplyDamageCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty; // Target character ID
        [JsonProperty("damage")] public int Damage { get; set; }
    }

    /// <summary>
    /// Type-safe polymorphic JSON serializer for IGameCommand using explicit CommandType dispatch
    /// (safe for future Online Co-op network payloads without insecure TypeNameHandling).
    /// </summary>
    public static class CommandSerializer
    {
        public static string Serialize(IGameCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            return JsonConvert.SerializeObject(command, Formatting.None);
        }

        public static IGameCommand Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Command JSON cannot be empty.", nameof(json));

            var obj = JObject.Parse(json);
            string typeName = obj["commandType"]?.Value<string>();
            if (string.IsNullOrWhiteSpace(typeName))
                throw new InvalidDataException("Missing commandType discriminator in command JSON.");

            switch (typeName)
            {
                case nameof(SetStanceCommand): return obj.ToObject<SetStanceCommand>();
                case nameof(KaelBoostDieCommand): return obj.ToObject<KaelBoostDieCommand>();
                case nameof(KaelGuardAllyCommand): return obj.ToObject<KaelGuardAllyCommand>();
                case nameof(MiraMergeDiceCommand): return obj.ToObject<MiraMergeDiceCommand>();
                case nameof(MiraOverloadDieCommand): return obj.ToObject<MiraOverloadDieCommand>();
                case nameof(UnlockDieCommand): return obj.ToObject<UnlockDieCommand>();
                case nameof(VexCleanseDieCommand): return obj.ToObject<VexCleanseDieCommand>();
                case nameof(VexReviveAllyCommand): return obj.ToObject<VexReviveAllyCommand>();
                case nameof(CastVoteCommand): return obj.ToObject<CastVoteCommand>();
                case nameof(ResolveVoteCommand): return obj.ToObject<ResolveVoteCommand>();
                case nameof(ExecuteD20CheckCommand): return obj.ToObject<ExecuteD20CheckCommand>();
                case nameof(AssistRollCommand): return obj.ToObject<AssistRollCommand>();
                case nameof(FinalizePendingRollCommand): return obj.ToObject<FinalizePendingRollCommand>();
                case nameof(TriggerEnemyCounterCommand): return obj.ToObject<TriggerEnemyCounterCommand>();
                case nameof(ApplyDamageCommand): return obj.ToObject<ApplyDamageCommand>();
                case nameof(SelectCampActionCommand): return obj.ToObject<SelectCampActionCommand>();
                case nameof(AdvanceToNextChapterCommand): return obj.ToObject<AdvanceToNextChapterCommand>();
                case nameof(StartBossEncounterCommand): return obj.ToObject<StartBossEncounterCommand>();
                case nameof(ExecuteBossPlayerActionCommand): return obj.ToObject<ExecuteBossPlayerActionCommand>();
                case nameof(ResolveBossTurnCommand): return obj.ToObject<ResolveBossTurnCommand>();
                case nameof(TriggerEndingCommand): return obj.ToObject<TriggerEndingCommand>();
                case nameof(CreateCustomPartyCommand): return obj.ToObject<CreateCustomPartyCommand>();
                case nameof(BardSootheClockCommand): return obj.ToObject<BardSootheClockCommand>();
                case nameof(RogueFlipDieCommand): return obj.ToObject<RogueFlipDieCommand>();
                case nameof(RogueSplitDieCommand): return obj.ToObject<RogueSplitDieCommand>();
                default:
                    throw new InvalidDataException($"Unknown commandType: {typeName}");
            }
        }
    }
}
