using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zindan.Core;
using Zindan.Core.Combat;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class CampaignUpgradeTests
    {
        private static string ResolveDataPath(string fileName)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "_Project", "Data", fileName);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            return Path.Combine("Assets", "_Project", "Data", fileName);
        }

        private static GoldenSliceScenarioData LoadFullCampaign()
        {
            return ScenarioLoader.LoadCampaignFromFiles(
                ResolveDataPath("story_golden_slice.json"),
                ResolveDataPath("story_chapter5_kizil_zindan.json"));
        }

        // ======================== 1. WORLD CLOCK (0..8) & STAGES ========================

        [Test]
        public void WorldClock_Stages2_4_6_8_EmitExpectedEventsAndLabels()
        {
            var campaign = LoadFullCampaign();
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var events = new List<string>();

            CampaignConsequenceEngine.AdvanceWorldClock(state, 2, events, campaign);
            Assert.That(CampaignConsequenceEngine.GetWorldClockStage(state), Is.EqualTo(WorldClockStage.AshRain));
            Assert.That(events, Contains.Item("WORLD_CLOCK_STAGE:2"));

            CampaignConsequenceEngine.AdvanceWorldClock(state, 2, events, campaign);
            Assert.That(CampaignConsequenceEngine.GetWorldClockStage(state), Is.EqualTo(WorldClockStage.CrackingSeals));
            Assert.That(events, Contains.Item("WORLD_CLOCK_STAGE:4"));

            CampaignConsequenceEngine.AdvanceWorldClock(state, 2, events, campaign);
            Assert.That(CampaignConsequenceEngine.GetWorldClockStage(state), Is.EqualTo(WorldClockStage.CrimsonSky));
            Assert.That(events, Contains.Item("WORLD_CLOCK_STAGE:6"));

            CampaignConsequenceEngine.AdvanceWorldClock(state, 2, events, campaign);
            Assert.That(CampaignConsequenceEngine.GetWorldClockStage(state), Is.EqualTo(WorldClockStage.AgeOfAsh));
            Assert.That(events, Contains.Item("WORLD_CLOCK_STAGE:8"));
            Assert.That(events, Contains.Item("TRIGGER_AGE_OF_ASH"));
            Assert.That(state.EndingId, Is.EqualTo("age_of_ash"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_age_of_ash"));
        }

        [Test]
        public void WorldClock_Stage8Overflow_ClampsAt8AndDoesNotDoubleTrigger()
        {
            var campaign = LoadFullCampaign();
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var ev1 = new List<string>();
            var ev2 = new List<string>();

            CampaignConsequenceEngine.AdvanceWorldClock(state, 10, ev1, campaign);
            Assert.That(state.WorldClock.CurrentSegments, Is.EqualTo(8));
            Assert.That(state.WorldClock.TriggeredCount, Is.EqualTo(1));

            var o2 = CampaignConsequenceEngine.AdvanceWorldClock(state, 3, ev2, campaign);
            Assert.That(o2.TriggeredRaid, Is.False);
            Assert.That(state.WorldClock.TriggeredCount, Is.EqualTo(1));
        }

        [Test]
        public void WorldClock_Stage4_AppliesExtraCounterPressureOnNormalDice()
        {
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 0, 0);
            var state = PartyState.CreateCampaignDefault(rng);
            var ev = new List<string>();

            CampaignConsequenceEngine.AdvanceWorldClock(state, 4, ev);
            CampaignConsequenceEngine.ApplyWorldClockCounterPressure(state, rng, ev);

            Assert.That(ev.Any(e => e.StartsWith("WORLD_CLOCK_COUNTER_PRESSURE:")), Is.True);
            Assert.That(state.Characters.SelectMany(c => c.ForesightDice)
                .Any(d => d.Status == ForesightDieStatus.Locked || d.Status == ForesightDieStatus.Poisoned), Is.True);
        }

        [Test]
        public void WorldClock_Stage6_ClosesSafeFlankChoiceInAct13()
        {
            var campaign = LoadFullCampaign();
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var gate = campaign.GetScene("act13_seal_gate");

            var before = CampaignConsequenceEngine.GetAvailableChoices(state, gate);
            Assert.That(before.Any(c => c.Id == "act13_safe_flank_escape"), Is.True);

            CampaignConsequenceEngine.AdvanceWorldClock(state, 6, new List<string>(), campaign);
            var after = CampaignConsequenceEngine.GetAvailableChoices(state, gate);
            Assert.That(after.Any(c => c.Id == "act13_safe_flank_escape"), Is.False);
            Assert.That(after.Any(c => c.Id == "act13_open_vaelgor_assault"), Is.True);
        }

        [Test]
        public void RegionalThreatClockOverflow_InCampaignMode_AdvancesWorldClockByOne()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(2, 2, 2, 2, 2, 2, 2, 2, 2);
            var state = PartyState.CreateCampaignDefault(rng);
            state.CurrentSceneId = "act1_spotlight";
            state.ThreatClock.CurrentSegments = 3;

            CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "vex",
                ChoiceId = "act1_vex_inspect",
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(4));
            Assert.That(state.WorldClock.CurrentSegments, Is.EqualTo(1));
        }

        // ======================== 2. CH1 -> CH2 SOREN BRANCHING ========================

        [Test]
        public void SorenBetrayed_RedirectsCh2EntryToSorenlessSceneWithHiddenNpc()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateCampaignDefault(rng);
            state.CurrentSceneId = "ch1_outro_blood_pact";

            // Trigger Ch1->Ch2 camp transition (grants ch1_soren_betrayed)
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "transition_to_forest_pact",
                AllowAssistWindow = false
            }, rng, campaign);
            Assert.That(state.ActiveCamp, Is.Not.Null);
            Assert.That(CampaignConsequenceEngine.HasFlag(state, "ch1_soren_betrayed"), Is.True);

            CommandProcessor.Execute(state, new AdvanceToNextChapterCommand(), rng, campaign);
            var scene = campaign.GetScene(state.CurrentSceneId);
            Assert.That(state.CurrentSceneId, Is.EqualTo("act4_forest_no_soren"));
            Assert.That(scene.HideNpc, Is.True);
        }

        [Test]
        public void SorenSaved_KeepsStandardCh2EntryWithSorenVisible()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateCampaignDefault(rng);
            state.CurrentSceneId = "ch1_outro_ash_escape";

            CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "doran",
                ChoiceId = "transition_to_forest_ash",
                AllowAssistWindow = false
            }, rng, campaign);
            CommandProcessor.Execute(state, new AdvanceToNextChapterCommand(), rng, campaign);

            Assert.That(state.CurrentSceneId, Is.EqualTo("act4_forest_entry"));
            Assert.That(campaign.GetScene(state.CurrentSceneId).HideNpc, Is.False);
        }

        [Test]
        public void SorenBetrayed_RedirectsAct13ToAlaricConfrontation()
        {
            var campaign = LoadFullCampaign();
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch1SorenBetrayed);

            string resolved = CampaignConsequenceEngine.ResolveDynamicSceneId(state, "act13_seal_gate", campaign);
            Assert.That(resolved, Is.EqualTo("act13_seal_gate_betrayed"));
        }

        [Test]
        public void FlagAliases_ResolveBidirectionallyForCampaignAndBaseFlags()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            CampaignConsequenceEngine.GrantFlagOrClue(state, "clue_council_kingdom_pact");
            CampaignConsequenceEngine.GrantFlagOrClue(state, "ch2_vaelen_truce");
            CampaignConsequenceEngine.GrantFlagOrClue(state, "brokk_exposed");

            Assert.That(CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.ClueCouncilPact), Is.True);
            Assert.That(CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch2VaelenAlly), Is.True);
            Assert.That(CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3GuildTruth), Is.True);
            Assert.That(state.Clues, Contains.Item(CampaignConsequenceEngine.ClueCouncilPact));
        }

        // ======================== 3. ALL 4 HERO SCAR SYNERGIES ========================

        [Test]
        public void SignatureScars_FirstDropAwardsRoleSpecificScar()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            ScarManager.ApplyDamage(state, state.GetCharacter("kael"), 99, new List<string>());
            ScarManager.ApplyDamage(state, state.GetCharacter("mira"), 99, new List<string>());
            ScarManager.ApplyDamage(state, state.GetCharacter("doran"), 99, new List<string>());
            ScarManager.ApplyDamage(state, state.GetCharacter("vex"), 99, new List<string>());

            Assert.That(state.GetCharacter("kael").Scars[0], Is.EqualTo("scar_deep_burn"));
            Assert.That(state.GetCharacter("mira").Scars[0], Is.EqualTo("scar_rune_echo"));
            Assert.That(state.GetCharacter("doran").Scars[0], Is.EqualTo("scar_paranoia"));
            Assert.That(state.GetCharacter("vex").Scars[0], Is.EqualTo("scar_acid_mark"));
        }

        [Test]
        public void KaelDeepBurn_HalvesFlameWaveDamageExactlyOnce()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var kael = state.GetCharacter("kael");
            kael.Scars.Add("scar_deep_burn");
            var ev = new List<string>();

            int first = CampaignConsequenceEngine.ApplyKaelDeepBurnFlameMitigation(kael, 10, ev);
            int second = CampaignConsequenceEngine.ApplyKaelDeepBurnFlameMitigation(kael, 10, ev);

            Assert.That(first, Is.EqualTo(5));
            Assert.That(second, Is.EqualTo(10));
            Assert.That(ev.Count(e => e == "SCAR_SYNERGY_KAEL_FLAME_SHIELD"), Is.EqualTo(1));
        }

        [Test]
        public void DoranParanoia_TriggersForewarningOnceOnAmbushTelegraph()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var doran = state.GetCharacter("doran");
            doran.Scars.Add("scar_paranoia");
            var ev = new List<string>();

            BossEncounterEngine.StartEncounter(state, BossEncounterEngine.CassianBossId, "vote_cassian_duel", new FixedRandomProvider(3), ev);
            Assert.That(doran.FocusBonus, Is.EqualTo(1));
            Assert.That(ev, Contains.Item("SCAR_SYNERGY_DORAN_FOREWARNING"));

            BossEncounterEngine.ResolveBossRound(state, new FixedRandomProvider(0), null, ev);
            Assert.That(ev.Count(e => e == "SCAR_SYNERGY_DORAN_FOREWARNING"), Is.EqualTo(1));
        }

        [Test]
        public void MiraRuneEcho_GrantsPlus3BonusOnObeliskAndSealActions()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 10);
            var state = PartyState.CreateCampaignDefault(rng);
            state.CurrentSceneId = "act4_forest_no_soren";
            state.GetCharacter("mira").Scars.Add("scar_rune_echo");

            // 10 + baseMod(2) + scar_rune_echo(3) = 15 (Full Success)
            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "mira",
                ChoiceId = "act4_nosoren_mira_obelisk",
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(res.Events, Contains.Item("SCAR_SYNERGY_BONUS:scar_rune_echo:3"));
            Assert.That(res.Events, Contains.Item("ROLL_FULL_SUCCESS"));
        }

        [Test]
        public void VexAcidMark_CleansesPoisonForFreeAndHeals2Hp()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var vex = state.GetCharacter("vex");
            var kael = state.GetCharacter("kael");
            vex.Scars.Add("scar_acid_mark");
            kael.Hp = 18;
            kael.ForesightDice[0].Status = ForesightDieStatus.Poisoned;
            var ev = new List<string>();

            var res = ForesightPool.VexCleansePoisonedDie(vex, kael, kael.ForesightDice[0].Id, ev);
            Assert.That(res.Success, Is.True);
            Assert.That(kael.Hp, Is.EqualTo(20));
            Assert.That(ev, Contains.Item("SCAR_SYNERGY_VEX_ACID_IMMUNITY:2"));

            // Also spending a poisoned die on Vex directly absorbs poison and heals +2 HP
            vex.Hp = 15;
            vex.ForesightDice[0].Status = ForesightDieStatus.Poisoned;
            var spend = ForesightPool.ConsumeDie(state, vex, vex.ForesightDice[0].Id, ev);
            Assert.That(spend.HpCostOrDamage, Is.EqualTo(0));
            Assert.That(vex.Hp, Is.EqualTo(17));
        }

        // ======================== 4. CAMP INTERLUDE SYSTEM ========================

        [Test]
        public void CampInterlude_EnforcesMaxTwoActionsAndPreventsDuplicatePick()
        {
            var rng = new FixedRandomProvider(4);
            var state = PartyState.CreateCampaignDefault(rng);
            CampInterludeSystem.BeginCamp(state, 1, 2, "act4_forest_entry", new List<string>());

            var r1 = CommandProcessor.Execute(state, new SelectCampActionCommand { Action = CampActionType.CombineClues }, rng);
            var dup = CommandProcessor.Execute(state, new SelectCampActionCommand { Action = CampActionType.CombineClues }, rng);
            var r2 = CommandProcessor.Execute(state, new SelectCampActionCommand { Action = CampActionType.WatchAndFocus, FocusTargetCharacterId = "mira" }, rng);
            var r3 = CommandProcessor.Execute(state, new SelectCampActionCommand { Action = CampActionType.HealAndCleanse }, rng);

            Assert.That(r1.Success, Is.True);
            Assert.That(dup.Success, Is.False);
            Assert.That(r2.Success, Is.True);
            Assert.That(r3.Success, Is.False);
            Assert.That(state.CampTacticalBonus, Is.EqualTo(2));
            Assert.That(state.GetCharacter("mira").FocusBonus, Is.EqualTo(1));
        }

        [Test]
        public void CampInterlude_HealAndRepairActionsRestoreHpPoisonGearAndLocks()
        {
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateCampaignDefault(rng);
            var kael = state.GetCharacter("kael");
            kael.Hp = 10;
            kael.IsDowned = true;
            kael.WeaponCondition = EquipmentCondition.Broken;
            kael.ArmorCondition = EquipmentCondition.Worn;
            kael.ForesightDice[0].Status = ForesightDieStatus.Locked;
            kael.ForesightDice[1].Status = ForesightDieStatus.Poisoned;

            CampInterludeSystem.BeginCamp(state, 2, 3, "act7_mines_entry", new List<string>());
            CommandProcessor.Execute(state, new SelectCampActionCommand { Action = CampActionType.HealAndCleanse }, rng);
            CommandProcessor.Execute(state, new SelectCampActionCommand { Action = CampActionType.RepairAndUnlock }, rng);

            Assert.That(kael.Hp, Is.EqualTo(16));
            Assert.That(kael.IsDowned, Is.False);
            Assert.That(kael.WeaponCondition, Is.EqualTo(EquipmentCondition.Intact));
            Assert.That(kael.ArmorCondition, Is.EqualTo(EquipmentCondition.Intact));
            Assert.That(kael.ForesightDice.All(d => d.Status == ForesightDieStatus.Normal), Is.True);
        }

        [Test]
        public void CampInterlude_GeneratesReactiveBanterForSorenBetrayalAndBrokkSecret()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch1SorenBetrayed);
            var camp1 = CampInterludeSystem.BeginCamp(state, 1, 2, "act4_forest_entry", new List<string>());
            Assert.That(camp1.Banter.Count, Is.EqualTo(4));
            Assert.That(camp1.Banter.Any(b => b.Line.Contains("Soren") || b.Line.Contains("Alaric")), Is.True);

            CampaignConsequenceEngine.GrantFlagOrClue(state, "brokk_secret_kept");
            var camp3 = CampInterludeSystem.BeginCamp(state, 3, 4, "act10_undercity_ally", new List<string>());
            Assert.That(camp3.Banter.Count, Is.EqualTo(4));
            Assert.That(camp3.Banter.Any(b => b.Line.Contains("Brokk")), Is.True);
        }

        [Test]
        public void CampInterlude_FiveStopRouteMarksCompletedAndNextProperly()
        {
            var state = PartyState.CreateCampaignDefault(new FixedRandomProvider(3));
            var camp = CampInterludeSystem.BeginCamp(state, 3, 4, "act10_undercity_ally", new List<string>());

            Assert.That(camp.RouteStops.Count, Is.EqualTo(5));
            Assert.That(camp.RouteStops.Count(s => s.Completed), Is.EqualTo(3));
            Assert.That(camp.RouteStops.Single(s => s.IsNext).RegionId, Is.EqualTo("undercity"));
        }

        // ======================== 5. DIFFICULTY SCALER & CASSIAN DUEL ========================

        [Test]
        public void DifficultyScaler_ScalesHpAndDamageMonotonicallyAcross1To5Players()
        {
            int hp1 = DifficultyScaler.ScaleHp(60, 1);
            int hp2 = DifficultyScaler.ScaleHp(60, 2);
            int hp3 = DifficultyScaler.ScaleHp(60, 3);
            int hp4 = DifficultyScaler.ScaleHp(60, 4);
            int hp5 = DifficultyScaler.ScaleHp(60, 5);

            Assert.That(hp1, Is.LessThan(hp2));
            Assert.That(hp2, Is.LessThan(hp3));
            Assert.That(hp3, Is.LessThan(hp4));
            Assert.That(hp4, Is.LessThan(hp5));
            Assert.That(hp4, Is.EqualTo(60));
            Assert.That(DifficultyScaler.ScaleDamage(10, 1), Is.LessThan(DifficultyScaler.ScaleDamage(10, 5)));
        }

        [Test]
        public void CassianBoss_DragonsteelDuelOpeningBreaksArmorAndReachesFallenPaladin()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 18, 18, 18);
            var state = PartyState.CreateCampaignDefault(rng);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch3DragonsteelBlade);

            var start = CommandProcessor.Execute(state, new StartBossEncounterCommand
            {
                BossId = BossEncounterEngine.CassianBossId,
                OpeningTactic = "vote_cassian_duel"
            }, rng, campaign);

            Assert.That(start.Events, Contains.Item("BOSS_OPENING_DRAGONSTEEL_BREAK"));
            Assert.That(state.ActiveBoss.ArmorDcOffset, Is.EqualTo(-2));
            Assert.That(state.ActiveBoss.CurrentHp, Is.LessThan(state.ActiveBoss.MaxHp));

            for (int i = 0; i < 3 && state.ActiveBoss != null; i++)
            {
                CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
                {
                    ActorId = "kael",
                    ActionType = BossPlayerActionType.Strike,
                    StanceOverride = CombatStance.Aggressive,
                    AllowAssistWindow = false
                }, rng, campaign);
            }

            Assert.That(state.ActiveBoss, Is.Null);
            Assert.That(CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CassianDefeated), Is.True);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_fallen_paladin"));
        }

        [Test]
        public void CassianBoss_CountertrapDisruptsFirstIntentAndReachesEmeraldEscape()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 18);
            var state = PartyState.CreateCampaignDefault(rng);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueCassianBetrayal);

            CommandProcessor.Execute(state, new StartBossEncounterCommand
            {
                BossId = BossEncounterEngine.CassianBossId,
                OpeningTactic = "vote_cassian_countertrap"
            }, rng, campaign);
            Assert.That(state.ActiveBoss.NextIntent.IsDisrupted, Is.True);
            Assert.That(state.ActiveBoss.SealProgress, Is.EqualTo(1));

            CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "doran",
                ActionType = BossPlayerActionType.BindSeal,
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(state.ActiveBoss, Is.Null);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_emerald_escape"));
        }

        [Test]
        public void CassianBoss_UprisingGrantsCityRebellionFlagOnCompletion()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 18);
            var state = PartyState.CreateCampaignDefault(rng);

            CommandProcessor.Execute(state, new StartBossEncounterCommand
            {
                BossId = BossEncounterEngine.CassianBossId,
                OpeningTactic = "vote_cassian_uprising"
            }, rng, campaign);
            CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "mira",
                ActionType = BossPlayerActionType.BindSeal,
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CityRebellion), Is.True);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_undercity_revolt"));
        }

        [Test]
        public void CassianBoss_TimeoutAfterThreeRoundsTriggersBetrayedSurvivors()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            var state = PartyState.CreateCampaignDefault(rng);

            CommandProcessor.Execute(state, new StartBossEncounterCommand
            {
                BossId = BossEncounterEngine.CassianBossId,
                OpeningTactic = "vote_cassian_duel"
            }, rng, campaign);

            for (int r = 0; r < 3 && state.ActiveBoss != null; r++)
            {
                // Keep party healthy so timeout triggers cleanly rather than wipe
                foreach (var c in state.Characters) { c.Hp = c.MaxHp; c.IsDowned = false; }
                CommandProcessor.Execute(state, new ResolveBossTurnCommand(), rng, campaign);
            }

            Assert.That(state.ActiveBoss, Is.Null);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_betrayed_survivors"));
        }

        // ======================== 6. VAELGOR 3-PHASE GRAND BOSS ========================

        [Test]
        public void VaelgorBoss_AppliesAllFourAct13AllyPayoffsOnStart()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateCampaignDefault(rng);
            state.WorldClock.CurrentSegments = 5;
            state.GetCharacter("kael").ForesightDice[0].Status = ForesightDieStatus.Locked;
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch2VaelenAlly);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch3SecretPassage);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch3DragonsteelBlade);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch4CityRebellion);

            var res = CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);

            Assert.That(res.Events, Contains.Item("ALLY_PAYOFF_VAELEN"));
            Assert.That(res.Events, Contains.Item("ALLY_PAYOFF_SECRET_PASSAGE"));
            Assert.That(res.Events, Contains.Item("ALLY_PAYOFF_DRAGONSTEEL"));
            Assert.That(res.Events, Contains.Item("ALLY_PAYOFF_CITY_REBELLION"));
            Assert.That(state.GetCharacter("kael").ForesightDice[0].Status, Is.EqualTo(ForesightDieStatus.Normal));
            Assert.That(state.ActiveBoss.ShieldHp, Is.EqualTo(5));
            Assert.That(state.ActiveBoss.AllyBonusFirstRound, Is.EqualTo(2));
            Assert.That(state.ActiveBoss.ArmorDcOffset, Is.EqualTo(-2));
            Assert.That(state.WorldClock.CurrentSegments, Is.EqualTo(4));
        }

        [Test]
        public void VaelgorBoss_Phase2WithTwoClues_UnlocksSilentSealAndBrokenCrown()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 18, 18, 18);
            var state = PartyState.CreateCampaignDefault(rng);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueCouncilPact);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueBrokenSeal);

            CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);
            state.ActiveBoss.ShieldHp = 0;
            state.ActiveBoss.CurrentHp = 40; // right above 66% threshold (39.6)

            CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "kael",
                ActionType = BossPlayerActionType.Strike,
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(state.ActiveBoss.CurrentPhaseIndex, Is.GreaterThanOrEqualTo(1));
            Assert.That(state.ActiveBoss.UnlockBrokenCrownRoute, Is.True);
            Assert.That(state.ActiveBoss.UnlockSilentSealRoute, Is.True);

            // Finish Silent Seal route with Mira Rün Yankısı (+2 per node -> 2 hits seal it)
            state.GetCharacter("mira").Scars.Add("scar_rune_echo");
            for (int i = 0; i < 2 && state.ActiveBoss != null; i++)
            {
                CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
                {
                    ActorId = "mira",
                    ActionType = BossPlayerActionType.BindSeal,
                    AllowAssistWindow = false
                }, rng, campaign);
            }
            Assert.That(state.EndingId, Is.EqualTo("silent_seal"));
        }

        [Test]
        public void VaelgorBoss_Phase2WithFewerThanTwoClues_KeepsAlternateRoutesLocked()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 18);
            var state = PartyState.CreateCampaignDefault(rng);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueCouncilPact); // only 1 clue

            CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);
            state.ActiveBoss.ShieldHp = 0;
            state.ActiveBoss.CurrentHp = 40;

            CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "kael",
                ActionType = BossPlayerActionType.Strike,
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(state.ActiveBoss.UnlockBrokenCrownRoute, Is.False);
            Assert.That(state.ActiveBoss.UnlockSilentSealRoute, Is.False);

            var blockedSeal = CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "mira",
                ActionType = BossPlayerActionType.BindSeal,
                AllowAssistWindow = false
            }, rng, campaign);
            Assert.That(blockedSeal.Success, Is.False);
        }

        [Test]
        public void VaelgorBoss_BrokenCrownRoute_TriggersBrokenCrownEnding()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 18, 18);
            var state = PartyState.CreateCampaignDefault(rng);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueCouncilPact);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueBrokenSeal);
            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.ClueCassianBetrayal); // 3 clues -> +2 expose/full

            CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);
            state.ActiveBoss.CurrentPhaseIndex = 1;
            state.ActiveBoss.UnlockBrokenCrownRoute = true;

            CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand { ActorId = "doran", ActionType = BossPlayerActionType.ExposeBetrayal, AllowAssistWindow = false }, rng, campaign);
            CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand { ActorId = "mira", ActionType = BossPlayerActionType.ExposeBetrayal, AllowAssistWindow = false }, rng, campaign);

            Assert.That(state.EndingId, Is.EqualTo("broken_crown"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_broken_crown"));
        }

        [Test]
        public void VaelgorBoss_SteelVictoryAndKaelSacrifice_TriggerLordOfAshesEnding()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateCampaignDefault(rng);

            CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);
            state.ActiveBoss.ShieldHp = 0;
            state.ActiveBoss.CurrentHp = 15;
            state.ActiveBoss.CurrentPhaseIndex = 2;
            state.ActiveBoss.KaelSacrificeAvailable = true;

            var sac = CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "kael",
                ActionType = BossPlayerActionType.KaelSacrificeStrike
            }, rng, campaign);

            Assert.That(sac.Events, Contains.Item("BOSS_KAEL_SACRIFICE:18"));
            Assert.That(state.GetCharacter("kael").Scars.Count, Is.EqualTo(1));
            Assert.That(state.EndingId, Is.EqualTo("lord_of_ashes"));
        }

        [Test]
        public void VaelgorBoss_AssistWindowInsideBossTurn_UpgradesPartialToFull()
        {
            var campaign = LoadFullCampaign();
            // Dice: Kael(2,2), Mira(5,2), Doran(2,2), Vex(2,2); Roll d20 = 10 (+2 base = 12 Partial!)
            var rng = new FixedRandomProvider(2, 2, 5, 2, 2, 2, 2, 2, 10);
            var state = PartyState.CreateCampaignDefault(rng);

            CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);
            var roll = CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = "kael",
                ActionType = BossPlayerActionType.Strike,
                AllowAssistWindow = true
            }, rng, campaign);

            Assert.That(roll.Events, Contains.Item("ASSIST_WINDOW_OPENED"));
            Assert.That(state.PendingRoll.Total, Is.EqualTo(12));

            var assist = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = "mira",
                DieId = state.GetCharacter("mira").ForesightDice[0].Id
            }, rng, campaign);
            Assert.That(assist.Events, Contains.Item("ASSIST_UPGRADED_TO_FULL"));

            var fin = CommandProcessor.Execute(state, new FinalizePendingRollCommand(), rng, campaign);
            Assert.That(fin.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(state.ActiveBoss.ShieldHp, Is.LessThan(10));
        }

        [Test]
        public void VaelgorBoss_DownedPressureEscalatesAfterTwoTurns_AndWipeTriggersAgeOfAsh()
        {
            var campaign = LoadFullCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 0, 0, 0, 0, 0, 0);
            var state = PartyState.CreateCampaignDefault(rng);

            CommandProcessor.Execute(state, new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId }, rng, campaign);
            var vex = state.GetCharacter("vex");
            ScarManager.ApplyDamage(state, vex, 99, new List<string>());
            Assert.That(vex.DownedTurnsRemaining, Is.EqualTo(2));

            CommandProcessor.Execute(state, new ResolveBossTurnCommand(), rng, campaign);
            Assert.That(vex.DownedTurnsRemaining, Is.EqualTo(1));

            var r2 = CommandProcessor.Execute(state, new ResolveBossTurnCommand(), rng, campaign);
            Assert.That(r2.Events, Contains.Item("DOWNED_PRESSURE_TICK:vex"));
            Assert.That(state.WorldClock.CurrentSegments, Is.GreaterThanOrEqualTo(1));

            // Party wipe triggers Age of Ash
            foreach (var c in state.Characters) { c.IsDowned = true; c.IsPermanentlyOut = true; }
            CommandProcessor.Execute(state, new ResolveBossTurnCommand(), rng, campaign);
            Assert.That(state.EndingId, Is.EqualTo("age_of_ash"));
        }

        // ======================== 7. CAMPAIGN COMMAND JSON SERIALIZATION ========================

        [Test]
        public void NewCampaignCommands_RoundTripJsonSerializeAndDeserialize()
        {
            IGameCommand[] cmds =
            {
                new SelectCampActionCommand { ActorId = "party", Action = CampActionType.WatchAndFocus, FocusTargetCharacterId = "mira" },
                new AdvanceToNextChapterCommand(),
                new StartBossEncounterCommand { BossId = BossEncounterEngine.VaelgorBossId, OpeningTactic = "assault" },
                new ExecuteBossPlayerActionCommand
                {
                    ActorId = "mira",
                    ActionType = BossPlayerActionType.BindSeal,
                    StanceOverride = CombatStance.Defensive,
                    SelfForesightDieId = "d1",
                    TargetAllyId = "kael",
                    AllowAssistWindow = true
                },
                new ResolveBossTurnCommand(),
                new TriggerEndingCommand { EndingId = "broken_crown" }
            };

            foreach (var cmd in cmds)
            {
                string json = CommandSerializer.Serialize(cmd);
                var restored = CommandSerializer.Deserialize(json);
                Assert.That(restored.GetType(), Is.EqualTo(cmd.GetType()));
                Assert.That(restored.CommandType, Is.EqualTo(cmd.CommandType));
                Assert.That(restored.ActorId, Is.EqualTo(cmd.ActorId));
            }
        }
    }
}
