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
        Warrior = 0,   // Kael / Savaşçı
        Mage = 1,      // Mira / Büyücü
        Scout = 2,     // Doran / Gözcü
        Alchemist = 3, // Vex / Simyacı
        Bard = 4,      // Ozan
        Rogue = 5      // Gölge Hırsızı
    }

    public enum CharacterClassType
    {
        Warrior = 0,
        Mage = 1,
        Scout = 2,
        Alchemist = 3,
        Bard = 4,
        Rogue = 5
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

    public enum EquipmentCondition
    {
        Intact = 0,
        Worn = 1,
        Broken = 2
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
        [JsonIgnore] public CharacterClassType ClassType { get => (CharacterClassType)Role; set => Role = (HeroRole)value; }
        [JsonProperty("portraitId")] public string PortraitId { get; set; } = string.Empty;
        [JsonProperty("playerLabel")] public string PlayerLabel { get; set; } = string.Empty;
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
        [JsonProperty("weaponCondition")] public EquipmentCondition WeaponCondition { get; set; } = EquipmentCondition.Intact;
        [JsonProperty("armorCondition")] public EquipmentCondition ArmorCondition { get; set; } = EquipmentCondition.Intact;
        [JsonProperty("downedTurnsRemaining")] public int DownedTurnsRemaining { get; set; }
        [JsonProperty("deepBurnMitigationUsed")] public bool DeepBurnMitigationUsed { get; set; }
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
        [JsonProperty("voteHistory")] public List<string> VoteHistory { get; set; } = new List<string>();
        [JsonProperty("chaptersCompleted")] public List<string> ChaptersCompleted { get; set; } = new List<string>();
        [JsonProperty("bossesDefeated")] public List<string> BossesDefeated { get; set; } = new List<string>();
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
        [JsonProperty("campaignMode")] public bool CampaignMode { get; set; }
        [JsonProperty("isCustomParty")] public bool IsCustomParty { get; set; }
        [JsonProperty("currentChapter")] public int CurrentChapter { get; set; } = 1;
        [JsonProperty("worldClock")] public ClockState WorldClock { get; set; } = new ClockState
        {
            Id = "clock_dragon_awakening",
            Name = "Ejderha'nın Uyanışı",
            TotalSegments = 8,
            CurrentSegments = 0,
            OnCompleteEventId = "TRIGGER_AGE_OF_ASH"
        };
        [JsonProperty("clues")] public List<string> Clues { get; set; } = new List<string>();
        [JsonProperty("campTacticalBonus")] public int CampTacticalBonus { get; set; }
        [JsonProperty("activeCamp")] public CampInterludeState ActiveCamp { get; set; }
        [JsonProperty("activeBoss")] public Zindan.Core.Combat.BossState ActiveBoss { get; set; }

        [JsonIgnore]
        public IReadOnlyList<CharacterState> Members => Characters;

        [JsonIgnore]
        public CharacterState ActiveCharacter =>
            Characters.Count > 0 ? Characters[Math.Max(0, Math.Min(Characters.Count - 1, ActiveCharacterIndex))] : null;

        public static PartyState CreateCampaignDefault(IRandomProvider rng, GamePlayMode mode = GamePlayMode.Solo)
        {
            var state = CreateDefault(rng, mode);
            state.CampaignMode = true;
            state.CurrentChapter = 1;
            return state;
        }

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
        [JsonProperty("isFullCampaign")] public bool IsFullCampaign { get; set; }
        [JsonProperty("scenes")] public List<GoldenSliceSceneData> Scenes { get; set; } = new List<GoldenSliceSceneData>();

        public GoldenSliceSceneData GetScene(string id) => Scenes.FirstOrDefault(s => s.Id == id);
    }

    [Serializable]
    public sealed class GoldenSliceSceneData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("actNumber")] public int ActNumber { get; set; }
        [JsonProperty("chapterNumber")] public int ChapterNumber { get; set; }
        [JsonProperty("regionId")] public string RegionId { get; set; } = "tavern";
        [JsonProperty("sceneType")] public string SceneType { get; set; } = "Spotlight";
        [JsonProperty("endingId")] public string EndingId { get; set; } = string.Empty;
        [JsonProperty("hideNpc")] public bool HideNpc { get; set; }
        [JsonProperty("worldClockDelta")] public int WorldClockDelta { get; set; }
        [JsonProperty("bossId")] public string BossId { get; set; } = string.Empty;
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
        [JsonProperty("requiredFlag")] public string RequiredFlag { get; set; } = string.Empty;
        [JsonProperty("forbiddenFlag")] public string ForbiddenFlag { get; set; } = string.Empty;
        [JsonProperty("requiredMinClues")] public int RequiredMinClues { get; set; }
        [JsonProperty("closedAtWorldClock6")] public bool ClosedAtWorldClock6 { get; set; }
        [JsonProperty("worldClockDelta")] public int WorldClockDelta { get; set; }
        [JsonProperty("startBossId")] public string StartBossId { get; set; } = string.Empty;
        [JsonProperty("triggerCampToChapter")] public int TriggerCampToChapter { get; set; }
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

        public static GoldenSliceScenarioData LoadCampaign(string baseChaptersJson, string chapter5Json)
        {
            var data = LoadFromJson(baseChaptersJson);
            data.IsFullCampaign = true;

            if (!string.IsNullOrWhiteSpace(chapter5Json))
            {
                var ch5 = JsonConvert.DeserializeObject<GoldenSliceScenarioData>(chapter5Json);
                if (ch5?.Scenes != null)
                {
                    foreach (var incoming in ch5.Scenes)
                    {
                        if (incoming == null || string.IsNullOrEmpty(incoming.Id)) continue;
                        int idx = data.Scenes.FindIndex(s => s.Id == incoming.Id);
                        if (idx >= 0) data.Scenes[idx] = incoming;
                        else data.Scenes.Add(incoming);
                    }
                }
            }

            // Upgrade chapter transition hooks strictly inside merged campaign mode (leaving base JSON untouched for 4-chapter tests).
            MarkCampTransition(data, "ch1_outro_ash_escape", 2);
            MarkCampTransition(data, "ch1_outro_blood_pact", 2, "ch1_soren_betrayed");
            MarkCampTransition(data, "ch1_outro_scarred_escape", 2);

            MarkCampTransition(data, "ch2_outro_obelisk", 3);
            MarkCampTransition(data, "ch2_outro_sanctuary", 3);
            MarkCampTransition(data, "ch2_outro_truce", 3);
            MarkCampTransition(data, "ch2_outro_scarred", 3);

            MarkCampTransition(data, "ch3_outro_dragonsteel", 4);
            MarkCampTransition(data, "ch3_outro_guild", 4);
            MarkCampTransition(data, "ch3_outro_descent", 4);
            MarkCampTransition(data, "ch3_outro_scarred", 4);

            // Ensure Ch1 dirty bargain explicitly records Soren's betrayal in campaign mode.
            var bargainScene = data.GetScene("act3_clutch_bargain");
            var bargainChoice = bargainScene?.GetChoice("clutch_bargain_roll");
            if (bargainChoice != null && string.IsNullOrEmpty(bargainChoice.GrantFlag))
            {
                bargainChoice.GrantFlag = "ch1_soren_betrayed";
            }

            // Upgrade Act 11 Cassian betrayal vote options to launch the multi-turn Cassian bridge boss encounter.
            var act11 = data.GetScene("act11_cassian_betrayal_vote");
            if (act11 != null)
            {
                foreach (var c in act11.Choices)
                {
                    if (string.IsNullOrEmpty(c.StartBossId))
                        c.StartBossId = "boss_cassian";
                }
            }

            // Upgrade Chapter 4's 4 outcome scenes into Camp B4->B5 transition bridges toward Act 13 (Kızıl Zindan).
            UpgradeCh4EndingToTransition(data, "ending_fallen_paladin", "ch4_cassian_defeated", "Kızıl Zindan’a İlerle (Bölüm 5)", "Cassian devrildi. Kamp molasının ardından Kızıl Zindan'ın mühür kapısına yürüyün.");
            UpgradeCh4EndingToTransition(data, "ending_emerald_escape", "", "Kızıl Zindan’a İlerle (Bölüm 5)", "Pusudan çıktınız. Kamp molasının ardından Kızıl Zindan'ın mühür kapısına yürüyün.");
            UpgradeCh4EndingToTransition(data, "ending_undercity_revolt", "ch4_city_rebellion", "Kızıl Zindan’a İlerle (Bölüm 5)", "Zümrüt halkı yanınızda. Kamp molasının ardından Kızıl Zindan'a yürüyün.");
            UpgradeCh4EndingToTransition(data, "ending_betrayed_survivors", "", "Kızıl Zindan’a İlerle (Bölüm 5)", "Yaralarınızı sarıp son hesaplaşma için Kızıl Zindan'a yürüyün.");

            return data;
        }

        public static GoldenSliceScenarioData LoadCampaignFromFiles(string basePath, string chapter5Path)
        {
            string baseJson = File.ReadAllText(basePath);
            string ch5Json = File.Exists(chapter5Path) ? File.ReadAllText(chapter5Path) : string.Empty;
            return LoadCampaign(baseJson, ch5Json);
        }

        private static void MarkCampTransition(GoldenSliceScenarioData data, string sceneId, int toChapter, string extraGrantFlag = "")
        {
            var scene = data.GetScene(sceneId);
            if (scene == null) return;
            foreach (var c in scene.Choices)
            {
                c.TriggerCampToChapter = toChapter;
                if (!string.IsNullOrEmpty(extraGrantFlag) && string.IsNullOrEmpty(c.GrantFlag))
                    c.GrantFlag = extraGrantFlag;
            }
        }

        private static void UpgradeCh4EndingToTransition(
            GoldenSliceScenarioData data, string sceneId, string grantFlag, string label, string description)
        {
            var scene = data.GetScene(sceneId);
            if (scene == null || data.GetScene("act13_seal_gate") == null) return;

            scene.SceneType = "Transition";
            scene.ChapterNumber = 4;
            if (scene.Choices == null || scene.Choices.Count == 0)
            {
                scene.Choices = new List<GoldenSliceChoiceData>
                {
                    new GoldenSliceChoiceData
                    {
                        Id = $"transition_to_dungeon_{sceneId}",
                        Label = label,
                        Description = description,
                        RecommendedCharacterId = "kael",
                        Dc = 0,
                        GrantFlag = grantFlag,
                        TriggerCampToChapter = 5,
                        NextSceneId = "act13_seal_gate",
                        FailNextSceneId = "act13_seal_gate",
                        SuccessLog = "Dört kahraman kamp ateşinin ardından Kızıl Zindan'ın eşiğine yürüdü."
                    }
                };
            }
        }
    }
}
