using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zindan.Core;

namespace Zindan.Tests
{
    [TestFixture]
    public sealed class GoldenSliceTests
    {
        private static string ResolveScenarioJsonPath()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "_Project", "Data", "story_golden_slice.json");
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }

            return Path.Combine("Assets", "_Project", "Data", "story_golden_slice.json");
        }

        [Test]
        public void PartyCreation_InitializesFourDefaultHeroesWithTwoD6Each()
        {
            var rng = new FixedRandomProvider(6, 5, 4, 3, 2, 1, 5, 4);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);

            Assert.That(state.PlayMode, Is.EqualTo(GamePlayMode.Hotseat));
            Assert.That(state.Characters.Count, Is.EqualTo(4));
            Assert.That(state.Characters.Select(c => c.Id), Is.EqualTo(new[] { "kael", "mira", "doran", "vex" }));
            foreach (var c in state.Characters)
            {
                Assert.That(c.ForesightDice.Count, Is.EqualTo(2));
            }
            Assert.That(state.ThreatClock.TotalSegments, Is.EqualTo(4));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
        }

        [Test]
        public void D20Engine_StandardThresholdsAndNatural20And1_AreExact()
        {
            Assert.That(D20Engine.ClassifyOutcome(15, 15), Is.EqualTo(D20OutcomeTier.Full));
            Assert.That(D20Engine.ClassifyOutcome(14, 14), Is.EqualTo(D20OutcomeTier.Partial));
            Assert.That(D20Engine.ClassifyOutcome(10, 10), Is.EqualTo(D20OutcomeTier.Partial));
            Assert.That(D20Engine.ClassifyOutcome(9, 9), Is.EqualTo(D20OutcomeTier.Fail));
            Assert.That(D20Engine.ClassifyOutcome(20, 5), Is.EqualTo(D20OutcomeTier.Full));
            Assert.That(D20Engine.ClassifyOutcome(1, 25), Is.EqualTo(D20OutcomeTier.Fail));
        }

        [Test]
        public void D20Engine_AggressiveStance_LowersThresholdTo13_AddsDamage_AndMultipliesFailIncoming15x()
        {
            var rules = D20Engine.GetStanceRules(CombatStance.Aggressive);
            Assert.That(D20Engine.ComputeEffectiveFullThreshold(15, CombatStance.Aggressive), Is.EqualTo(13));
            Assert.That(rules.DamageModifier, Is.EqualTo(2));
            Assert.That(D20Engine.CalculateIncomingDamage(9, CombatStance.Aggressive, D20OutcomeTier.Fail), Is.EqualTo(14));
        }

        [Test]
        public void D20Engine_DefensiveStance_PreventsClockAdvanceOnPartial_AndReducesDamage()
        {
            var rng = new FixedRandomProvider(2, 2, 2, 2, 2, 2, 2, 2, 10);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            CommandProcessor.Execute(state, new SetStanceCommand { ActorId = "kael", Stance = CombatStance.Defensive }, rng);

            int hpBefore = state.GetCharacter("kael").Hp;
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                AllowAssistWindow = false
            }, rng);

            Assert.That(D20Engine.GetStanceRules(CombatStance.Defensive).DamageModifier, Is.EqualTo(-2));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0), "Defensive stance must block clock tick on 10-14 Partial.");
            Assert.That(state.GetCharacter("kael").Hp, Is.EqualTo(hpBefore - 2));
        }

        [Test]
        public void DoranPassive_GrantsNaturalPlusOneOnScoutOrLieChecks()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3), GamePlayMode.Solo);
            var doran = state.GetCharacter("doran");
            var kael = state.GetCharacter("kael");

            Assert.That(D20Engine.GetCharacterCheckModifier(doran, true, 0, 0), Is.EqualTo(doran.BaseModifier + 1));
            Assert.That(D20Engine.GetCharacterCheckModifier(kael, true, 0, 0), Is.EqualTo(kael.BaseModifier));
        }

        [Test]
        public void KaelBoostDie_Adds1Or2WithinBoundsAndDeductsHp()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(4, 5, 3, 3, 3, 3, 3, 3), GamePlayMode.Solo);
            var kael = state.GetCharacter("kael");
            int startHp = kael.Hp;

            var r1 = CommandProcessor.Execute(state, new KaelBoostDieCommand { ActorId = "kael", DieId = kael.ForesightDice[0].Id, Boost = 1 });
            Assert.That(r1.Success, Is.True);
            Assert.That(kael.ForesightDice[0].Value, Is.EqualTo(5));
            Assert.That(kael.Hp, Is.EqualTo(startHp - 2));

            var r2 = CommandProcessor.Execute(state, new KaelBoostDieCommand { ActorId = "kael", DieId = kael.ForesightDice[1].Id, Boost = 2 });
            Assert.That(r2.Success, Is.True);
            Assert.That(kael.ForesightDice[1].Value, Is.EqualTo(6), "Boost must never exceed 6.");
            Assert.That(kael.Hp, Is.EqualTo(startHp - 6));
        }

        [Test]
        public void KaelGuardAlly_InterceptsIncomingDamageIntendedForAlly()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3), GamePlayMode.Solo);
            var kael = state.GetCharacter("kael");
            var mira = state.GetCharacter("mira");
            int kaelHp = kael.Hp;
            int miraHp = mira.Hp;

            var guardRes = CommandProcessor.Execute(state, new KaelGuardAllyCommand { ActorId = "kael", AllyId = "mira" });
            Assert.That(guardRes.Success, Is.True);

            var dmgRes = CommandProcessor.Execute(state, new ApplyDamageCommand { ActorId = "mira", Damage = 8 });
            Assert.That(dmgRes.DamageResult.InterceptedByKael, Is.True);
            Assert.That(mira.Hp, Is.EqualTo(miraHp));
            Assert.That(kael.Hp, Is.EqualTo(kaelHp - 8));
        }

        [Test]
        public void MiraMergeDice_NormalMergeCombinesTwoDiceIntoOne()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3, 3, 2, 3, 3, 3, 3, 3), GamePlayMode.Solo);
            var mira = state.GetCharacter("mira");
            int hpBefore = mira.Hp;

            var res = CommandProcessor.Execute(state, new MiraMergeDiceCommand
            {
                ActorId = "mira",
                FirstDieId = mira.ForesightDice[0].Id,
                SecondDieId = mira.ForesightDice[1].Id
            });

            Assert.That(res.Success, Is.True);
            Assert.That(mira.ForesightDice.Count, Is.EqualTo(1));
            Assert.That(mira.ForesightDice[0].Value, Is.EqualTo(5));
            Assert.That(mira.Hp, Is.EqualTo(hpBefore));
        }

        [Test]
        public void MiraMergeDice_ExceedingSix_TriggersOverloadWithPowerBonusAndHpCost()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3, 3, 5, 4, 3, 3, 3, 3), GamePlayMode.Solo);
            var mira = state.GetCharacter("mira");
            int hpBefore = mira.Hp;

            var res = CommandProcessor.Execute(state, new MiraMergeDiceCommand
            {
                ActorId = "mira",
                FirstDieId = mira.ForesightDice[0].Id,
                SecondDieId = mira.ForesightDice[1].Id
            });

            Assert.That(res.Success, Is.True);
            Assert.That(res.Events, Contains.Item("MIRA_OVERLOAD"));
            Assert.That(mira.ForesightDice[0].Value, Is.EqualTo(6));
            Assert.That(mira.ForesightDice[0].OverloadBonus, Is.EqualTo(2));
            Assert.That(mira.Hp, Is.EqualTo(hpBefore - ForesightPool.OverloadHpCost));
        }

        [Test]
        public void MiraOverloadDie_AddsTwoAndTriggersOverloadAboveSix()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3, 3, 5, 2, 3, 3, 3, 3), GamePlayMode.Solo);
            var mira = state.GetCharacter("mira");
            int hpBefore = mira.Hp;

            var res = CommandProcessor.Execute(state, new MiraOverloadDieCommand { ActorId = "mira", DieId = mira.ForesightDice[0].Id });

            Assert.That(res.Success, Is.True);
            Assert.That(mira.ForesightDice[0].Value, Is.EqualTo(6));
            Assert.That(mira.ForesightDice[0].OverloadBonus, Is.EqualTo(2));
            Assert.That(mira.Hp, Is.EqualTo(hpBefore - ForesightPool.OverloadHpCost));
        }

        [Test]
        public void DoranUnlockDie_BreaksLockForOnly1Hp_WhileOthersPay3Hp()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(4), GamePlayMode.Solo);
            var doran = state.GetCharacter("doran");
            var kael = state.GetCharacter("kael");
            doran.ForesightDice[0].Status = ForesightDieStatus.Locked;
            kael.ForesightDice[0].Status = ForesightDieStatus.Locked;

            int doranHp = doran.Hp;
            int kaelHp = kael.Hp;

            var rDoran = CommandProcessor.Execute(state, new UnlockDieCommand { ActorId = "doran", DieId = doran.ForesightDice[0].Id });
            var rKael = CommandProcessor.Execute(state, new UnlockDieCommand { ActorId = "kael", DieId = kael.ForesightDice[0].Id });

            Assert.That(rDoran.Success, Is.True);
            Assert.That(doran.Hp, Is.EqualTo(doranHp - 1));
            Assert.That(doran.ForesightDice[0].Status, Is.EqualTo(ForesightDieStatus.Normal));

            Assert.That(rKael.Success, Is.True);
            Assert.That(kael.Hp, Is.EqualTo(kaelHp - 3));
            Assert.That(kael.ForesightDice[0].Status, Is.EqualTo(ForesightDieStatus.Normal));
        }

        [Test]
        public void VexCleanseDie_CleansesPoisonedDieOfAnyAlly()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(4), GamePlayMode.Solo);
            var kael = state.GetCharacter("kael");
            kael.ForesightDice[0].Status = ForesightDieStatus.Poisoned;

            var res = CommandProcessor.Execute(state, new VexCleanseDieCommand
            {
                ActorId = "vex",
                TargetCharacterId = "kael",
                DieId = kael.ForesightDice[0].Id
            });

            Assert.That(res.Success, Is.True);
            Assert.That(kael.ForesightDice[0].Status, Is.EqualTo(ForesightDieStatus.Normal));
        }

        [Test]
        public void VexReviveDownedAlly_StandsDownedAllyBackUpTo40PercentHp()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(4), GamePlayMode.Solo);
            var doran = state.GetCharacter("doran");
            CommandProcessor.Execute(state, new ApplyDamageCommand { ActorId = "doran", Damage = 50 });
            Assert.That(doran.IsDowned, Is.True);

            var res = CommandProcessor.Execute(state, new VexReviveAllyCommand { ActorId = "vex", TargetCharacterId = "doran" });

            Assert.That(res.Success, Is.True);
            Assert.That(doran.IsDowned, Is.False);
            Assert.That(doran.Hp, Is.GreaterThanOrEqualTo(9));
        }

        [Test]
        public void SpellhunterCounter_LocksHighestDieAndPoisonsAnotherDie()
        {
            var rng = new FixedRandomProvider(2, 3, 6, 4, 2, 2, 2, 2, 0);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);

            var res = CommandProcessor.Execute(state, new TriggerEnemyCounterCommand(), rng);

            Assert.That(res.Success, Is.True);
            Assert.That(state.GetCharacter("mira").ForesightDice[0].Status, Is.EqualTo(ForesightDieStatus.Locked));
            Assert.That(state.Characters.SelectMany(c => c.ForesightDice).Count(d => d.Status == ForesightDieStatus.Poisoned), Is.EqualTo(1));
        }

        [Test]
        public void PoisonedDie_DealsDamageOnSpend_AndExplodesOnThirdTurnRefreshIfUnspent()
        {
            var rng = new FixedRandomProvider(4);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            var mira = state.GetCharacter("mira");
            mira.ForesightDice[0].Status = ForesightDieStatus.Poisoned;
            int hpBefore = mira.Hp;

            // Advance from Turn 1 -> 2 -> 3 -> 4 (4 % 3 == 1 triggers refresh + poison explosion)
            var ev = new System.Collections.Generic.List<string>();
            ForesightPool.AdvanceTurnAndCheckRefresh(state, rng, ev);
            ForesightPool.AdvanceTurnAndCheckRefresh(state, rng, ev);
            int explosionDmg = ForesightPool.AdvanceTurnAndCheckRefresh(state, rng, ev);

            Assert.That(explosionDmg, Is.EqualTo(ForesightPool.PoisonDamage));
            Assert.That(mira.Hp, Is.EqualTo(hpBefore - ForesightPool.PoisonDamage));
            Assert.That(ev, Contains.Item("FORESIGHT_POOL_REFRESHED"));
        }

        [Test]
        public void ClutchRoll11_RescuedByAllyAssistDie4_UpgradesTo15FullSuccess()
        {
            // Initial dice: Kael(2,2), Mira(4,3), Doran(2,2), Vex(2,2); Roll d20 = 9 (+2 Kael baseMod = 11 -> Partial!)
            var rng = new FixedRandomProvider(2, 2, 4, 3, 2, 2, 2, 2, 9);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);

            var rollRes = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                AllowAssistWindow = true
            }, rng);

            Assert.That(rollRes.Events, Contains.Item("ASSIST_WINDOW_OPENED"));
            Assert.That(state.PendingRoll.Total, Is.EqualTo(11));
            Assert.That(state.PendingRoll.CurrentTier, Is.EqualTo(D20OutcomeTier.Partial));

            // Mira rescues Kael with her 4 die -> 11 + 4 = 15 (Full Success!)
            var miraDie = state.GetCharacter("mira").ForesightDice[0];
            var assistRes = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = "mira",
                DieId = miraDie.Id
            }, rng);

            Assert.That(assistRes.Success, Is.True);
            Assert.That(assistRes.Events, Contains.Item("ASSIST_UPGRADED_TO_FULL"));
            Assert.That(state.PendingRoll.Total, Is.EqualTo(15));
            Assert.That(state.PendingRoll.CurrentTier, Is.EqualTo(D20OutcomeTier.Full));

            var fin = CommandProcessor.Execute(state, new FinalizePendingRollCommand(), rng);
            Assert.That(fin.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.Stats.Assists.Count, Is.EqualTo(1));
        }

        [Test]
        public void AssistWindow_PreventsActorFromAssistingSelfOrUsingLockedDie()
        {
            var rng = new FixedRandomProvider(5, 5, 4, 4, 2, 2, 2, 2, 9);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.GetCharacter("mira").ForesightDice[0].Status = ForesightDieStatus.Locked;

            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "kael", AllowAssistWindow = true }, rng);

            var selfAssist = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = "kael",
                DieId = state.GetCharacter("kael").ForesightDice[0].Id
            }, rng);
            Assert.That(selfAssist.Success, Is.False);

            var lockedAssist = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = "mira",
                DieId = state.GetCharacter("mira").ForesightDice[0].Id
            }, rng);
            Assert.That(lockedAssist.Success, Is.False);
        }

        [Test]
        public void PartyVoting_ClearMajorityWinsImmediatelyWithoutRollOff()
        {
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_bluff_hide" });
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_bluff_hide" });
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_bluff_hide" });
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_confront_parchment" });

            var res = CommandProcessor.Execute(state, new ResolveVoteCommand(), rng);
            Assert.That(res.Success, Is.True);
            Assert.That(res.VoteResult.WasTieRollOff, Is.False);
            Assert.That(res.VoteResult.WinningOptionId, Is.EqualTo("vote_bluff_hide"));
        }

        [Test]
        public void PartyVoting_TwoToTwoTie_ResolvesViaRollOffAndGrantsLoserPlusOneFocus()
        {
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 17, 8);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_bluff_hide" });
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_bluff_hide" });
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_confront_parchment" });
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_confront_parchment" });

            var res = CommandProcessor.Execute(state, new ResolveVoteCommand(), rng);

            Assert.That(res.Success, Is.True);
            Assert.That(res.VoteResult.WasTieRollOff, Is.True);
            Assert.That(res.VoteResult.WinningOptionId, Is.EqualTo("vote_bluff_hide"));
            Assert.That(state.GetCharacter("mira").FocusBonus, Is.EqualTo(1));
            Assert.That(state.GetCharacter("vex").FocusBonus, Is.EqualTo(1));
            Assert.That(state.GetCharacter("kael").FocusBonus, Is.EqualTo(0));
        }

        [Test]
        public void ThreatClock_FourOfFour_TriggersTavernRaidOnceAndNeverOverflows()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3), GamePlayMode.Solo);
            var ev1 = new System.Collections.Generic.List<string>();
            var ev2 = new System.Collections.Generic.List<string>();

            ClockManager.AdvanceThreatClock(state, 3, ev1);
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(3));
            Assert.That(ev1, Does.Not.Contain(ClockManager.TavernRaidEventId));

            // 3/4 + 2 must clamp to 4/4 and trigger TRIGGER_TAVERN_RAID exactly once
            var outcome = ClockManager.AdvanceThreatClock(state, 2, ev2);
            Assert.That(outcome.NewSegments, Is.EqualTo(4));
            Assert.That(outcome.TriggeredRaid, Is.True);
            Assert.That(ev2.Count(e => e == ClockManager.TavernRaidEventId), Is.EqualTo(1));

            // Further advances must not double-trigger
            var ev3 = new System.Collections.Generic.List<string>();
            var outcome2 = ClockManager.AdvanceThreatClock(state, 2, ev3);
            Assert.That(outcome2.TriggeredRaid, Is.False);
            Assert.That(state.ThreatClock.TriggeredCount, Is.EqualTo(1));
        }

        [Test]
        public void ScarManager_ZeroHpFirstThreeTimes_AwardsUniqueScarsAndDowned40Percent_FourthIsPermanentOut()
        {
            var state = PartyState.CreateDefault(new FixedRandomProvider(3), GamePlayMode.Solo);
            var kael = state.GetCharacter("kael");

            for (int i = 1; i <= 3; i++)
            {
                var r = CommandProcessor.Execute(state, new ApplyDamageCommand { ActorId = "kael", Damage = 99 });
                Assert.That(r.DamageResult.TriggeredScar, Is.True);
                Assert.That(r.DamageResult.PermanentlyOut, Is.False);
                Assert.That(kael.Scars.Count, Is.EqualTo(i));
                Assert.That(kael.IsDowned, Is.True);
                Assert.That(kael.Hp, Is.EqualTo(11)); // 40% of 28 = 11.2 -> 11
                kael.IsDowned = false;
            }

            Assert.That(kael.Scars.Distinct().Count(), Is.EqualTo(3));

            var fourth = CommandProcessor.Execute(state, new ApplyDamageCommand { ActorId = "kael", Damage = 99 });
            Assert.That(fourth.DamageResult.TriggeredScar, Is.False);
            Assert.That(fourth.DamageResult.PermanentlyOut, Is.True);
            Assert.That(kael.Scars.Count, Is.EqualTo(3));
            Assert.That(kael.IsPermanentlyOut, Is.True);
        }

        [Test]
        public void ScenarioJson_LoadsAllFourActsAndThreeEndingsWithoutBrokenReferences()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            Assert.That(scenario.GetScene(scenario.StartSceneId), Is.Not.Null);
            Assert.That(scenario.Scenes.Select(s => s.ActNumber).Distinct().Count(), Is.GreaterThanOrEqualTo(12));
            Assert.That(scenario.Scenes.Select(s => s.RegionId).Distinct(), Is.EquivalentTo(new[] { "tavern", "forest", "mines", "undercity" }));
            Assert.That(scenario.Scenes.Count(s => s.SceneType == "Transition"), Is.EqualTo(11));
            Assert.That(scenario.Scenes.Count(s => s.SceneType == "Ending"), Is.EqualTo(4));

            foreach (var scene in scenario.Scenes)
            {
                foreach (var choice in scene.Choices)
                {
                    if (!string.IsNullOrEmpty(choice.NextSceneId))
                        Assert.That(scenario.GetScene(choice.NextSceneId), Is.Not.Null, $"Broken nextSceneId: {choice.NextSceneId}");
                    if (!string.IsNullOrEmpty(choice.FailNextSceneId))
                        Assert.That(scenario.GetScene(choice.FailNextSceneId), Is.Not.Null, $"Broken failNextSceneId: {choice.FailNextSceneId}");
                }
            }
        }

        [Test]
        public void AllGameCommands_RoundTripJsonSerializeAndDeserializeDeterministically()
        {
            IGameCommand[] commands =
            {
                new SetStanceCommand { ActorId = "kael", Stance = CombatStance.Aggressive },
                new KaelBoostDieCommand { ActorId = "kael", DieId = "d1", Boost = 2 },
                new KaelGuardAllyCommand { ActorId = "kael", AllyId = "mira" },
                new MiraMergeDiceCommand { ActorId = "mira", FirstDieId = "d1", SecondDieId = "d2" },
                new MiraOverloadDieCommand { ActorId = "mira", DieId = "d1" },
                new UnlockDieCommand { ActorId = "doran", DieId = "d1" },
                new VexCleanseDieCommand { ActorId = "vex", TargetCharacterId = "kael", DieId = "d1" },
                new VexReviveAllyCommand { ActorId = "vex", TargetCharacterId = "doran" },
                new CastVoteCommand { ActorId = "mira", OptionId = "vote_confront_parchment" },
                new ResolveVoteCommand(),
                new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "act1_doran_watch", SelfForesightDieId = "d1", AllowAssistWindow = true },
                new AssistRollCommand { ActorId = "vex", DieId = "d2" },
                new FinalizePendingRollCommand(),
                new TriggerEnemyCounterCommand(),
                new ApplyDamageCommand { ActorId = "kael", Damage = 12 }
            };

            foreach (var cmd in commands)
            {
                string json = CommandSerializer.Serialize(cmd);
                var restored = CommandSerializer.Deserialize(json);
                Assert.That(restored.GetType(), Is.EqualTo(cmd.GetType()));
                Assert.That(restored.CommandType, Is.EqualTo(cmd.CommandType));
                Assert.That(restored.ActorId, Is.EqualTo(cmd.ActorId));
            }
        }

        [Test]
        public void FullFourActGoldenSlice_ReachesAshEscapeEndingCleanlyViaCommands()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // 8 init dice + Act1(16) + Act3 counter(0) + Act3(16) + Act4(14) + Turn4 refresh(8x3) + Act6 counter(0) + Act6(12) + Act7(14) + Act9 counter(0) + Act9(15) + Turn7 refresh(8x3) + Act10(14) + Act12 counter(0) + Act12(12)
            var rng = new FixedRandomProvider(
                4, 3, 5, 4, 3, 2, 5, 4,
                16, 0, 16, 14,
                3, 3, 3, 3, 3, 3, 3, 3,
                0, 12, 14, 0, 15,
                3, 3, 3, 3, 3, 3, 3, 3,
                14, 0, 12);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);

            // Act 1: Mira deciphers parchment
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "mira", ChoiceId = "act1_mira_decipher", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.Flags, Contains.Item("clue_council_kingdom_pact"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act2_alaric_vote"));

            // Act 2: Group Vote -> Confront with Parchment
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_confront_parchment" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_confront_parchment" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_confront_parchment" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_bluff_hide" }, rng, scenario);
            CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);

            Assert.That(state.CurrentSceneId, Is.EqualTo("act3_clutch_confront"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(3));

            // Act 3: Clutch Roll succeeds cleanly -> Chapter 1 Transition Bridge
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "mira", ChoiceId = "clutch_confront_roll", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ch1_outro_ash_escape"));

            // Advance into Chapter 2: Fısıldayan Orman
            var trans = CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "transition_to_forest_ash", AllowAssistWindow = false }, rng, scenario);
            Assert.That(trans.Events, Contains.Item("REGION_CHANGED:forest"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act4_forest_entry"));
            Assert.That(state.CurrentRegionId, Is.EqualTo("forest"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.ThreatClock.Name, Is.EqualTo("Orman Takibi"));

            // Act 4: Doran finds forest shortcut
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "act4_doran_path", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.Flags, Contains.Item("forest_shortcut"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act5_obelisk_vote"));

            // Act 5: Group Vote -> Expose Vaelen
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_expose_vaelen" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_expose_vaelen" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_expose_vaelen" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_charge_vaelen" }, rng, scenario);
            CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("act6_clutch_parley"));

            // Act 6: Clutch Parley succeeds -> Chapter 2 Transition Bridge (ch2_outro_truce)
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "clutch_parley_roll", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ch2_outro_truce"));

            // Advance into Chapter 3: Demirçekiç Madenleri
            var minesTrans = CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "transition_to_mines_truce", AllowAssistWindow = false }, rng, scenario);
            Assert.That(minesTrans.Events, Contains.Item("REGION_CHANGED:mines"));
            Assert.That(state.Flags, Contains.Item("ch2_vaelen_truce"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act7_mines_entry"));
            Assert.That(state.CurrentRegionId, Is.EqualTo("mines"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.ThreatClock.Name, Is.EqualTo("Maden Çöküşü"));

            // Act 7: Mira inspects broken seal
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "mira", ChoiceId = "act7_mira_seal", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.Flags, Contains.Item("clue_broken_seal"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act8_brokk_vote"));

            // Act 8: Group Vote -> Deep Tunnel toward Kızıl Zindan
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_mines_tunnel" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_mines_tunnel" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_mines_tunnel" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_brokk_expose" }, rng, scenario);
            CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("act9_clutch_tunnel"));

            // Act 9: Clutch Tunnel succeeds -> Chapter 3 Transition Bridge (ch3_outro_descent)
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "clutch_tunnel_roll", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ch3_outro_descent"));

            // Advance into Chapter 4: Zümrüt Yeraltı Şehri
            var underTrans = CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "transition_to_undercity_descent", AllowAssistWindow = false }, rng, scenario);
            Assert.That(underTrans.Events, Contains.Item("REGION_CHANGED:undercity"));
            Assert.That(state.Flags, Contains.Item("ch3_secret_passage"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act10_undercity_ally"));
            Assert.That(state.CurrentRegionId, Is.EqualTo("undercity"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.ThreatClock.Name, Is.EqualTo("İhanet Çemberi"));

            // Act 10: Doran spots Cassian's hidden betrayal clue
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "act10_doran_watch_cassian", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.Flags, Contains.Item("clue_cassian_betrayal"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act11_cassian_betrayal_vote"));

            // Act 11: Betrayal Vote -> Countertrap
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_cassian_countertrap" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_cassian_countertrap" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_cassian_countertrap" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_cassian_duel" }, rng, scenario);
            CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("act12_clutch_countertrap"));

            // Act 12: Clutch Countertrap succeeds -> Grand Ending 2 (Zümrüt Pusudan Kurtuluş)
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = "doran", ChoiceId = "clutch_countertrap_roll", AllowAssistWindow = false }, rng, scenario);
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_emerald_escape"));
            Assert.That(state.EndingId, Is.EqualTo("emerald_escape"));
        }

        [Test]
        public void ForestEntry_ResetsThreatClockAndEmitsRegionChangedForest()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "ch1_outro_blood_pact";
            state.ThreatClock.CurrentSegments = 4;
            state.ThreatClock.TriggeredCount = 1;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "transition_to_forest_pact",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Success, Is.True);
            Assert.That(res.Events, Contains.Item("REGION_CHANGED:forest"));
            Assert.That(res.Events, Contains.Item("CLOCK_RESET:Orman Takibi"));
            Assert.That(state.CurrentRegionId, Is.EqualTo("forest"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.ThreatClock.TriggeredCount, Is.EqualTo(0));
            Assert.That(state.ThreatClock.Name, Is.EqualTo("Orman Takibi"));
        }

        [Test]
        public void Act4VexSmokeBomb_HealsPartyAndCleansesPoisonedDice()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 15);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act4_forest_entry";
            state.CurrentRegionId = "forest";

            var kael = state.GetCharacter("kael");
            var mira = state.GetCharacter("mira");
            kael.Hp = 10;
            mira.Hp = 12;
            mira.IsDowned = true;
            kael.ForesightDice[0].Status = ForesightDieStatus.Poisoned;
            mira.ForesightDice[0].Status = ForesightDieStatus.Poisoned;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "vex",
                ChoiceId = "act4_vex_smoke",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("PARTY_HEALED:5"));
            Assert.That(res.Events, Contains.Item("PARTY_POISON_CLEANSED"));
            Assert.That(kael.Hp, Is.EqualTo(15));
            Assert.That(mira.Hp, Is.EqualTo(17));
            Assert.That(mira.IsDowned, Is.False);
            Assert.That(state.Characters.SelectMany(c => c.ForesightDice).Any(d => d.Status == ForesightDieStatus.Poisoned), Is.False);
        }

        [Test]
        public void Act4KaelAmbushLine_GuardsMostWoundedAllyAutomatically()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 15);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act4_forest_entry";
            state.CurrentRegionId = "forest";

            state.GetCharacter("mira").Hp = 18;
            state.GetCharacter("doran").Hp = 6; // lowest HP ratio
            state.GetCharacter("vex").Hp = 16;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "act4_kael_ambush",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("KAEL_AUTO_GUARD:doran"));
            Assert.That(state.GetCharacter("kael").GuardingAllyId, Is.EqualTo("doran"));
            Assert.That(state.Flags, Contains.Item("kael_ambush_line"));
        }

        [Test]
        public void Act5ObeliskVote_TwoToTwoTie_ResolvesRollOffAndGrantsFocus()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // 8 init dice + roll-off (vote_charge_vaelen=6 vs vote_fire_obelisk=18, ordinal order) + LOCK_AND_POISON rng (0)
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 6, 18, 0);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);
            state.CurrentSceneId = "act5_obelisk_vote";
            state.CurrentRegionId = "forest";

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_fire_obelisk" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_fire_obelisk" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_charge_vaelen" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_charge_vaelen" }, rng, scenario);

            var res = CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);

            Assert.That(res.Success, Is.True);
            Assert.That(res.VoteResult.WasTieRollOff, Is.True);
            Assert.That(res.VoteResult.WinningOptionId, Is.EqualTo("vote_fire_obelisk"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act6_clutch_obelisk"));
            Assert.That(state.GetCharacter("doran").FocusBonus, Is.EqualTo(1));
            Assert.That(state.GetCharacter("vex").FocusBonus, Is.EqualTo(1));
        }

        [Test]
        public void Act6BossVaelen_ClutchAssistRescue_ReachesObeliskAwakenedEnding()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // Init dice: Kael(5,2), Mira(2,2), Doran(3,2), Vex(2,2); Roll d20 = 10 (+2 base +1 shortcut = 13 -> Partial!)
            var rng = new FixedRandomProvider(5, 2, 2, 2, 3, 2, 2, 2, 10);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);
            state.CurrentSceneId = "act6_clutch_obelisk";
            state.CurrentRegionId = "forest";
            state.Flags.Add("forest_shortcut");
            state.ThreatClock.CurrentSegments = 3;

            var roll = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "mira",
                ChoiceId = "clutch_obelisk_roll",
                AllowAssistWindow = true
            }, rng, scenario);

            Assert.That(roll.Events, Contains.Item("ASSIST_WINDOW_OPENED"));
            Assert.That(state.PendingRoll.Total, Is.EqualTo(13));
            Assert.That(state.PendingRoll.CurrentTier, Is.EqualTo(D20OutcomeTier.Partial));

            // Kael rescues Mira with his 5 die -> 13 + 5 = 18 (Full Success against DC 16!)
            var assist = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = "kael",
                DieId = state.GetCharacter("kael").ForesightDice[0].Id
            }, rng, scenario);

            Assert.That(assist.Success, Is.True);
            Assert.That(assist.Events, Contains.Item("ASSIST_UPGRADED_TO_FULL"));

            var fin = CommandProcessor.Execute(state, new FinalizePendingRollCommand(), rng, scenario);
            Assert.That(fin.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ch2_outro_obelisk"));
        }

        [Test]
        public void Act6BossVaelen_FailureTransitionsToFinalStandAndScarredSurvivorsEnding()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(2, 2, 2, 2, 2, 2, 2, 2, 3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act6_clutch_combat";
            state.CurrentRegionId = "forest";
            state.ThreatClock.CurrentSegments = 3;

            var fail = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "clutch_combat_roll",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(fail.Events, Contains.Item("ROLL_FAILURE"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act6_final_stand"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(4));
            Assert.That(state.GetCharacter("kael").Scars.Count, Is.EqualTo(1));

            var stand = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "final_stand_push",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(stand.Events, Contains.Item("SCENE_CHANGED:ch2_outro_scarred"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ch2_outro_scarred"));
        }

        [Test]
        public void MinesEntry_ResetsThreatClockToMadenCokusuAndEmitsRegionChangedMines()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "ch2_outro_obelisk";
            state.CurrentRegionId = "forest";
            state.ThreatClock.CurrentSegments = 4;
            state.ThreatClock.TriggeredCount = 1;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "mira",
                ChoiceId = "transition_to_mines_obelisk",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Success, Is.True);
            Assert.That(res.Events, Contains.Item("REGION_CHANGED:mines"));
            Assert.That(res.Events, Contains.Item("CLOCK_RESET:Maden Çöküşü"));
            Assert.That(state.Flags, Contains.Item("ch2_obelisk_ally"));
            Assert.That(state.CurrentRegionId, Is.EqualTo("mines"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.ThreatClock.TriggeredCount, Is.EqualTo(0));
            Assert.That(state.ThreatClock.Name, Is.EqualTo("Maden Çöküşü"));
        }

        [Test]
        public void Act7MiraSeal_GrantsBrokenSealClueAndPartyBonus()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 15);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act7_mines_entry";
            state.CurrentRegionId = "mines";
            int bonusBefore = state.PartyInfoBonus;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "mira",
                ChoiceId = "act7_mira_seal",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(state.Flags, Contains.Item("clue_broken_seal"));
            Assert.That(state.PartyInfoBonus, Is.EqualTo(bonusBefore + 2));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act8_brokk_vote"));
        }

        [Test]
        public void Act7KaelForge_DeepBurnScarGrantsSynergyBonusAndAutoGuard()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // Roll d20 = 10 + baseMod(2) + scar_deep_burn synergy(3) = 15 (Full Success!)
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 10);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act7_mines_entry";
            state.CurrentRegionId = "mines";
            state.GetCharacter("kael").Scars.Add("scar_deep_burn");
            state.GetCharacter("vex").Hp = 5;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "act7_kael_forge",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("SCAR_SYNERGY_BONUS:scar_deep_burn:3"));
            Assert.That(res.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(res.Events, Contains.Item("KAEL_AUTO_GUARD:vex"));
            Assert.That(state.GetCharacter("kael").GuardingAllyId, Is.EqualTo("vex"));
            Assert.That(state.Flags, Contains.Item("brokk_forge_respect"));
        }

        [Test]
        public void Act7VexSulfurWard_HealsParty6HpAndCleansesPoison()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 15);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act7_mines_entry";
            state.CurrentRegionId = "mines";

            var kael = state.GetCharacter("kael");
            var doran = state.GetCharacter("doran");
            kael.Hp = 12;
            doran.Hp = 9;
            doran.IsDowned = true;
            kael.ForesightDice[0].Status = ForesightDieStatus.Poisoned;
            doran.ForesightDice[0].Status = ForesightDieStatus.Poisoned;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "vex",
                ChoiceId = "act7_vex_vent",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("PARTY_HEALED:6"));
            Assert.That(res.Events, Contains.Item("PARTY_POISON_CLEANSED"));
            Assert.That(kael.Hp, Is.EqualTo(18));
            Assert.That(doran.Hp, Is.EqualTo(15));
            Assert.That(doran.IsDowned, Is.False);
            Assert.That(state.Characters.SelectMany(c => c.ForesightDice).Any(d => d.Status == ForesightDieStatus.Poisoned), Is.False);
        }

        [Test]
        public void Act8BrokkVote_TwoToTwoTie_ResolvesRollOffAndTransitionsToAct9()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // Ordinal order: "vote_brokk_expose" < "vote_brokk_keep_secret" -> give keep_secret higher roll (18 vs 5)
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 5, 18, 0);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);
            state.CurrentSceneId = "act8_brokk_vote";
            state.CurrentRegionId = "mines";

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_brokk_keep_secret" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_brokk_keep_secret" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_brokk_expose" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_brokk_expose" }, rng, scenario);

            var res = CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);

            Assert.That(res.Success, Is.True);
            Assert.That(res.VoteResult.WasTieRollOff, Is.True);
            Assert.That(res.VoteResult.WinningOptionId, Is.EqualTo("vote_brokk_keep_secret"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act9_clutch_forge_pact"));
            Assert.That(state.GetCharacter("mira").FocusBonus, Is.EqualTo(1));
            Assert.That(state.GetCharacter("doran").FocusBonus, Is.EqualTo(1));
        }

        [Test]
        public void Act9BossBrokk_ClutchFailureTransitionsToCollapseEscapeAndEmberScarredEnding()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(2, 2, 2, 2, 2, 2, 2, 2, 3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act9_clutch_forge_pact";
            state.CurrentRegionId = "mines";
            state.ThreatClock.CurrentSegments = 3;

            var fail = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "clutch_forge_roll",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(fail.Events, Contains.Item("ROLL_FAILURE"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act9_collapse_escape"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(4));
            Assert.That(state.GetCharacter("kael").Scars.Count, Is.EqualTo(1));

            var esc = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "collapse_escape_push",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(esc.Events, Contains.Item("SCENE_CHANGED:ch3_outro_scarred"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ch3_outro_scarred"));
        }

        [Test]
        public void UndercityEntry_ResetsThreatClockToIhanetCemberiAndEmitsRegionChangedUndercity()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "ch3_outro_dragonsteel";
            state.CurrentRegionId = "mines";
            state.ThreatClock.CurrentSegments = 4;
            state.ThreatClock.TriggeredCount = 1;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "transition_to_undercity_dragonsteel",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Success, Is.True);
            Assert.That(res.Events, Contains.Item("REGION_CHANGED:undercity"));
            Assert.That(res.Events, Contains.Item("CLOCK_RESET:İhanet Çemberi"));
            Assert.That(state.Flags, Contains.Item("ch3_dragonsteel_blade"));
            Assert.That(state.CurrentRegionId, Is.EqualTo("undercity"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(0));
            Assert.That(state.ThreatClock.TriggeredCount, Is.EqualTo(0));
            Assert.That(state.ThreatClock.Name, Is.EqualTo("İhanet Çemberi"));
        }

        [Test]
        public void Act10DoranWatchCassian_ParanoiaScarGrantsSynergyAndBetrayalClue()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // Roll d20 = 9 + baseMod(2) + scout(+1) + scar_paranoia synergy(3) = 15 (Full Success!)
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 9);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act10_undercity_ally";
            state.CurrentRegionId = "undercity";
            state.GetCharacter("doran").Scars.Add("scar_paranoia");

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "doran",
                ChoiceId = "act10_doran_watch_cassian",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("SCAR_SYNERGY_BONUS:scar_paranoia:3"));
            Assert.That(res.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(state.Flags, Contains.Item("clue_cassian_betrayal"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act11_cassian_betrayal_vote"));
        }

        [Test]
        public void Act10VexFeast_HealsParty6HpAndCleansesPoison()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 15);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act10_undercity_ally";
            state.CurrentRegionId = "undercity";

            var mira = state.GetCharacter("mira");
            var vex = state.GetCharacter("vex");
            mira.Hp = 10;
            vex.Hp = 11;
            mira.IsDowned = true;
            mira.ForesightDice[0].Status = ForesightDieStatus.Poisoned;
            vex.ForesightDice[0].Status = ForesightDieStatus.Poisoned;

            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "vex",
                ChoiceId = "act10_vex_accept_feast",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(res.Events, Contains.Item("PARTY_HEALED:6"));
            Assert.That(res.Events, Contains.Item("PARTY_POISON_CLEANSED"));
            Assert.That(mira.Hp, Is.EqualTo(16));
            Assert.That(vex.Hp, Is.EqualTo(17));
            Assert.That(mira.IsDowned, Is.False);
            Assert.That(state.Characters.SelectMany(c => c.ForesightDice).Any(d => d.Status == ForesightDieStatus.Poisoned), Is.False);
        }

        [Test]
        public void Act11CassianBetrayalVote_TwoToTwoTie_ResolvesRollOffAndTransitionsToAct12()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // Ordinal order: "vote_cassian_countertrap" < "vote_cassian_duel" -> give duel higher roll (19 vs 6)
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 3, 3, 6, 19, 0);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);
            state.CurrentSceneId = "act11_cassian_betrayal_vote";
            state.CurrentRegionId = "undercity";

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "kael", OptionId = "vote_cassian_duel" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "mira", OptionId = "vote_cassian_duel" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "doran", OptionId = "vote_cassian_countertrap" }, rng, scenario);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = "vex", OptionId = "vote_cassian_countertrap" }, rng, scenario);

            var res = CommandProcessor.Execute(state, new ResolveVoteCommand(), rng, scenario);

            Assert.That(res.Success, Is.True);
            Assert.That(res.VoteResult.WasTieRollOff, Is.True);
            Assert.That(res.VoteResult.WinningOptionId, Is.EqualTo("vote_cassian_duel"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act12_clutch_duel"));
            Assert.That(state.GetCharacter("doran").FocusBonus, Is.EqualTo(1));
            Assert.That(state.GetCharacter("vex").FocusBonus, Is.EqualTo(1));
        }

        [Test]
        public void Act12CassianDuel_ClutchAssistRescue_ReachesFallenPaladinEnding()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            // Init dice: Kael(2,2), Mira(5,2), Doran(2,2), Vex(2,2); Roll d20 = 6 (+2 base +3 dragonsteel = 11 -> Partial!)
            var rng = new FixedRandomProvider(2, 2, 5, 2, 2, 2, 2, 2, 6);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Hotseat);
            state.CurrentSceneId = "act12_clutch_duel";
            state.CurrentRegionId = "undercity";
            state.Flags.Add("ch3_dragonsteel_blade");
            state.ThreatClock.CurrentSegments = 3;

            var roll = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "clutch_duel_roll",
                AllowAssistWindow = true
            }, rng, scenario);

            Assert.That(roll.Events, Contains.Item("ASSIST_WINDOW_OPENED"));
            Assert.That(state.PendingRoll.Total, Is.EqualTo(11));
            Assert.That(state.PendingRoll.CurrentTier, Is.EqualTo(D20OutcomeTier.Partial));

            // Mira assists Kael with her 5 die -> 11 + 5 = 16 (Full Success against DC 16!)
            var assist = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = "mira",
                DieId = state.GetCharacter("mira").ForesightDice[0].Id
            }, rng, scenario);

            Assert.That(assist.Success, Is.True);
            Assert.That(assist.Events, Contains.Item("ASSIST_UPGRADED_TO_FULL"));

            var fin = CommandProcessor.Execute(state, new FinalizePendingRollCommand(), rng, scenario);
            Assert.That(fin.Events, Contains.Item("ROLL_FULL_SUCCESS"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_fallen_paladin"));
            Assert.That(state.EndingId, Is.EqualTo("fallen_paladin"));
        }

        [Test]
        public void Act12CassianFailure_TransitionsToBridgeFallAndBetrayedSurvivorsEnding()
        {
            var scenario = ScenarioLoader.LoadFromFile(ResolveScenarioJsonPath());
            var rng = new FixedRandomProvider(2, 2, 2, 2, 2, 2, 2, 2, 3);
            var state = PartyState.CreateDefault(rng, GamePlayMode.Solo);
            state.CurrentSceneId = "act12_clutch_duel";
            state.CurrentRegionId = "undercity";
            state.ThreatClock.CurrentSegments = 3;

            var fail = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "clutch_duel_roll",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(fail.Events, Contains.Item("ROLL_FAILURE"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("act12_bridge_fall"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(4));
            Assert.That(state.GetCharacter("kael").Scars.Count, Is.EqualTo(1));

            var esc = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "kael",
                ChoiceId = "bridge_fall_push",
                AllowAssistWindow = false
            }, rng, scenario);

            Assert.That(esc.Events, Contains.Item("ENDING_REACHED:betrayed_survivors"));
            Assert.That(state.CurrentSceneId, Is.EqualTo("ending_betrayed_survivors"));
            Assert.That(state.EndingId, Is.EqualTo("betrayed_survivors"));
        }
    }
}
