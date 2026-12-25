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
    public sealed class PartyCreationTests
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

        private static GoldenSliceScenarioData LoadCampaign()
        {
            return ScenarioLoader.LoadCampaignFromFiles(
                ResolveDataPath("story_golden_slice.json"),
                ResolveDataPath("story_chapter5_kizil_zindan.json"));
        }

        // ======================== 1. PARTY SIZE (1..5), REJECTION & NAMES ========================

        [Test]
        public void CreateCustomParty_AcceptsOneThroughFiveMembers()
        {
            for (int size = 1; size <= 5; size++)
            {
                var drafts = Enumerable.Range(0, size)
                    .Select(i => new CharacterDraft
                    {
                        Name = $"Kahraman{i + 1}",
                        ClassType = (CharacterClassType)(i % 6)
                    }).ToList();

                var state = new PartyState();
                var res = CommandProcessor.Execute(state, new CreateCustomPartyCommand
                {
                    PlayMode = size == 1 ? GamePlayMode.Solo : GamePlayMode.Hotseat,
                    Drafts = drafts
                }, new FixedRandomProvider(3));

                Assert.That(res.Success, Is.True, $"Size {size} must succeed.");
                Assert.That(state.Characters.Count, Is.EqualTo(size));
                Assert.That(state.IsCustomParty, Is.True);
            }
        }

        [Test]
        public void CreateCustomParty_RejectsZeroAndSixMembers()
        {
            var state = new PartyState();
            var r0 = CommandProcessor.Execute(state, new CreateCustomPartyCommand { Drafts = new List<CharacterDraft>() });
            Assert.That(r0.Success, Is.False);

            var six = Enumerable.Range(0, 6).Select(i => new CharacterDraft { Name = $"H{i}", ClassType = CharacterClassType.Warrior }).ToList();
            var r6 = CommandProcessor.Execute(state, new CreateCustomPartyCommand { Drafts = six });
            Assert.That(r6.Success, Is.False);
        }

        [Test]
        public void CreateCustomParty_EmptyNamesUseDefaultsAndDuplicatesAreDisambiguated()
        {
            var state = new PartyState();
            var res = CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Hotseat,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "Karan", ClassType = CharacterClassType.Rogue },
                    new CharacterDraft { Name = "Karan", ClassType = CharacterClassType.Warrior }
                }
            }, new FixedRandomProvider(4));

            Assert.That(res.Success, Is.True);
            Assert.That(state.Characters[0].Name, Is.Not.Empty);
            Assert.That(state.Characters[1].Name, Is.EqualTo("Karan"));
            Assert.That(state.Characters[2].Name, Is.EqualTo("Karan 2"));
            Assert.That(state.Characters[0].PlayerLabel, Is.EqualTo("Oyuncu 1"));
            Assert.That(state.Characters[2].PlayerLabel, Is.EqualTo("Oyuncu 3"));
        }

        [Test]
        public void ClassDefinitionCatalog_ContainsAllSixClassesWithExpectedHpAndSynergySummary()
        {
            Assert.That(ClassDefinitionCatalog.All.Count, Is.EqualTo(6));
            Assert.That(ClassDefinitionCatalog.Get(CharacterClassType.Warrior).BaseHp, Is.EqualTo(24));
            Assert.That(ClassDefinitionCatalog.Get(CharacterClassType.Mage).BaseHp, Is.EqualTo(18));
            Assert.That(ClassDefinitionCatalog.Get(CharacterClassType.Scout).BaseHp, Is.EqualTo(20));
            Assert.That(ClassDefinitionCatalog.Get(CharacterClassType.Alchemist).BaseHp, Is.EqualTo(20));
            Assert.That(ClassDefinitionCatalog.Get(CharacterClassType.Bard).BaseHp, Is.EqualTo(19));
            Assert.That(ClassDefinitionCatalog.Get(CharacterClassType.Rogue).BaseHp, Is.EqualTo(19));

            string summary = ClassDefinitionCatalog.BuildPartySynergySummary(new[] { CharacterClassType.Bard, CharacterClassType.Rogue });
            Assert.That(summary, Does.Contain("Şifa: Eksik"));
            Assert.That(summary, Does.Contain("Ön Saf: Eksik"));
        }

        // ======================== 2. BARD (OZAN) MANIPULATIONS ========================

        [Test]
        public void BardSootheClock_ConsumesDieAndReducesThreatClockByOne()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Efsun", ClassType = CharacterClassType.Bard } }
            }, new FixedRandomProvider(4, 3, 2));
            state.ThreatClock.CurrentSegments = 3;

            var bard = state.Characters[0];
            var res = CommandProcessor.Execute(state, new BardSootheClockCommand
            {
                ActorId = bard.Id,
                DieId = bard.ForesightDice[0].Id
            });

            Assert.That(res.Success, Is.True);
            Assert.That(res.Events, Contains.Item("BARD_SOOTHED_CLOCK:1"));
            Assert.That(state.ThreatClock.CurrentSegments, Is.EqualTo(2));
            Assert.That(bard.ForesightDice[0].Used, Is.True);
        }

        [Test]
        public void BardDiplomacyBonus_AndHoarseEchoScar_GrantPlus2AndPlus3()
        {
            var campaign = LoadCampaign();
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Ayla", ClassType = CharacterClassType.Bard } }
            }, new FixedRandomProvider(3, 3, 3));
            var bard = state.Characters[0];
            bard.Scars.Add("scar_hoarse_echo");

            var voteScene = campaign.GetScene("act2_alaric_vote");
            var confront = voteScene.GetChoice("vote_confront_parchment");
            var ev = new List<string>();
            int bonus = PartyRoleResolver.GetBardOrRogueChoiceBonus(state, bard, confront, ev);

            Assert.That(bonus, Is.EqualTo(5));
            Assert.That(ev, Contains.Item("BARD_DIPLOMACY_BONUS:2"));
            Assert.That(ev, Contains.Item("SCAR_SYNERGY_BONUS:scar_hoarse_echo:3"));
        }

        [Test]
        public void Bard_ReceivesPlusTwoTieRollOffPersuasionBonus()
        {
            var rng = new FixedRandomProvider(4, 4, 4, 4, 10, 10);
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Hotseat,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Tuna", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "Demir", ClassType = CharacterClassType.Warrior }
                }
            }, rng);

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = state.Characters[0].Id, OptionId = "opt_a" }, rng);
            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = state.Characters[1].Id, OptionId = "opt_b" }, rng);
            var vote = CommandProcessor.Execute(state, new ResolveVoteCommand(), rng);

            Assert.That(vote.VoteResult.WasTieRollOff, Is.True);
            Assert.That(vote.VoteResult.WinningOptionId, Is.EqualTo("opt_a"));
            Assert.That(vote.VoteResult.WinnerRoll, Is.EqualTo(14)); // 10 + 2 base + 2 bard
            Assert.That(vote.VoteResult.LoserRoll, Is.EqualTo(12));  // 10 + 2 base
        }

        // ======================== 3. ROGUE (GÖLGE HIRSIZI) MANIPULATIONS ========================

        [Test]
        public void RogueFlipDie_InvertsDieValueWithinOneToSix()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Karan", ClassType = CharacterClassType.Rogue } }
            }, new FixedRandomProvider(1, 2, 6));
            var rogue = state.Characters[0];

            var r1 = CommandProcessor.Execute(state, new RogueFlipDieCommand { ActorId = rogue.Id, DieId = rogue.ForesightDice[0].Id });
            var r2 = CommandProcessor.Execute(state, new RogueFlipDieCommand { ActorId = rogue.Id, DieId = rogue.ForesightDice[1].Id });
            var r3 = CommandProcessor.Execute(state, new RogueFlipDieCommand { ActorId = rogue.Id, DieId = rogue.ForesightDice[2].Id });

            Assert.That(r1.Success && r2.Success && r3.Success, Is.True);
            Assert.That(rogue.ForesightDice[0].Value, Is.EqualTo(6));
            Assert.That(rogue.ForesightDice[1].Value, Is.EqualTo(5));
            Assert.That(rogue.ForesightDice[2].Value, Is.EqualTo(1));
        }

        [Test]
        public void RogueSplitDie_SplitsHighDieIntoTwoAndRejectsOne()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Sarp", ClassType = CharacterClassType.Rogue } }
            }, new FixedRandomProvider(6, 1, 4));
            var rogue = state.Characters[0];

            var ok = CommandProcessor.Execute(state, new RogueSplitDieCommand { ActorId = rogue.Id, DieId = rogue.ForesightDice[0].Id });
            Assert.That(ok.Success, Is.True);
            Assert.That(rogue.ForesightDice.Count, Is.EqualTo(4));
            Assert.That(rogue.ForesightDice[0].Value, Is.EqualTo(3));
            Assert.That(rogue.ForesightDice[3].Value, Is.EqualTo(3));

            var rejectOne = CommandProcessor.Execute(state, new RogueSplitDieCommand { ActorId = rogue.Id, DieId = rogue.ForesightDice[1].Id });
            Assert.That(rejectOne.Success, Is.False);
        }

        [Test]
        public void Rogue_ShadowWoundScar_GrantsPlusThreeOnTrapAndStealth()
        {
            var campaign = LoadCampaign();
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Maya", ClassType = CharacterClassType.Rogue } }
            }, new FixedRandomProvider(3, 3, 3));
            var rogue = state.Characters[0];
            rogue.Scars.Add("scar_shadow_wound");

            var act11 = campaign.GetScene("act11_cassian_betrayal_vote");
            var trap = act11.GetChoice("vote_cassian_countertrap");
            var ev = new List<string>();
            int bonus = PartyRoleResolver.GetBardOrRogueChoiceBonus(state, rogue, trap, ev);

            Assert.That(bonus, Is.EqualTo(5));
            Assert.That(ev, Contains.Item("ROGUE_INFILTRATION_BONUS:2"));
            Assert.That(ev, Contains.Item("SCAR_SYNERGY_BONUS:scar_shadow_wound:3"));
        }

        [Test]
        public void SignatureScars_BardAndRogueReceiveHoarseEchoAndShadowWound()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Hotseat,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Lir", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "Vural", ClassType = CharacterClassType.Rogue }
                }
            }, new FixedRandomProvider(3));

            ScarManager.ApplyDamage(state, state.Characters[0], 99, new List<string>());
            ScarManager.ApplyDamage(state, state.Characters[1], 99, new List<string>());

            Assert.That(state.Characters[0].Scars[0], Is.EqualTo("scar_hoarse_echo"));
            Assert.That(state.Characters[1].Scars[0], Is.EqualTo("scar_shadow_wound"));
        }

        // ======================== 4. SOLO (1-HERO) & 5-HERO SCALING ========================

        [Test]
        public void SoloOneHero_GetsThreeForesightDice_Plus6Hp_And065xBossHp()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Solo,
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Tekin", ClassType = CharacterClassType.Warrior } }
            }, new FixedRandomProvider(5, 4, 3));

            Assert.That(state.Characters[0].ForesightDice.Count, Is.EqualTo(3));
            Assert.That(state.Characters[0].MaxHp, Is.EqualTo(24 + 6));
            Assert.That(DifficultyScaler.GetHpMultiplier(1), Is.EqualTo(0.65f));
            Assert.That(DifficultyScaler.ScaleHp(60, 1), Is.EqualTo(39));
        }

        [Test]
        public void SoloOneHero_CanUseSelfForesightClutchInsideAssistWindow()
        {
            // 3 solo dice (5, 2, 2) + d20 roll 9 (+2 base = 11 -> Partial)
            var rng = new FixedRandomProvider(5, 2, 2, 9);
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Solo,
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Tekin", ClassType = CharacterClassType.Scout } }
            }, rng);
            var hero = state.Characters[0];

            var roll = CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = hero.Id, AllowAssistWindow = true }, rng);
            Assert.That(roll.Events, Contains.Item("ASSIST_WINDOW_OPENED"));

            var clutch = CommandProcessor.Execute(state, new AssistRollCommand { ActorId = hero.Id, DieId = hero.ForesightDice[0].Id }, rng);
            Assert.That(clutch.Success, Is.True);
            Assert.That(clutch.Events, Contains.Item("SELF_CLUTCH_ASSIST_APPLIED"));
            Assert.That(clutch.Events, Contains.Item("ASSIST_UPGRADED_TO_FULL"));
            Assert.That(state.PendingRoll.Total, Is.EqualTo(16));
        }

        [Test]
        public void FiveHeroParty_ScalesBossHp120x_AddsCounterPressure_AndCapsAssistAtOne()
        {
            var rng = new FixedRandomProvider(3, 4, 5, 2, 6, 3, 2, 4, 5, 1, 9);
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Hotseat,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "H1", ClassType = CharacterClassType.Warrior },
                    new CharacterDraft { Name = "H2", ClassType = CharacterClassType.Mage },
                    new CharacterDraft { Name = "H3", ClassType = CharacterClassType.Scout },
                    new CharacterDraft { Name = "H4", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "H5", ClassType = CharacterClassType.Rogue }
                }
            }, rng);

            Assert.That(DifficultyScaler.ScaleHp(60, 5), Is.EqualTo(72));
            Assert.That(DifficultyScaler.GetCounterTargetBonus(5), Is.EqualTo(1));

            // Counter locks 1 and poisons 2 (total 3 affected dice in 5-hero party)
            ForesightPool.ApplySpellhunterCounter(state, new FixedRandomProvider(0, 0));
            int affected = state.Characters.SelectMany(c => c.ForesightDice).Count(d => d.Status != ForesightDieStatus.Normal);
            Assert.That(affected, Is.EqualTo(3));

            // Assist cap = 1 per roll
            CommandProcessor.Execute(state, new ExecuteD20CheckCommand { ActorId = state.Characters[0].Id, AllowAssistWindow = true }, rng);
            var a1 = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = state.Characters[1].Id,
                DieId = state.Characters[1].ForesightDice.First(d => d.Status != ForesightDieStatus.Locked).Id
            }, rng);
            var a2 = CommandProcessor.Execute(state, new AssistRollCommand
            {
                ActorId = state.Characters[2].Id,
                DieId = state.Characters[2].ForesightDice.First(d => d.Status != ForesightDieStatus.Locked).Id
            }, rng);

            Assert.That(a1.Success, Is.True);
            Assert.That(a2.Success, Is.False);
        }

        [Test]
        public void DifficultyScaler_MatchesSpecForTwoAndThreePlayers()
        {
            Assert.That(DifficultyScaler.GetHpMultiplier(2), Is.EqualTo(0.80f));
            Assert.That(DifficultyScaler.GetHpMultiplier(3), Is.EqualTo(0.90f));
            Assert.That(DifficultyScaler.GetHpMultiplier(4), Is.EqualTo(1.00f));
        }

        // ======================== 5. CUSTOM 3-HERO PARTY WITHOUT KAEL/MIRA/DORAN/VEX ========================

        [Test]
        public void CustomThreeHero_BardRogueMage_ResolvesRolesAndFallbacksWithoutNullRef()
        {
            var campaign = LoadCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 15, 16);
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Hotseat,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Efsun", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "Gölge", ClassType = CharacterClassType.Rogue },
                    new CharacterDraft { Name = "Nyx", ClassType = CharacterClassType.Mage }
                }
            }, rng);

            // Missing Alchemist ("vex") falls back cleanly to Mage ("Nyx") without granting free class bonus
            var res = CommandProcessor.Execute(state, new ExecuteD20CheckCommand
            {
                ActorId = "vex",
                ChoiceId = "act1_vex_inspect",
                AllowAssistWindow = false
            }, rng, campaign);

            Assert.That(res.Success, Is.True);
            Assert.That(res.Events, Contains.Item($"FALLBACK_ROLE_ATTEMPT:{state.Characters[2].Id}"));
            Assert.That(state.PartyInfoBonus, Is.EqualTo(0), "Fallback non-Alchemist must not receive Alchemist's free bonus.");
            Assert.That(state.CurrentSceneId, Is.EqualTo("act2_alaric_vote"));
        }

        [Test]
        public void CustomParty_TextFormattingReplacesLegacyNamesWithCustomNames()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Bora", ClassType = CharacterClassType.Warrior },
                    new CharacterDraft { Name = "Efsun", ClassType = CharacterClassType.Bard }
                }
            }, new FixedRandomProvider(3));

            string formatted = PartyRoleResolver.FormatTextForParty(state, "Kael'in kılıcı hazır; Vex yarayı inceler.");
            Assert.That(formatted, Does.Contain("Bora'in"));
            Assert.That(formatted, Does.Not.Contain("Kael"));
            Assert.That(formatted, Does.Not.Contain("Vex"));
        }

        [Test]
        public void CustomThreeHero_CampBanterUsesCustomNamesAndSixClassVoices()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Efsun", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "Karan", ClassType = CharacterClassType.Rogue },
                    new CharacterDraft { Name = "Nyx", ClassType = CharacterClassType.Mage }
                }
            }, new FixedRandomProvider(3));

            CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch1SorenBetrayed);
            var camp = CampInterludeSystem.BeginCamp(state, 1, 2, "act4_forest_entry", new List<string>());

            Assert.That(camp.Banter.Count, Is.EqualTo(3));
            Assert.That(camp.Banter.Select(b => b.SpeakerName), Is.EqualTo(new[] { "Efsun", "Karan", "Nyx" }));
            Assert.That(camp.Banter.All(b => !string.IsNullOrWhiteSpace(b.Line)), Is.True);
        }

        [Test]
        public void CustomSingleHero_VoteResolvesImmediatelyWithoutTie()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Solo,
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Oran", ClassType = CharacterClassType.Bard } }
            }, new FixedRandomProvider(3, 3, 3));

            CommandProcessor.Execute(state, new CastVoteCommand { ActorId = state.Characters[0].Id, OptionId = "vote_bluff_hide" });
            var res = CommandProcessor.Execute(state, new ResolveVoteCommand());
            Assert.That(res.Success, Is.True);
            Assert.That(res.VoteResult.WasTieRollOff, Is.False);
            Assert.That(res.VoteResult.WinningOptionId, Is.EqualTo("vote_bluff_hide"));
        }

        [Test]
        public void CustomThreeHero_FullVoteAndBossSupportWorksWithoutKael()
        {
            var campaign = LoadCampaign();
            var rng = new FixedRandomProvider(3, 3, 3, 3, 3, 3, 18, 18);
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Hotseat,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Efsun", ClassType = CharacterClassType.Bard },
                    new CharacterDraft { Name = "Karan", ClassType = CharacterClassType.Rogue },
                    new CharacterDraft { Name = "Nyx", ClassType = CharacterClassType.Mage }
                }
            }, rng);

            BossEncounterEngine.StartEncounter(state, BossEncounterEngine.CassianBossId, "vote_cassian_duel", rng, new List<string>());
            var trapRes = CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = state.Characters[1].Id, // Rogue SetTrap
                ActionType = BossPlayerActionType.SetTrap,
                AllowAssistWindow = false
            }, rng, campaign);
            Assert.That(trapRes.Events, Contains.Item("ROGUE_INFILTRATION_BONUS:2"));

            var expRes = CommandProcessor.Execute(state, new ExecuteBossPlayerActionCommand
            {
                ActorId = state.Characters[0].Id, // Bard ExposeBetrayal
                ActionType = BossPlayerActionType.ExposeBetrayal,
                AllowAssistWindow = false
            }, rng, campaign);
            Assert.That(expRes.Events, Contains.Item("BARD_DIPLOMACY_BONUS:2"));
        }

        // ======================== 6. JSON SERIALIZATION ROUND-TRIP ========================

        [Test]
        public void NewPartyAndClassCommands_RoundTripJsonSerializeAndDeserialize()
        {
            IGameCommand[] cmds =
            {
                new CreateCustomPartyCommand
                {
                    PlayMode = GamePlayMode.Hotseat,
                    CampaignMode = true,
                    Drafts = new List<CharacterDraft>
                    {
                        new CharacterDraft { Name = "Efsun", ClassType = CharacterClassType.Bard, PortraitId = "bard_01", PlayerLabel = "Oyuncu 1" },
                        new CharacterDraft { Name = "Karan", ClassType = CharacterClassType.Rogue, PortraitId = "rogue_02", PlayerLabel = "Oyuncu 2" }
                    }
                },
                new BardSootheClockCommand { ActorId = "hero_1_bard", DieId = "d1" },
                new RogueFlipDieCommand { ActorId = "hero_2_rogue", DieId = "d2" },
                new RogueSplitDieCommand { ActorId = "hero_2_rogue", DieId = "d3" }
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

        [Test]
        public void CreateCustomPartyCommand_PreservesTurkishCharactersInJson()
        {
            var cmd = new CreateCustomPartyCommand
            {
                PlayMode = GamePlayMode.Solo,
                Drafts = new List<CharacterDraft>
                {
                    new CharacterDraft { Name = "Gölge İğne Şövalye", ClassType = CharacterClassType.Rogue }
                }
            };
            string json = CommandSerializer.Serialize(cmd);
            var restored = (CreateCustomPartyCommand)CommandSerializer.Deserialize(json);
            Assert.That(restored.Drafts[0].Name, Is.EqualTo("Gölge İğne Şövalye"));
        }

        [Test]
        public void BardSootheClock_RejectsWhenClockIsZero()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Ayla", ClassType = CharacterClassType.Bard } }
            }, new FixedRandomProvider(4));
            state.ThreatClock.CurrentSegments = 0;

            var res = CommandProcessor.Execute(state, new BardSootheClockCommand
            {
                ActorId = state.Characters[0].Id,
                DieId = state.Characters[0].ForesightDice[0].Id
            });
            Assert.That(res.Success, Is.False);
        }

        [Test]
        public void RogueSplitDie_RejectsNonRogueActor()
        {
            var state = new PartyState();
            CommandProcessor.Execute(state, new CreateCustomPartyCommand
            {
                Drafts = new List<CharacterDraft> { new CharacterDraft { Name = "Demir", ClassType = CharacterClassType.Warrior } }
            }, new FixedRandomProvider(6));

            var res = CommandProcessor.Execute(state, new RogueSplitDieCommand
            {
                ActorId = state.Characters[0].Id,
                DieId = state.Characters[0].ForesightDice[0].Id
            });
            Assert.That(res.Success, Is.False);
        }
    }
}
