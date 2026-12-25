using System;
using System.Collections.Generic;
using Zindan.Core.Combat;

namespace Zindan.Core
{
    public sealed class CommandExecutionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> Events { get; } = new List<string>();
        public VoteResolutionResult VoteResult { get; set; }
        public DamageResolution DamageResult { get; set; }
    }

    /// <summary>
    /// Deterministic single entry point executing every IGameCommand against PartyState.
    /// Ready for Solo, Hotseat, and future Online Co-op replication.
    /// </summary>
    public static class CommandProcessor
    {
        public static CommandExecutionResult Execute(
            PartyState state,
            IGameCommand command,
            IRandomProvider rng = null,
            GoldenSliceScenarioData scenario = null)
        {
            var res = new CommandExecutionResult();
            if (state == null || command == null)
            {
                res.Message = "Geçersiz durum veya komut.";
                return res;
            }

            rng = rng ?? new SystemRandomProvider();

            switch (command)
            {
                case SetStanceCommand cmd:
                    return HandleSetStance(state, cmd, res);

                case KaelBoostDieCommand cmd:
                    return WrapForesight(state, ForesightPool.KaelBoostDie(state.GetCharacter(cmd.ActorId), cmd.DieId, cmd.Boost), res);

                case KaelGuardAllyCommand cmd:
                    return WrapForesight(state, ForesightPool.KaelGuardAlly(state.GetCharacter(cmd.ActorId), state.GetCharacter(cmd.AllyId)), res);

                case MiraMergeDiceCommand cmd:
                    return WrapForesight(state, ForesightPool.MiraMergeDice(state, state.GetCharacter(cmd.ActorId), cmd.FirstDieId, cmd.SecondDieId, res.Events), res);

                case MiraOverloadDieCommand cmd:
                    return WrapForesight(state, ForesightPool.MiraOverloadDie(state, state.GetCharacter(cmd.ActorId), cmd.DieId, res.Events), res);

                case UnlockDieCommand cmd:
                    return WrapForesight(state, ForesightPool.UnlockDieWithHp(state.GetCharacter(cmd.ActorId), cmd.DieId), res);

                case VexCleanseDieCommand cmd:
                    return WrapForesight(state, ForesightPool.VexCleansePoisonedDie(state.GetCharacter(cmd.ActorId), state.GetCharacter(cmd.TargetCharacterId), cmd.DieId, res.Events), res);

                case VexReviveAllyCommand cmd:
                    return WrapForesight(state, ForesightPool.VexReviveDownedAlly(state.GetCharacter(cmd.ActorId), state.GetCharacter(cmd.TargetCharacterId)), res);

                case SelectCampActionCommand cmd:
                    res.Success = CampInterludeSystem.SelectAction(state, cmd.Action, cmd.FocusTargetCharacterId, rng, res.Events, out string campMsg);
                    res.Message = campMsg;
                    if (res.Success) AppendLog(state, campMsg);
                    return res;

                case AdvanceToNextChapterCommand _:
                    if (state.ActiveCamp == null)
                    {
                        res.Message = "Geçiş yapılacak aktif kamp molası yok.";
                        return res;
                    }
                    string nextFromCamp = CampInterludeSystem.AdvanceFromCamp(state, scenario, rng, res.Events);
                    if (scenario != null && !string.IsNullOrEmpty(nextFromCamp))
                        TransitionToScene(state, nextFromCamp, scenario, rng, res.Events);
                    res.Success = true;
                    res.Message = $"Bölüm {state.CurrentChapter} başladı.";
                    AppendLog(state, res.Message);
                    return res;

                case StartBossEncounterCommand cmd:
                    var startedBoss = BossEncounterEngine.StartEncounter(state, cmd.BossId, cmd.OpeningTactic, rng, res.Events);
                    res.Success = startedBoss != null;
                    res.Message = startedBoss != null ? $"{startedBoss.DisplayName} savaşı başladı!" : "Boss başlatılamadı.";
                    AppendLog(state, res.Message);
                    return res;

                case ExecuteBossPlayerActionCommand cmd:
                    var bossOutcome = BossEncounterEngine.BeginPlayerAction(
                        state, cmd.ActorId, cmd.ActionType, cmd.StanceOverride, cmd.SelfForesightDieId,
                        cmd.TargetAllyId, cmd.AllowAssistWindow, rng, scenario, res.Events);
                    res.Success = bossOutcome.Success;
                    res.Message = bossOutcome.Message;
                    if (!string.IsNullOrEmpty(bossOutcome.Message)) AppendLog(state, bossOutcome.Message);
                    return res;

                case ResolveBossTurnCommand _:
                    if (state.ActiveBoss == null || state.ActiveBoss.IsResolved)
                    {
                        res.Message = "Aktif boss bulunamadı.";
                        return res;
                    }
                    BossEncounterEngine.ResolveBossRound(state, rng, scenario, res.Events);
                    res.Success = true;
                    res.Message = state.ActiveBoss != null
                        ? $"Boss hamlesini tamamladı — Tur {state.ActiveBoss.RoundNumber}!"
                        : $"Boss karşılaşması sonuçlandı ({state.EndingId})!";
                    AppendLog(state, res.Message);
                    return res;

                case TriggerEndingCommand cmd:
                    state.ActiveCamp = null;
                    state.ActiveBoss = null;
                    state.EndingId = cmd.EndingId ?? string.Empty;
                    string endingSceneId = $"ending_{state.EndingId}";
                    if (scenario?.GetScene(endingSceneId) != null)
                        state.CurrentSceneId = endingSceneId;
                    res.Success = !string.IsNullOrEmpty(state.EndingId);
                    res.Message = $"Final tetiklendi: {state.EndingId}.";
                    res.Events.Add($"ENDING_REACHED:{state.EndingId}");
                    AppendLog(state, res.Message);
                    return res;

                case CreateCustomPartyCommand cmd:
                    return HandleCreateCustomParty(state, cmd, rng, res);

                case BardSootheClockCommand cmd:
                    return WrapForesight(state, ForesightPool.BardSootheClock(state, state.GetCharacter(cmd.ActorId), cmd.DieId, res.Events), res);

                case RogueFlipDieCommand cmd:
                    return WrapForesight(state, ForesightPool.RogueFlipDie(state.GetCharacter(cmd.ActorId), cmd.DieId, res.Events), res);

                case RogueSplitDieCommand cmd:
                    return WrapForesight(state, ForesightPool.RogueSplitDie(state.GetCharacter(cmd.ActorId), cmd.DieId, res.Events), res);

                case CastVoteCommand cmd:
                    res.Success = PartyVotingSystem.CastVote(state, cmd.ActorId, cmd.OptionId);
                    res.Message = res.Success ? $"{cmd.ActorId} oyunu verdi: {cmd.OptionId}." : "Oy kaydedilemedi.";
                    return res;

                case ResolveVoteCommand _:
                    return HandleResolveVote(state, rng, scenario, res);

                case ExecuteD20CheckCommand cmd:
                    return HandleExecuteD20Check(state, cmd, rng, scenario, res);

                case AssistRollCommand cmd:
                    return WrapForesight(state, ForesightPool.ApplyAllyAssist(state, state.GetCharacter(cmd.ActorId), cmd.DieId, res.Events), res);

                case FinalizePendingRollCommand _:
                    return HandleFinalizePendingRoll(state, rng, scenario, res);

                case TriggerEnemyCounterCommand _:
                    return HandleEnemyCounter(state, rng, res);

                case ApplyDamageCommand cmd:
                    var dmg = ScarManager.ApplyDamage(state, state.GetCharacter(cmd.ActorId), cmd.Damage, res.Events);
                    res.DamageResult = dmg;
                    res.Success = true;
                    res.Message = dmg.TriggeredScar
                        ? $"{dmg.ActualTargetId} 0 HP'ye düştü ve Kalıcı İz aldı ({dmg.AwardedScarId})!"
                        : $"{dmg.ActualTargetId} {dmg.DamageDealt} hasar aldı.";
                    AppendLog(state, res.Message);
                    return res;

                default:
                    res.Message = $"Desteklenmeyen komut: {command.CommandType}";
                    return res;
            }
        }

        private static CommandExecutionResult HandleSetStance(PartyState state, SetStanceCommand cmd, CommandExecutionResult res)
        {
            var c = state.GetCharacter(cmd.ActorId);
            if (c == null)
            {
                res.Message = "Karakter bulunamadı.";
                return res;
            }
            c.Stance = cmd.Stance;
            res.Success = true;
            res.Message = $"{c.Name} duruşunu değiştirdi: {cmd.Stance}.";
            res.Events.Add($"STANCE_CHANGED:{c.Id}:{cmd.Stance}");
            return res;
        }

        private static CommandExecutionResult HandleResolveVote(
            PartyState state, IRandomProvider rng, GoldenSliceScenarioData scenario, CommandExecutionResult res)
        {
            var vote = PartyVotingSystem.ResolveVote(state, rng, res.Events);
            res.VoteResult = vote;
            res.Success = vote.Resolved;
            res.Message = vote.Summary;
            AppendLog(state, vote.Summary);

            if (vote.Resolved && scenario != null)
            {
                var scene = scenario.GetScene(state.CurrentSceneId);
                var chosen = scene?.GetChoice(vote.WinningOptionId);
                if (chosen != null)
                {
                    if (!string.IsNullOrEmpty(chosen.GrantFlag))
                        CampaignConsequenceEngine.GrantFlagOrClue(state, chosen.GrantFlag);
                    if (chosen.WorldClockDelta != 0)
                        CampaignConsequenceEngine.AdvanceWorldClock(state, chosen.WorldClockDelta, res.Events, scenario);
                    state.Stats.VoteHistory.Add($"{scene.Title}: {chosen.Label}");

                    bool campaignActive = state.CampaignMode || (scenario != null && scenario.IsFullCampaign);
                    if (campaignActive && !string.IsNullOrEmpty(chosen.StartBossId))
                    {
                        BossEncounterEngine.StartEncounter(state, chosen.StartBossId, chosen.Id, rng, res.Events);
                        if (!string.IsNullOrEmpty(chosen.NextSceneId))
                            TransitionToScene(state, chosen.NextSceneId, scenario, rng, res.Events);
                    }
                    else if (!string.IsNullOrEmpty(chosen.NextSceneId))
                    {
                        TransitionToScene(state, chosen.NextSceneId, scenario, rng, res.Events);
                    }
                }
            }

            state.Votes.Clear();
            return res;
        }

        private static CommandExecutionResult HandleCreateCustomParty(
            PartyState state, CreateCustomPartyCommand cmd, IRandomProvider rng, CommandExecutionResult res)
        {
            if (cmd.Drafts == null || cmd.Drafts.Count < ClassDefinitionCatalog.MinPartySize || cmd.Drafts.Count > ClassDefinitionCatalog.MaxPartySize)
            {
                res.Success = false;
                res.Message = "Parti üye sayısı 1 ile 5 arasında olmalıdır.";
                return res;
            }

            state.PlayMode = cmd.PlayMode;
            state.CampaignMode = cmd.CampaignMode;
            state.IsCustomParty = true;
            state.CurrentChapter = 1;
            state.CurrentSceneId = "act1_spotlight";
            state.CurrentRegionId = "tavern";
            state.ActiveCharacterIndex = 0;
            state.TurnCounter = 1;
            state.EndingId = string.Empty;
            state.PartyInfoBonus = 0;
            state.CampTacticalBonus = 0;
            state.ActiveCamp = null;
            state.ActiveBoss = null;
            state.PendingRoll = null;
            state.Votes.Clear();
            state.Flags.Clear();
            state.Clues.Clear();
            state.EventLog.Clear();
            state.Stats = new PartyStats();
            state.ThreatClock = new ClockState
            {
                Id = ClockManager.SuspicionRaidClockId,
                Name = "Şüphe ve Baskın",
                TotalSegments = 4,
                CurrentSegments = 0,
                OnCompleteEventId = ClockManager.TavernRaidEventId
            };
            state.WorldClock = new ClockState
            {
                Id = CampaignConsequenceEngine.WorldClockId,
                Name = "Ejderha'nın Uyanışı",
                TotalSegments = 8,
                CurrentSegments = 0,
                OnCompleteEventId = CampaignConsequenceEngine.AgeOfAshEventId
            };

            state.Characters.Clear();
            var usedNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            bool isSoloSingle = cmd.Drafts.Count == 1;

            for (int i = 0; i < cmd.Drafts.Count; i++)
            {
                var draft = cmd.Drafts[i] ?? new CharacterDraft();
                var def = ClassDefinitionCatalog.Get(draft.ClassType);
                string rawName = string.IsNullOrWhiteSpace(draft.Name)
                    ? ClassDefinitionCatalog.GetDefaultName(draft.ClassType, i)
                    : draft.Name.Trim();

                string finalName = rawName;
                if (usedNames.TryGetValue(rawName, out int count))
                {
                    count++;
                    usedNames[rawName] = count;
                    finalName = $"{rawName} {count}";
                }
                else
                {
                    usedNames[rawName] = 1;
                }

                int hp = def.BaseHp + (isSoloSingle ? ClassDefinitionCatalog.SoloBonusHp : 0);
                string portraitId = !string.IsNullOrWhiteSpace(draft.PortraitId)
                    ? draft.PortraitId.Trim()
                    : ClassDefinitionCatalog.GetDefaultPortraitId(draft.ClassType, i);
                string playerLabel = !string.IsNullOrWhiteSpace(draft.PlayerLabel)
                    ? draft.PlayerLabel.Trim()
                    : cmd.PlayMode == GamePlayMode.Hotseat ? $"Oyuncu {i + 1}" : "Solo";

                state.Characters.Add(new CharacterState
                {
                    Id = $"hero_{i + 1}_{def.ClassType.ToString().ToLowerInvariant()}",
                    Name = finalName,
                    Title = def.DisplayName,
                    Role = def.Role,
                    PortraitId = portraitId,
                    PlayerLabel = playerLabel,
                    Hp = hp,
                    MaxHp = hp,
                    BaseModifier = def.BaseModifier
                });
            }

            ForesightPool.RefreshAllCharacters(state, rng);
            res.Success = true;
            res.Events.Add($"CUSTOM_PARTY_CREATED:{state.Characters.Count}");
            res.Message = $"{state.Characters.Count} kişilik özel parti hazırlandı: {string.Join(", ", state.Characters.ConvertAll(c => c.Name))}.";
            AppendLog(state, res.Message);
            return res;
        }

        private static CommandExecutionResult HandleExecuteD20Check(
            PartyState state,
            ExecuteD20CheckCommand cmd,
            IRandomProvider rng,
            GoldenSliceScenarioData scenario,
            CommandExecutionResult res)
        {
            var scene = scenario?.GetScene(state.CurrentSceneId);
            var choice = scene?.GetChoice(cmd.ChoiceId);
            var actor = PartyRoleResolver.ResolveActorForChoice(state, choice, cmd.ActorId, out bool exactRoleMatch);
            if (actor == null || actor.IsPermanentlyOut)
            {
                res.Message = "Aktif karakter hamle yapamaz.";
                return res;
            }

            // Narrative auto-advance (DC 0, e.g., transition bridge or final escape)
            if (choice != null && choice.Dc <= 0)
            {
                if (!string.IsNullOrEmpty(choice.GrantFlag))
                    CampaignConsequenceEngine.GrantFlagOrClue(state, choice.GrantFlag);
                if (choice.WorldClockDelta != 0)
                    CampaignConsequenceEngine.AdvanceWorldClock(state, choice.WorldClockDelta, res.Events, scenario);
                res.Success = true;
                res.Message = PartyRoleResolver.FormatTextForParty(state, choice.SuccessLog, actor);
                AppendLog(state, res.Message);

                bool campaignActive = state.CampaignMode || (scenario != null && scenario.IsFullCampaign);
                if (campaignActive && !string.IsNullOrEmpty(choice.StartBossId))
                {
                    BossEncounterEngine.StartEncounter(state, choice.StartBossId, choice.Id, rng, res.Events);
                    TransitionToScene(state, choice.NextSceneId, scenario, rng, res.Events);
                }
                else if (campaignActive && choice.TriggerCampToChapter > 0)
                {
                    int fromCh = Math.Max(1, state.CurrentChapter);
                    CampInterludeSystem.BeginCamp(state, fromCh, choice.TriggerCampToChapter, choice.NextSceneId, res.Events);
                }
                else
                {
                    TransitionToScene(state, choice.NextSceneId, scenario, rng, res.Events);
                }
                return res;
            }

            int selfBonus = 0;
            if (!string.IsNullOrEmpty(cmd.SelfForesightDieId))
            {
                var spend = ForesightPool.ConsumeDie(state, actor, cmd.SelfForesightDieId, res.Events);
                if (spend.Success) selfBonus = spend.EffectiveBonus;
            }

            int flagBonus = (choice != null && !string.IsNullOrEmpty(choice.BonusFlag) && CampaignConsequenceEngine.HasFlag(state, choice.BonusFlag))
                ? choice.BonusFlagModifier
                : 0;
            int scarBonus = 0;
            if (choice != null && !string.IsNullOrEmpty(choice.BonusScarId) && choice.BonusScarModifier != 0)
            {
                bool partyHasScar = false;
                foreach (var ch in state.Characters)
                {
                    if (ch.Scars != null && ch.Scars.Contains(choice.BonusScarId))
                    {
                        partyHasScar = true;
                        break;
                    }
                }
                if (partyHasScar)
                {
                    scarBonus = choice.BonusScarModifier;
                    res.Events.Add($"SCAR_SYNERGY_BONUS:{choice.BonusScarId}:{scarBonus}");
                }
            }
            int roleSpecialBonus = PartyRoleResolver.GetBardOrRogueChoiceBonus(state, actor, choice, res.Events);
            int campBonus = state.CampTacticalBonus;
            state.CampTacticalBonus = 0;
            int modifier = D20Engine.GetCharacterCheckModifier(
                actor,
                choice != null && choice.IsScoutOrLieCheck,
                state.PartyInfoBonus,
                flagBonus + scarBonus + roleSpecialBonus + campBonus);

            int baseDc = choice != null ? choice.Dc : D20Engine.StandardFullThreshold;
            int fullThreshold = D20Engine.ComputeEffectiveFullThreshold(baseDc, actor.Stance);
            int rawRoll = rng.RollDie(20);

            // Consume one-turn FocusBonus (+1 Odak) after applying
            actor.FocusBonus = 0;

            var pending = new PendingRollState
            {
                RollId = $"roll_t{state.TurnCounter}_{actor.Id}",
                ActorId = actor.Id,
                ChoiceId = cmd.ChoiceId ?? string.Empty,
                Label = choice != null ? PartyRoleResolver.FormatTextForParty(state, choice.Label, actor) : "Kritik Zar",
                RawRoll = rawRoll,
                BaseModifier = modifier,
                SelfForesightBonus = selfBonus,
                AssistBonus = 0,
                FullThreshold = fullThreshold,
                Stance = actor.Stance,
                IsClutch = choice != null && choice.IsClutchCheck,
                AssistWindowOpen = false,
                Resolved = false
            };

            state.PendingRoll = pending;
            if (state.IsCustomParty && !exactRoleMatch)
            {
                res.Events.Add($"FALLBACK_ROLE_ATTEMPT:{actor.Id}");
            }

            bool needsRescue = pending.CurrentTier != D20OutcomeTier.Full;
            bool hasStandingHelper = HasAvailableAssistAlly(state, actor.Id);

            if (cmd.AllowAssistWindow && needsRescue && hasStandingHelper)
            {
                pending.AssistWindowOpen = true;
                res.Success = true;
                res.Message = $"{actor.Name} 1d20 attı: {pending.RawRoll} + {modifier + selfBonus} = {pending.Total} ({pending.CurrentTier}). 4 saniyelik Assist penceresi açıldı!";
                res.Events.Add("ASSIST_WINDOW_OPENED");
                return res;
            }

            return HandleFinalizePendingRoll(state, rng, scenario, res);
        }

        private static CommandExecutionResult HandleFinalizePendingRoll(
            PartyState state, IRandomProvider rng, GoldenSliceScenarioData scenario, CommandExecutionResult res)
        {
            var pending = state.PendingRoll;
            if (pending == null || pending.Resolved)
            {
                res.Message = "Sonuçlandırılacak açık bir zar yok.";
                return res;
            }

            if (state.ActiveBoss != null && state.ActiveBoss.PendingAction != null)
            {
                res.Message = BossEncounterEngine.FinalizePlayerAction(state, scenario, res.Events);
                res.Success = true;
                AppendLog(state, res.Message);
                return res;
            }

            pending.AssistWindowOpen = false;
            pending.Resolved = true;

            var actor = state.GetCharacter(pending.ActorId);
            var tier = pending.CurrentTier;
            var stanceRules = D20Engine.GetStanceRules(pending.Stance);

            if (pending.RawRoll == 20) state.Stats.Nat20Count++;
            if (pending.RawRoll == 1) state.Stats.Nat1Count++;
            if (tier == D20OutcomeTier.Full) state.Stats.FullSuccesses++;
            else if (tier == D20OutcomeTier.Partial) state.Stats.PartialSuccesses++;
            else state.Stats.Failures++;

            var scene = scenario?.GetScene(state.CurrentSceneId);
            var choice = scene?.GetChoice(pending.ChoiceId);

            bool campaignActive = state.CampaignMode || (scenario != null && scenario.IsFullCampaign);
            int prevClockTriggered = state.ThreatClock != null ? state.ThreatClock.TriggeredCount : 0;

            bool exactRoleMatch = true;
            if (state.IsCustomParty && choice != null)
            {
                PartyRoleResolver.ResolveActorForChoice(state, choice, actor?.Id, out exactRoleMatch);
            }
            bool allowFreeBonus = !state.IsCustomParty || exactRoleMatch;

            if (tier == D20OutcomeTier.Full)
            {
                res.Events.Add("ROLL_FULL_SUCCESS");
                if (choice != null)
                {
                    if (!string.IsNullOrEmpty(choice.GrantFlag))
                        CampaignConsequenceEngine.GrantFlagOrClue(state, choice.GrantFlag);
                    if (allowFreeBonus && choice.GrantPartyBonus > 0)
                        state.PartyInfoBonus += choice.GrantPartyBonus;
                    if (choice.WorldClockDelta != 0)
                        CampaignConsequenceEngine.AdvanceWorldClock(state, choice.WorldClockDelta, res.Events, scenario);
                    ApplyChoiceSupportEffects(state, choice, res.Events);
                    res.Message = !string.IsNullOrEmpty(choice.SuccessLog)
                        ? PartyRoleResolver.FormatTextForParty(state, choice.SuccessLog, actor)
                        : $"Tam Başarı ({pending.Total})!";
                }
                else
                {
                    res.Message = $"Tam Başarı ({pending.Total})!";
                }
            }
            else if (tier == D20OutcomeTier.Partial)
            {
                res.Events.Add("ROLL_PARTIAL_SUCCESS");
                if (choice != null)
                {
                    if (!string.IsNullOrEmpty(choice.GrantFlag))
                        CampaignConsequenceEngine.GrantFlagOrClue(state, choice.GrantFlag);
                    if (allowFreeBonus && choice.GrantPartyBonus > 0)
                        state.PartyInfoBonus += choice.GrantPartyBonus;
                    ApplyChoiceSupportEffects(state, choice, res.Events);
                }

                if (!stanceRules.PreventsClockOnPartial)
                {
                    ClockManager.AdvanceThreatClock(state, 1, res.Events);
                }
                else
                {
                    // Defensive stance trades clock tick for minor strain
                    ScarManager.ApplyDamage(state, actor, 2, res.Events);
                }

                res.Message = $"Bedelli Başarı ({pending.Total}): Aksiyon gerçekleşti ancak bedel ödendi!";
            }
            else
            {
                res.Events.Add("ROLL_FAILURE");
                ClockManager.AdvanceThreatClock(state, 2, res.Events);
                int baseFailDmg = pending.IsClutch ? 28 : 6;
                int finalDmg = D20Engine.CalculateIncomingDamage(baseFailDmg, pending.Stance, D20OutcomeTier.Fail);
                res.DamageResult = ScarManager.ApplyDamage(state, actor, finalDmg, res.Events);
                res.Message = choice != null && !string.IsNullOrEmpty(choice.FailLog)
                    ? PartyRoleResolver.FormatTextForParty(state, choice.FailLog, actor)
                    : $"Başarısızlık ({pending.Total})! Tehdit +2 ve {finalDmg} hasar!";
            }

            if (campaignActive && state.ThreatClock != null && state.ThreatClock.TriggeredCount > prevClockTriggered)
            {
                CampaignConsequenceEngine.AdvanceWorldClock(state, 1, res.Events, scenario);
            }

            AppendLog(state, res.Message);

            // Scene progression
            if (choice != null && scenario != null && state.EndingId != CampaignConsequenceEngine.AgeOfAshEndingId)
            {
                bool succeeded = tier == D20OutcomeTier.Full || (tier == D20OutcomeTier.Partial && !pending.IsClutch)
                    || (tier == D20OutcomeTier.Partial && state.ThreatClock.CurrentSegments < state.ThreatClock.TotalSegments);
                string nextId = succeeded ? choice.NextSceneId : choice.FailNextSceneId;
                if (!string.IsNullOrEmpty(nextId))
                {
                    TransitionToScene(state, nextId, scenario, rng, res.Events);
                }
            }

            ForesightPool.AdvanceTurnAndCheckRefresh(state, rng, res.Events);
            if (state.Characters.Count > 0)
                state.ActiveCharacterIndex = (state.ActiveCharacterIndex + 1) % state.Characters.Count;

            res.Success = true;
            return res;
        }

        private static CommandExecutionResult HandleEnemyCounter(PartyState state, IRandomProvider rng, CommandExecutionResult res)
        {
            var (lo, ld, po, pd) = ForesightPool.ApplySpellhunterCounter(state, rng);
            res.Success = !string.IsNullOrEmpty(ld) || !string.IsNullOrEmpty(pd);
            if (!string.IsNullOrEmpty(ld)) res.Events.Add($"ENEMY_LOCKED_DIE:{lo}:{ld}");
            if (!string.IsNullOrEmpty(pd)) res.Events.Add($"ENEMY_POISONED_DIE:{po}:{pd}");
            res.Message = "Büyü-Avcısı laneti indi: en yüksek Öngörü Zarı kilitlendi ve bir zar zehirlendi!";
            AppendLog(state, res.Message);
            return res;
        }

        private static void ApplyChoiceSupportEffects(PartyState state, GoldenSliceChoiceData choice, List<string> events)
        {
            if (state == null || choice == null) return;

            if (choice.HealPartyAmount > 0)
            {
                foreach (var c in state.Characters)
                {
                    if (c.IsPermanentlyOut) continue;
                    c.Hp = Math.Min(c.MaxHp, c.Hp + choice.HealPartyAmount);
                    if (c.Hp > 0 && c.IsDowned)
                    {
                        c.IsDowned = false;
                        c.DownedTurnsRemaining = 0;
                    }
                }
                events?.Add($"PARTY_HEALED:{choice.HealPartyAmount}");
            }

            if (choice.CleansePartyPoison)
            {
                foreach (var c in state.Characters)
                {
                    foreach (var d in c.ForesightDice)
                    {
                        if (!d.Used && d.Status == ForesightDieStatus.Poisoned)
                            d.Status = ForesightDieStatus.Normal;
                    }
                }
                events?.Add("PARTY_POISON_CLEANSED");
            }

            if (choice.GuardMostWounded)
            {
                CharacterState kael = null;
                foreach (var c in state.Characters)
                {
                    if (c.Role == HeroRole.Warrior && !c.IsDowned && !c.IsPermanentlyOut)
                    {
                        kael = c;
                        break;
                    }
                }

                if (kael != null)
                {
                    CharacterState target = null;
                    double lowestRatio = double.MaxValue;
                    foreach (var c in state.Characters)
                    {
                        if (c.Id == kael.Id || c.IsPermanentlyOut) continue;
                        double ratio = (double)c.Hp / Math.Max(1, c.MaxHp);
                        if (target == null || ratio < lowestRatio || (Math.Abs(ratio - lowestRatio) < 0.0001 && c.Hp < target.Hp))
                        {
                            target = c;
                            lowestRatio = ratio;
                        }
                    }

                    if (target != null)
                    {
                        kael.GuardingAllyId = target.Id;
                        events?.Add($"KAEL_AUTO_GUARD:{target.Id}");
                    }
                }
            }
        }

        private static void TransitionToScene(
            PartyState state,
            string nextSceneId,
            GoldenSliceScenarioData scenario,
            IRandomProvider rng,
            List<string> events)
        {
            string resolvedId = CampaignConsequenceEngine.ResolveDynamicSceneId(state, nextSceneId, scenario);
            var next = scenario.GetScene(resolvedId);
            if (next == null) return;

            state.CurrentSceneId = next.Id;
            events.Add($"SCENE_CHANGED:{next.Id}");

            if (next.ChapterNumber > 0)
                state.CurrentChapter = next.ChapterNumber;

            if (!string.IsNullOrEmpty(next.RegionId) && state.CurrentRegionId != next.RegionId)
            {
                state.CurrentRegionId = next.RegionId;
                events.Add($"REGION_CHANGED:{next.RegionId}");
            }

            if (next.WorldClockDelta != 0)
            {
                CampaignConsequenceEngine.AdvanceWorldClock(state, next.WorldClockDelta, events, scenario);
            }

            if (!string.IsNullOrEmpty(next.ResetThreatClockName) && state.ThreatClock != null)
            {
                state.ThreatClock.CurrentSegments = 0;
                state.ThreatClock.TriggeredCount = 0;
                state.ThreatClock.Name = next.ResetThreatClockName;
                events.Add($"CLOCK_RESET:{next.ResetThreatClockName}");
            }

            if (next.ThreatClockFloor > 0)
                ClockManager.EnsureClockFloor(state, next.ThreatClockFloor, events);

            if (next.EnemyCounterTactic == "LOCK_AND_POISON")
            {
                var (lo, ld, po, pd) = ForesightPool.ApplySpellhunterCounter(state, rng);
                if (!string.IsNullOrEmpty(ld)) events.Add($"ENEMY_LOCKED_DIE:{lo}:{ld}");
                if (!string.IsNullOrEmpty(pd)) events.Add($"ENEMY_POISONED_DIE:{po}:{pd}");
                if (state.CampaignMode || scenario.IsFullCampaign)
                    CampaignConsequenceEngine.ApplyWorldClockCounterPressure(state, rng, events);
            }

            if (next.SceneType == "Ending" && !string.IsNullOrEmpty(next.EndingId))
            {
                state.EndingId = next.EndingId;
                events.Add($"ENDING_REACHED:{next.EndingId}");
            }
        }

        private static bool HasAvailableAssistAlly(PartyState state, string actorId)
        {
            bool isSolo = state.Characters.Count == 1;
            foreach (var c in state.Characters)
            {
                if ((!isSolo && c.Id == actorId) || c.IsDowned || c.IsPermanentlyOut) continue;
                foreach (var d in c.ForesightDice)
                {
                    if (!d.Used && d.Status != ForesightDieStatus.Locked) return true;
                }
            }
            return false;
        }

        private static CommandExecutionResult WrapForesight(PartyState state, ForesightActionResult action, CommandExecutionResult res)
        {
            res.Success = action.Success;
            res.Message = action.Message;
            if (action.Success) AppendLog(state, action.Message);
            return res;
        }

        private static void AppendLog(PartyState state, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            state.EventLog.Add(message);
            if (state.EventLog.Count > 30) state.EventLog.RemoveAt(0);
        }
    }
}
