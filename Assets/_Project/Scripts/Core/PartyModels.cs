using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Zindan.Core
{
    public enum GamePlayMode
    {
        Solo,
        Hotseat
    }

    public enum HeroRole
    {
        Warrior,   // Kael
        Mage,      // Mira
        Scout,     // Doran
        Alchemist  // Vex
    }

    public enum CombatStance
    {
        Aggressive,
        Balanced,
        Defensive
    }

    public enum D20OutcomeTier
    {
        Full,
        Partial,
        Fail
    }

    public enum ForesightDieStatus
    {
        Normal,
        Locked,
        Poisoned
    }

    [Serializable]
    public sealed class ForesightDie
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("value")] public int Value { get; set; } = 1;
        [JsonProperty("used")] public bool Used { get; set; }
        [JsonProperty("status")] public ForesightDieStatus Status { get; set; } = ForesightDieStatus.Normal;
        [JsonProperty("lockTurnsRemaining")] public int LockTurnsRemaining { get; set; }
        [JsonProperty("overloadBonus")] public int OverloadBonus { get; set; }

        public ForesightDie() { }

        public ForesightDie(string id, int value)
        {
            Id = id;
            Value = Math.Max(1, Math.Min(6, value));
        }
    }

    [Serializable]
    public sealed class CharacterState
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("role")] public HeroRole Role { get; set; }
        [JsonProperty("hp")] public int Hp { get; set; } = 24;
        [JsonProperty("maxHp")] public int MaxHp { get; set; } = 24;
        [JsonProperty("baseModifier")] public int BaseModifier { get; set; } = 1;
        [JsonProperty("focusBonus")] public int FocusBonus { get; set; }
        [JsonProperty("stance")] public CombatStance Stance { get; set; } = CombatStance.Balanced;
        [JsonProperty("isDowned")] public bool IsDowned { get; set; }
        [JsonProperty("isPermanentlyOut")] public bool IsPermanentlyOut { get; set; }
        [JsonProperty("guardingAllyId")] public string GuardingAllyId { get; set; } = string.Empty;
        [JsonProperty("foresightDice")] public List<ForesightDie> ForesightDice { get; set; } = new List<ForesightDie>();
        [JsonProperty("scars")] public List<string> Scars { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class ClockState
    {
        [JsonProperty("id")] public string Id { get; set; } = "clock_suspicion_raid";
        [JsonProperty("name")] public string Name { get; set; } = "Şüphe ve Baskın";
        [JsonProperty("totalSegments")] public int TotalSegments { get; set; } = 4;
        [JsonProperty("currentSegments")] public int CurrentSegments { get; set; }
        [JsonProperty("onCompleteEventId")] public string OnCompleteEventId { get; set; } = "TRIGGER_TAVERN_RAID";
        [JsonProperty("triggeredCount")] public int TriggeredCount { get; set; }
    }

    [Serializable]
    public sealed class AssistContribution
    {
        [JsonProperty("helperId")] public string HelperId { get; set; } = string.Empty;
        [JsonProperty("helperName")] public string HelperName { get; set; } = string.Empty;
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
        [JsonProperty("bonusValue")] public int BonusValue { get; set; }
    }

    [Serializable]
    public sealed class PendingRollState
    {
        [JsonProperty("rollId")] public string RollId { get; set; } = string.Empty;
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("choiceId")] public string ChoiceId { get; set; } = string.Empty;
        [JsonProperty("label")] public string Label { get; set; } = string.Empty;
        [JsonProperty("rawRoll")] public int RawRoll { get; set; }
        [JsonProperty("baseModifier")] public int BaseModifier { get; set; }
        [JsonProperty("selfForesightBonus")] public int SelfForesightBonus { get; set; }
        [JsonProperty("assistBonus")] public int AssistBonus { get; set; }
        [JsonProperty("fullThreshold")] public int FullThreshold { get; set; } = 15;
        [JsonProperty("stance")] public CombatStance Stance { get; set; } = CombatStance.Balanced;
        [JsonProperty("isClutch")] public bool IsClutch { get; set; }
        [JsonProperty("assistWindowOpen")] public bool AssistWindowOpen { get; set; }
        [JsonProperty("resolved")] public bool Resolved { get; set; }
        [JsonProperty("contributions")] public List<AssistContribution> Contributions { get; set; } = new List<AssistContribution>();

        [JsonIgnore] public int Total => RawRoll + BaseModifier + SelfForesightBonus + AssistBonus;
        [JsonIgnore] public D20OutcomeTier CurrentTier => D20Engine.ClassifyOutcome(RawRoll, Total, FullThreshold);
    }

    [Serializable]
    public sealed class PartyStats
    {
        [JsonProperty("fullSuccesses")] public int FullSuccesses { get; set; }
        [JsonProperty("partialSuccesses")] public int PartialSuccesses { get; set; }
        [JsonProperty("failures")] public int Failures { get; set; }
        [JsonProperty("nat20Count")] public int Nat20Count { get; set; }
        [JsonProperty("nat1Count")] public int Nat1Count { get; set; }
        [JsonProperty("assists")] public List<AssistContribution> Assists { get; set; } = new List<AssistContribution>();
    }

    [Serializable]
    public sealed class PartyState
    {
        [JsonProperty("playMode")] public GamePlayMode PlayMode { get; set; } = GamePlayMode.Solo;
        [JsonProperty("activeCharacterIndex")] public int ActiveCharacterIndex { get; set; }
        [JsonProperty("turnCounter")] public int TurnCounter { get; set; } = 1;
        [JsonProperty("currentSceneId")] public string CurrentSceneId { get; set; } = "act1_spotlight";
        [JsonProperty("currentRegionId")] public string CurrentRegionId { get; set; } = "tavern";
        [JsonProperty("endingId")] public string EndingId { get; set; } = string.Empty;
        [JsonProperty("partyInfoBonus")] public int PartyInfoBonus { get; set; }
        [JsonProperty("characters")] public List<CharacterState> Characters { get; set; } = new List<CharacterState>();
        [JsonProperty("flags")] public List<string> Flags { get; set; } = new List<string>();
        [JsonProperty("threatClock")] public ClockState ThreatClock { get; set; } = new ClockState();
        [JsonProperty("pendingRoll")] public PendingRollState PendingRoll { get; set; }
        [JsonProperty("votes")] public Dictionary<string, string> Votes { get; set; } = new Dictionary<string, string>();
        [JsonProperty("stats")] public PartyStats Stats { get; set; } = new PartyStats();
        [JsonProperty("eventLog")] public List<string> EventLog { get; set; } = new List<string>();

        [JsonIgnore]
        public CharacterState ActiveCharacter =>
            Characters.Count > 0 ? Characters[Math.Max(0, Math.Min(Characters.Count - 1, ActiveCharacterIndex))] : null;

        public CharacterState GetCharacter(string characterId)
        {
            return Characters.FirstOrDefault(c => c.Id == characterId);
        }

        public static PartyState CreateDefault(IRandomProvider rng, GamePlayMode mode = GamePlayMode.Solo)
        {
            var state = new PartyState
            {
                PlayMode = mode,
                TurnCounter = 1,
                CurrentSceneId = "act1_spotlight",
                ThreatClock = new ClockState
                {
                    Id = ClockManager.SuspicionRaidClockId,
                    Name = "Şüphe ve Baskın",
                    TotalSegments = 4,
                    CurrentSegments = 0,
                    OnCompleteEventId = ClockManager.TavernRaidEventId
                }
            };

            state.Characters.Add(new CharacterState
            {
                Id = "kael",
                Name = "Kael",
                Title = "Savaşçı",
                Role = HeroRole.Warrior,
                Hp = 28,
                MaxHp = 28,
                BaseModifier = 2
            });
            state.Characters.Add(new CharacterState
            {
                Id = "mira",
                Name = "Mira",
                Title = "Büyücü",
                Role = HeroRole.Mage,
                Hp = 20,
                MaxHp = 20,
                BaseModifier = 2
            });
            state.Characters.Add(new CharacterState
            {
                Id = "doran",
                Name = "Doran",
                Title = "Gözcü / Okçu",
                Role = HeroRole.Scout,
                Hp = 22,
                MaxHp = 22,
                BaseModifier = 2
            });
            state.Characters.Add(new CharacterState
            {
                Id = "vex",
                Name = "Vex",
                Title = "Simyacı",
                Role = HeroRole.Alchemist,
                Hp = 22,
                MaxHp = 22,
                BaseModifier = 2
            });

            ForesightPool.RefreshAllCharacters(state, rng);
            return state;
        }
    }

    // ======================== SCENARIO JSON DTOs ========================

    [Serializable]
    public sealed class GoldenSliceScenarioData
    {
        [JsonProperty("schemaVersion")] public string SchemaVersion { get; set; } = "1.0.0";
        [JsonProperty("scenarioId")] public string ScenarioId { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("startSceneId")] public string StartSceneId { get; set; } = "act1_spotlight";
        [JsonProperty("scenes")] public List<GoldenSliceSceneData> Scenes { get; set; } = new List<GoldenSliceSceneData>();

        public GoldenSliceSceneData GetScene(string id) => Scenes.FirstOrDefault(s => s.Id == id);
    }

    [Serializable]
    public sealed class GoldenSliceSceneData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("actNumber")] public int ActNumber { get; set; }
        [JsonProperty("regionId")] public string RegionId { get; set; } = "tavern";
        [JsonProperty("sceneType")] public string SceneType { get; set; } = "Spotlight";
        [JsonProperty("endingId")] public string EndingId { get; set; } = string.Empty;
        [JsonProperty("speakerId")] public string SpeakerId { get; set; } = string.Empty;
        [JsonProperty("speakerName")] public string SpeakerName { get; set; } = string.Empty;
        [JsonProperty("speakerRole")] public string SpeakerRole { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("atmosphere")] public string Atmosphere { get; set; } = string.Empty;
        [JsonProperty("dilemma")] public string Dilemma { get; set; } = string.Empty;
        [JsonProperty("threatClockFloor")] public int ThreatClockFloor { get; set; }
        [JsonProperty("resetThreatClockName")] public string ResetThreatClockName { get; set; } = string.Empty;
        [JsonProperty("enemyCounterTactic")] public string EnemyCounterTactic { get; set; } = "NONE";
        [JsonProperty("choices")] public List<GoldenSliceChoiceData> Choices { get; set; } = new List<GoldenSliceChoiceData>();

        public GoldenSliceChoiceData GetChoice(string id) => Choices.FirstOrDefault(c => c.Id == id);
    }

    [Serializable]
    public sealed class GoldenSliceChoiceData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("label")] public string Label { get; set; } = string.Empty;
        [JsonProperty("description")] public string Description { get; set; } = string.Empty;
        [JsonProperty("recommendedCharacterId")] public string RecommendedCharacterId { get; set; } = string.Empty;
        [JsonProperty("dc")] public int Dc { get; set; } = 15;
        [JsonProperty("isScoutOrLieCheck")] public bool IsScoutOrLieCheck { get; set; }
        [JsonProperty("isClutchCheck")] public bool IsClutchCheck { get; set; }
        [JsonProperty("bonusFlag")] public string BonusFlag { get; set; } = string.Empty;
        [JsonProperty("bonusFlagModifier")] public int BonusFlagModifier { get; set; }
        [JsonProperty("bonusScarId")] public string BonusScarId { get; set; } = string.Empty;
        [JsonProperty("bonusScarModifier")] public int BonusScarModifier { get; set; }
        [JsonProperty("grantFlag")] public string GrantFlag { get; set; } = string.Empty;
        [JsonProperty("grantPartyBonus")] public int GrantPartyBonus { get; set; }
        [JsonProperty("healPartyAmount")] public int HealPartyAmount { get; set; }
        [JsonProperty("cleansePartyPoison")] public bool CleansePartyPoison { get; set; }
        [JsonProperty("guardMostWounded")] public bool GuardMostWounded { get; set; }
        [JsonProperty("nextSceneId")] public string NextSceneId { get; set; } = string.Empty;
        [JsonProperty("failNextSceneId")] public string FailNextSceneId { get; set; } = string.Empty;
        [JsonProperty("successLog")] public string SuccessLog { get; set; } = string.Empty;
        [JsonProperty("failLog")] public string FailLog { get; set; } = string.Empty;
    }

    public static class ScenarioLoader
    {
        public static GoldenSliceScenarioData LoadFromJson(string json)
        {
            var data = JsonConvert.DeserializeObject<GoldenSliceScenarioData>(json);
            if (data == null || data.Scenes == null || data.Scenes.Count == 0)
                throw new InvalidDataException("Golden Slice scenario JSON is empty or invalid.");
            return data;
        }

        public static GoldenSliceScenarioData LoadFromFile(string path)
        {
            return LoadFromJson(File.ReadAllText(path));
        }
    }
}
