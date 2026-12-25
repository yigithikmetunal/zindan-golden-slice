using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Zindan.Core.Combat
{
    public enum BossIntentType
    {
        HeavyStrike,
        AshStormPoison,
        SealCrackLock,
        FlameWave,
        AmbushTrap,
        AwakeningRoar
    }

    public enum BossPlayerActionType
    {
        Strike,
        SolveRune,
        SetTrap,
        BindSeal,
        ExposeBetrayal,
        SupportGuard,
        SupportCleanseAndHeal,
        KaelSacrificeStrike
    }

    [Serializable]
    public sealed class BossIntent
    {
        [JsonProperty("intentType")] public BossIntentType IntentType { get; set; }
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("description")] public string Description { get; set; } = string.Empty;
        [JsonProperty("baseDamage")] public int BaseDamage { get; set; }
        [JsonProperty("isDisrupted")] public bool IsDisrupted { get; set; }
    }

    [Serializable]
    public sealed class BossPhase
    {
        [JsonProperty("index")] public int Index { get; set; }
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("hpThresholdRatio")] public float HpThresholdRatio { get; set; } = 1.0f;
        [JsonProperty("armorDc")] public int ArmorDc { get; set; } = 15;
        [JsonProperty("revelationText")] public string RevelationText { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class PendingBossActionContext
    {
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("actionType")] public BossPlayerActionType ActionType { get; set; }
        [JsonProperty("selfForesightBonus")] public int SelfForesightBonus { get; set; }
        [JsonProperty("targetAllyId")] public string TargetAllyId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class BossState
    {
        [JsonProperty("bossId")] public string BossId { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("openingTactic")] public string OpeningTactic { get; set; } = string.Empty;
        [JsonProperty("currentHp")] public int CurrentHp { get; set; }
        [JsonProperty("maxHp")] public int MaxHp { get; set; }
        [JsonProperty("shieldHp")] public int ShieldHp { get; set; }
        [JsonProperty("armorDcOffset")] public int ArmorDcOffset { get; set; }
        [JsonProperty("currentPhaseIndex")] public int CurrentPhaseIndex { get; set; }
        [JsonProperty("roundNumber")] public int RoundNumber { get; set; } = 1;
        [JsonProperty("maxRounds")] public int MaxRounds { get; set; }
        [JsonProperty("sealProgress")] public int SealProgress { get; set; }
        [JsonProperty("sealGoal")] public int SealGoal { get; set; } = 3;
        [JsonProperty("exposeProgress")] public int ExposeProgress { get; set; }
        [JsonProperty("exposeGoal")] public int ExposeGoal { get; set; } = 3;
        [JsonProperty("unlockSilentSealRoute")] public bool UnlockSilentSealRoute { get; set; }
        [JsonProperty("unlockBrokenCrownRoute")] public bool UnlockBrokenCrownRoute { get; set; }
        [JsonProperty("kaelSacrificeAvailable")] public bool KaelSacrificeAvailable { get; set; }
        [JsonProperty("isResolved")] public bool IsResolved { get; set; }
        [JsonProperty("resolvedEndingId")] public string ResolvedEndingId { get; set; } = string.Empty;
        [JsonProperty("resolvedSceneId")] public string ResolvedSceneId { get; set; } = string.Empty;
        [JsonProperty("phases")] public List<BossPhase> Phases { get; set; } = new List<BossPhase>();
        [JsonProperty("nextIntent")] public BossIntent NextIntent { get; set; }
        [JsonProperty("actedHeroIdsThisRound")] public List<string> ActedHeroIdsThisRound { get; set; } = new List<string>();
        [JsonProperty("pendingAction")] public PendingBossActionContext PendingAction { get; set; }
        [JsonProperty("lastBossMessage")] public string LastBossMessage { get; set; } = string.Empty;
        [JsonProperty("allyBonusFirstRound")] public int AllyBonusFirstRound { get; set; }

        [JsonIgnore]
        public BossPhase CurrentPhase =>
            Phases != null && Phases.Count > 0
                ? Phases[Math.Max(0, Math.Min(Phases.Count - 1, CurrentPhaseIndex))]
                : new BossPhase { Index = 0, Title = "Faz 1", ArmorDc = 15 };
    }

    public sealed class BossActionOutcome
    {
        public bool Success { get; set; }
        public bool OpenedAssistWindow { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Multi-turn Boss Encounter Engine powering both Chapter 4 (Sör Cassian Bridge Duel, 2-3 turns)
    /// and Chapter 5 (Külkanat Vaelgor Grand Finale, 3 phases with alternate Seal & Broken Crown routes).
    /// Integrates seamlessly with Stances, ForesightPool, 4-second Assist windows, ScarManager, and WorldClock.
    /// </summary>
    public static class BossEncounterEngine
    {
        public const string CassianBossId = "boss_cassian";
        public const string VaelgorBossId = "boss_vaelgor";

        public static BossState StartEncounter(
            PartyState state,
            string bossId,
            string openingTactic,
            IRandomProvider rng,
            List<string> events)
        {
            if (state == null) return null;
            rng = rng ?? new SystemRandomProvider();

            int partyCount = Math.Max(1, state.Members.Count);
            BossState boss = bossId == CassianBossId
                ? CreateCassianBoss(state, openingTactic, partyCount, events)
                : CreateVaelgorBoss(state, openingTactic, partyCount, events);

            state.ActiveBoss = boss;
            state.PendingRoll = null;
            events?.Add($"BOSS_STARTED:{boss.BossId}");
            CheckDoranForewarningOnTelegraph(state, boss, events);
            return boss;
        }

        private static BossState CreateCassianBoss(
            PartyState state, string openingTactic, int partyCount, List<string> events)
        {
            int maxHp = DifficultyScaler.ScaleHp(32, partyCount);
            var boss = new BossState
            {
                BossId = CassianBossId,
                DisplayName = "Hain Sör Cassian",
                OpeningTactic = openingTactic ?? "vote_cassian_duel",
                MaxHp = maxHp,
                CurrentHp = maxHp,
                CurrentPhaseIndex = 0,
                RoundNumber = 1,
                MaxRounds = 3,
                SealGoal = 2,
                ExposeGoal = 2,
                UnlockSilentSealRoute = false,
                UnlockBrokenCrownRoute = true,
                Phases = new List<BossPhase>
                {
                    new BossPhase { Index = 0, Title = "Kanlı Köprü Pususu", HpThresholdRatio = 1.0f, ArmorDc = 15, RevelationText = "Sör Cassian ak pelerinini savurarak köprü parmaklıklarını indirdi!" },
                    new BossPhase { Index = 1, Title = "Kırık Güneş Yemini", HpThresholdRatio = 0.50f, ArmorDc = 16, RevelationText = "Cassian'ın gözleri öfkeyle parlıyor: 'Vaelgor bu şehri küle çevirmeden tacımı alacağım!'" }
                },
                NextIntent = new BossIntent
                {
                    IntentType = BossIntentType.AmbushTrap,
                    Title = "Pusu Kapanı",
                    Description = "Ağır kılıç darbesi ve 1 Öngörü Zarını kilitler.",
                    BaseDamage = DifficultyScaler.ScaleDamage(7, partyCount)
                }
            };

            string tactic = (openingTactic ?? string.Empty).ToLowerInvariant();
            if (tactic.Contains("duel") && CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3DragonsteelBlade))
            {
                boss.ArmorDcOffset = -2;
                boss.CurrentHp = Math.Max(1, boss.CurrentHp - DifficultyScaler.ScaleDamage(8, partyCount));
                boss.LastBossMessage = "Ejderha Çeliği ilk darbede Cassian'ın zırhını yardı (-8 HP, Zırh Eşiği -2)!";
                events?.Add("BOSS_OPENING_DRAGONSTEEL_BREAK");
            }
            else if (tactic.Contains("countertrap") && CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.ClueCassianBetrayal))
            {
                boss.NextIntent.IsDisrupted = true;
                boss.SealProgress = 1;
                boss.LastBossMessage = "Doran'ın kanıtı Cassian'ın ilk tuzağını bozdu (İlk niyet yarılandı, Kilit +1)!";
                events?.Add("BOSS_OPENING_TRAP_DISRUPTED");
            }
            else if (tactic.Contains("uprising"))
            {
                boss.SealProgress = 1;
                if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.ClueCouncilPact))
                {
                    boss.ExposeProgress = 1;
                    boss.AllyBonusFirstRound += 1;
                }
                boss.LastBossMessage = "Altın pencerelerden halkın uğultusu yükseldi (İsyan +1)!";
                events?.Add("BOSS_OPENING_UPRISING");
            }

            return boss;
        }

        private static BossState CreateVaelgorBoss(
            PartyState state, string openingTactic, int partyCount, List<string> events)
        {
            int maxHp = DifficultyScaler.ScaleHp(60, partyCount);
            var boss = new BossState
            {
                BossId = VaelgorBossId,
                DisplayName = "Külkanat Vaelgor",
                OpeningTactic = openingTactic ?? "assault",
                MaxHp = maxHp,
                CurrentHp = maxHp,
                ShieldHp = DifficultyScaler.ScaleHp(10, partyCount),
                CurrentPhaseIndex = 0,
                RoundNumber = 1,
                MaxRounds = 0,
                SealGoal = 3,
                ExposeGoal = 3,
                Phases = new List<BossPhase>
                {
                    new BossPhase
                    {
                        Index = 0,
                        Title = "Faz 1: Kül Fırtınası",
                        HpThresholdRatio = 1.0f,
                        ArmorDc = 15,
                        RevelationText = "Külkanat Vaelgor kanatlarını gerip kor kalkanını yükseltti!"
                    },
                    new BossPhase
                    {
                        Index = 1,
                        Title = "Faz 2: Kırık Mühürler",
                        HpThresholdRatio = 0.66f,
                        ArmorDc = 16,
                        RevelationText = "'Kendi başıma uyanmadım! Krallık–Konsey antlaşması ve Cüce kazmaları zincirimi bilerek çatlattı!'"
                    },
                    new BossPhase
                    {
                        Index = 2,
                        Title = "Faz 3: Ölüm Kalım Doruğu",
                        HpThresholdRatio = 0.33f,
                        ArmorDc = 16,
                        RevelationText = "Vaelgor son çırpınışıyla zindanı ateşe boğuyor — Ejderha'nın Uyanışı hızlandı!"
                    }
                },
                NextIntent = new BossIntent
                {
                    IntentType = BossIntentType.AshStormPoison,
                    Title = "Kül Fırtınası",
                    Description = "Zehirli kül savurur (2 Öngörü Zarını zehirler + hafif hasar).",
                    BaseDamage = DifficultyScaler.ScaleDamage(5, partyCount)
                }
            };

            // Act 13 cross-chapter ally payoffs
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch2VaelenAlly))
            {
                foreach (var c in state.Characters)
                {
                    foreach (var d in c.ForesightDice)
                    {
                        if (!d.Used && d.Status == ForesightDieStatus.Locked)
                        {
                            d.Status = ForesightDieStatus.Normal;
                            d.LockTurnsRemaining = 0;
                        }
                    }
                }
                boss.ShieldHp = Math.Max(0, boss.ShieldHp - 5);
                events?.Add("ALLY_PAYOFF_VAELEN");
            }

            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3SecretPassage))
            {
                boss.AllyBonusFirstRound += 2;
                events?.Add("ALLY_PAYOFF_SECRET_PASSAGE");
            }

            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3DragonsteelBlade))
            {
                boss.ArmorDcOffset = -2;
                events?.Add("ALLY_PAYOFF_DRAGONSTEEL");
            }

            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CityRebellion))
            {
                CampaignConsequenceEngine.AdvanceWorldClock(state, -1, events);
                events?.Add("ALLY_PAYOFF_CITY_REBELLION");
            }

            // If already carrying >= 2 clues on entry, note that Phase 2 will reveal alternate endings
            int clues = CampaignConsequenceEngine.CountMajorBetrayalClues(state);
            if (clues >= 2 && !CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch1SorenBetrayed))
            {
                boss.LastBossMessage = "Soren zayıf mühür halkasını gösterdi — Faz 2'de Sessiz Mühür ve Kırık Taç yolları açılacak!";
            }

            return boss;
        }

        public static BossActionOutcome BeginPlayerAction(
            PartyState state,
            string actorId,
            BossPlayerActionType actionType,
            CombatStance? stanceOverride,
            string selfForesightDieId,
            string targetAllyId,
            bool allowAssistWindow,
            IRandomProvider rng,
            GoldenSliceScenarioData scenario,
            List<string> events)
        {
            var outcome = new BossActionOutcome();
            var boss = state?.ActiveBoss;
            if (boss == null || boss.IsResolved)
            {
                outcome.Message = "Aktif bir boss karşılaşması yok.";
                return outcome;
            }

            var actor = state.GetCharacter(actorId) ?? state.ActiveCharacter;
            if (actor == null || actor.IsDowned || actor.IsPermanentlyOut)
            {
                outcome.Message = "Seçili kahraman şu an hamle yapamaz.";
                return outcome;
            }

            if (stanceOverride.HasValue)
            {
                actor.Stance = stanceOverride.Value;
                events?.Add($"STANCE_CHANGED:{actor.Id}:{actor.Stance}");
            }

            // Non-roll support actions
            if (actionType == BossPlayerActionType.SupportGuard)
            {
                var ally = state.GetCharacter(targetAllyId)
                    ?? state.Characters.FirstOrDefault(c => c.Id != actor.Id && !c.IsPermanentlyOut);
                if (ally == null)
                {
                    outcome.Message = "Korunacak müttefik bulunamadı.";
                    return outcome;
                }
                actor.GuardingAllyId = ally.Id;
                MarkActed(boss, actor.Id);
                outcome.Success = true;
                outcome.Message = $"{actor.Name}, {ally.Name} için kalkanını öne sürdü.";
                events?.Add($"BOSS_SUPPORT_GUARD:{actor.Id}:{ally.Id}");
                return outcome;
            }

            if (actionType == BossPlayerActionType.SupportCleanseAndHeal)
            {
                var target = state.GetCharacter(targetAllyId)
                    ?? state.Characters.FirstOrDefault(c => c.IsDowned && !c.IsPermanentlyOut)
                    ?? state.Characters.FirstOrDefault(c => c.ForesightDice.Any(d => !d.Used && d.Status == ForesightDieStatus.Poisoned))
                    ?? actor;

                if (target.IsDowned && !target.IsPermanentlyOut)
                {
                    int recover = Math.Max(1, (int)Math.Round(target.MaxHp * ScarManager.RecoveryRatio));
                    target.Hp = Math.Max(target.Hp, recover);
                    target.IsDowned = false;
                    target.DownedTurnsRemaining = 0;
                    events?.Add($"BOSS_SUPPORT_REVIVE:{actor.Id}:{target.Id}");
                }
                else
                {
                    target.Hp = Math.Min(target.MaxHp, target.Hp + 4);
                }

                bool hasAcidMark = actor.Scars != null && actor.Scars.Contains("scar_acid_mark");
                foreach (var d in target.ForesightDice)
                {
                    if (!d.Used && d.Status == ForesightDieStatus.Poisoned)
                    {
                        d.Status = ForesightDieStatus.Normal;
                        if (hasAcidMark)
                        {
                            target.Hp = Math.Min(target.MaxHp, target.Hp + 2);
                            events?.Add("SCAR_SYNERGY_VEX_ACID_IMMUNITY:2");
                        }
                    }
                }

                MarkActed(boss, actor.Id);
                outcome.Success = true;
                outcome.Message = $"{actor.Name}, {target.Name}'i arıttı ve toparladı ({target.Hp}/{target.MaxHp} HP).";
                return outcome;
            }

            if (actionType == BossPlayerActionType.KaelSacrificeStrike)
            {
                if (!boss.KaelSacrificeAvailable && boss.CurrentPhaseIndex < 2)
                {
                    outcome.Message = "Fedakârlık hamlesi yalnızca Faz 3 (Ölüm Kalım Doruğu) içinde açılır.";
                    return outcome;
                }
                int dmg = DifficultyScaler.ScaleDamage(18, state.Members.Count);
                ApplyDamageToBoss(boss, dmg);
                if (boss.UnlockSilentSealRoute) boss.SealProgress = Math.Min(boss.SealGoal, boss.SealProgress + 1);
                ScarManager.ApplyDamage(state, actor, Math.Max(actor.Hp, 1), events);
                MarkActed(boss, actor.Id);
                events?.Add($"BOSS_KAEL_SACRIFICE:{dmg}");
                UpdatePhaseIfCrossed(state, boss, events);
                CheckBossResolution(state, boss, scenario, events);
                outcome.Success = true;
                outcome.Message = $"{actor.Name} son gücüyle atıldı: {boss.DisplayName}'a {dmg} mutlak hasar!";
                return outcome;
            }

            // Validate gated alternate routes
            if (actionType == BossPlayerActionType.BindSeal && boss.BossId == VaelgorBossId && !boss.UnlockSilentSealRoute)
            {
                outcome.Message = "Sessiz Mühür yolu henüz açılmadı (Faz 2 + en az 2 kanıt ve Soren/Obelisk/Rün Yankısı bilgisi gerekir).";
                return outcome;
            }
            if (actionType == BossPlayerActionType.ExposeBetrayal && boss.BossId == VaelgorBossId && !boss.UnlockBrokenCrownRoute)
            {
                outcome.Message = "Kırık Tacın Hesabı yolu henüz açılmadı (Faz 2 + en az 2 ihanet kanıtı gerekir).";
                return outcome;
            }

            // Tactical d20 roll action
            int selfBonus = 0;
            if (!string.IsNullOrEmpty(selfForesightDieId))
            {
                var spend = ForesightPool.ConsumeDie(state, actor, selfForesightDieId, events);
                if (spend.Success) selfBonus = spend.EffectiveBonus;
            }

            bool isRuneOrSeal = actionType == BossPlayerActionType.SolveRune || actionType == BossPlayerActionType.BindSeal;
            int runeBonus = isRuneOrSeal ? CampaignConsequenceEngine.GetMiraRuneEchoBonus(state, true, events) : 0;
            int roleSynergyBonus = 0;
            if (actionType == BossPlayerActionType.ExposeBetrayal && actor.Role == HeroRole.Bard)
            {
                roleSynergyBonus += 2;
                events?.Add("BARD_DIPLOMACY_BONUS:2");
                if (actor.Scars != null && actor.Scars.Contains("scar_hoarse_echo"))
                {
                    roleSynergyBonus += 3;
                    events?.Add("SCAR_SYNERGY_BONUS:scar_hoarse_echo:3");
                }
            }
            else if (actionType == BossPlayerActionType.SetTrap && actor.Role == HeroRole.Rogue)
            {
                roleSynergyBonus += 2;
                events?.Add("ROGUE_INFILTRATION_BONUS:2");
                if (actor.Scars != null && actor.Scars.Contains("scar_shadow_wound"))
                {
                    roleSynergyBonus += 3;
                    events?.Add("SCAR_SYNERGY_BONUS:scar_shadow_wound:3");
                }
            }
            int campBonus = state.CampTacticalBonus;
            state.CampTacticalBonus = 0;
            int allyBonus = boss.RoundNumber == 1 ? boss.AllyBonusFirstRound : 0;

            int modifier = D20Engine.GetCharacterCheckModifier(
                actor,
                actionType == BossPlayerActionType.SetTrap,
                state.PartyInfoBonus,
                runeBonus + roleSynergyBonus + campBonus + allyBonus);

            int baseDc = Math.Max(11, boss.CurrentPhase.ArmorDc + boss.ArmorDcOffset);
            int fullThreshold = D20Engine.ComputeEffectiveFullThreshold(baseDc, actor.Stance);
            int rawRoll = (rng ?? new SystemRandomProvider()).RollDie(20);
            actor.FocusBonus = 0;

            var pending = new PendingRollState
            {
                RollId = $"boss_{boss.BossId}_r{boss.RoundNumber}_{actor.Id}",
                ActorId = actor.Id,
                ChoiceId = actionType.ToString(),
                Label = $"{boss.DisplayName} — {GetActionDisplayLabel(actionType)}",
                RawRoll = rawRoll,
                BaseModifier = modifier,
                SelfForesightBonus = selfBonus,
                AssistBonus = 0,
                FullThreshold = fullThreshold,
                Stance = actor.Stance,
                IsClutch = true,
                AssistWindowOpen = false,
                Resolved = false
            };

            state.PendingRoll = pending;
            boss.PendingAction = new PendingBossActionContext
            {
                ActorId = actor.Id,
                ActionType = actionType,
                SelfForesightBonus = selfBonus,
                TargetAllyId = targetAllyId ?? string.Empty
            };

            bool needsRescue = pending.CurrentTier != D20OutcomeTier.Full;
            if (allowAssistWindow && needsRescue && HasAvailableAssistAlly(state, actor.Id))
            {
                pending.AssistWindowOpen = true;
                outcome.Success = true;
                outcome.OpenedAssistWindow = true;
                outcome.Message = $"{actor.Name} 1d20 attı: {pending.RawRoll} + {modifier + selfBonus} = {pending.Total} ({pending.CurrentTier}). Assist penceresi açık!";
                events?.Add("ASSIST_WINDOW_OPENED");
                return outcome;
            }

            outcome.Message = FinalizePlayerAction(state, scenario, events);
            outcome.Success = true;
            return outcome;
        }

        public static string FinalizePlayerAction(
            PartyState state,
            GoldenSliceScenarioData scenario,
            List<string> events)
        {
            var boss = state?.ActiveBoss;
            var pending = state?.PendingRoll;
            var ctx = boss?.PendingAction;
            if (boss == null || pending == null || ctx == null)
                return "Sonuçlandırılacak boss hamlesi yok.";

            pending.AssistWindowOpen = false;
            pending.Resolved = true;
            boss.PendingAction = null;

            var actor = state.GetCharacter(ctx.ActorId);
            var tier = pending.CurrentTier;
            var stanceRules = D20Engine.GetStanceRules(pending.Stance);

            if (pending.RawRoll == 20) state.Stats.Nat20Count++;
            if (pending.RawRoll == 1) state.Stats.Nat1Count++;
            if (tier == D20OutcomeTier.Full) state.Stats.FullSuccesses++;
            else if (tier == D20OutcomeTier.Partial) state.Stats.PartialSuccesses++;
            else state.Stats.Failures++;

            string message;
            if (tier == D20OutcomeTier.Full)
            {
                events?.Add("ROLL_FULL_SUCCESS");
                message = ApplyBossActionEffect(state, boss, actor, ctx.ActionType, ctx.SelfForesightBonus, fullEffect: true, events);
            }
            else if (tier == D20OutcomeTier.Partial)
            {
                events?.Add("ROLL_PARTIAL_SUCCESS");
                message = ApplyBossActionEffect(state, boss, actor, ctx.ActionType, ctx.SelfForesightBonus, fullEffect: false, events);

                if (stanceRules.PreventsClockOnPartial)
                {
                    ScarManager.ApplyDamage(state, actor, 2, events);
                }
                else
                {
                    if (actor != null && actor.WeaponCondition == EquipmentCondition.Intact)
                    {
                        actor.WeaponCondition = EquipmentCondition.Worn;
                        events?.Add($"EQUIPMENT_WORN:{actor.Id}:WEAPON");
                    }
                    ClockManager.AdvanceThreatClock(state, 1, events);
                }
            }
            else
            {
                events?.Add("ROLL_FAILURE");
                ClockManager.AdvanceThreatClock(state, 1, events);
                int counterDmg = D20Engine.CalculateIncomingDamage(
                    DifficultyScaler.ScaleDamage(4, state.Members.Count), pending.Stance, D20OutcomeTier.Fail);
                ScarManager.ApplyDamage(state, actor, counterDmg, events);
                message = $"{actor?.Name} hamlesini kaçırdı ({pending.Total}) — karşı darbe {counterDmg} hasar!";
            }

            if (actor != null) MarkActed(boss, actor.Id);
            boss.LastBossMessage = message;
            UpdatePhaseIfCrossed(state, boss, events);
            CheckBossResolution(state, boss, scenario, events);
            return message;
        }

        public static void ResolveBossRound(
            PartyState state,
            IRandomProvider rng,
            GoldenSliceScenarioData scenario,
            List<string> events)
        {
            var boss = state?.ActiveBoss;
            if (boss == null || boss.IsResolved) return;
            rng = rng ?? new SystemRandomProvider();

            var intent = boss.NextIntent;
            if (intent != null)
            {
                int dmg = intent.IsDisrupted ? Math.Max(1, intent.BaseDamage / 2) : intent.BaseDamage;
                events?.Add($"BOSS_INTENT_EXECUTED:{intent.IntentType}");

                switch (intent.IntentType)
                {
                    case BossIntentType.HeavyStrike:
                        var front = PickStandingTarget(state, rng);
                        if (front != null)
                        {
                            int armorPenalty = front.ArmorCondition == EquipmentCondition.Broken ? 2 : front.ArmorCondition == EquipmentCondition.Worn ? 1 : 0;
                            ScarManager.ApplyDamage(state, front, dmg + armorPenalty, events);
                            if (front.ArmorCondition == EquipmentCondition.Intact && !intent.IsDisrupted)
                                front.ArmorCondition = EquipmentCondition.Worn;
                        }
                        break;

                    case BossIntentType.AshStormPoison:
                        int poisonCount = intent.IsDisrupted ? 1 : 2;
                        ApplyStatusToNormalDice(state, ForesightDieStatus.Poisoned, poisonCount, rng, events, avoidDoranIfParanoid: false);
                        foreach (var c in state.Characters.Where(x => !x.IsDowned && !x.IsPermanentlyOut).ToList())
                        {
                            if (c.Role == HeroRole.Alchemist && CampaignConsequenceEngine.ApplyVexAcidImmunityOnSulfurOrAsh(state, events))
                                continue;
                            ScarManager.ApplyDamage(state, c, Math.Max(1, dmg / 2), events);
                        }
                        break;

                    case BossIntentType.SealCrackLock:
                        ApplyStatusToNormalDice(state, ForesightDieStatus.Locked, intent.IsDisrupted ? 1 : 2, rng, events, avoidDoranIfParanoid: false);
                        var lockTarget = PickStandingTarget(state, rng);
                        if (lockTarget != null) ScarManager.ApplyDamage(state, lockTarget, dmg, events);
                        break;

                    case BossIntentType.FlameWave:
                        foreach (var c in state.Characters.Where(x => !x.IsDowned && !x.IsPermanentlyOut).ToList())
                        {
                            int finalFire = c.Role == HeroRole.Warrior
                                ? CampaignConsequenceEngine.ApplyKaelDeepBurnFlameMitigation(c, dmg, events)
                                : dmg;
                            ScarManager.ApplyDamage(state, c, finalFire, events);
                        }
                        break;

                    case BossIntentType.AmbushTrap:
                        bool doranWarned = state.GetCharacter("doran") != null
                                           && state.GetCharacter("doran").Scars != null
                                           && state.GetCharacter("doran").Scars.Contains("scar_paranoia");
                        ApplyStatusToNormalDice(state, ForesightDieStatus.Locked, 1, rng, events, avoidDoranIfParanoid: doranWarned);
                        var ambushTarget = PickStandingTarget(state, rng);
                        if (ambushTarget != null) ScarManager.ApplyDamage(state, ambushTarget, dmg, events);
                        break;

                    case BossIntentType.AwakeningRoar:
                        CampaignConsequenceEngine.AdvanceWorldClock(state, 1, events, scenario);
                        foreach (var c in state.Characters.Where(x => !x.IsDowned && !x.IsPermanentlyOut).ToList())
                        {
                            int finalFire = c.Role == HeroRole.Warrior
                                ? CampaignConsequenceEngine.ApplyKaelDeepBurnFlameMitigation(c, Math.Max(1, dmg - 1), events)
                                : Math.Max(1, dmg - 1);
                            ScarManager.ApplyDamage(state, c, finalFire, events);
                        }
                        break;
                }
            }

            // Downed allies not revived within 2 turns escalate Threat & WorldClock
            foreach (var c in state.Characters)
            {
                if (c.IsDowned && !c.IsPermanentlyOut)
                {
                    if (c.DownedTurnsRemaining > 0) c.DownedTurnsRemaining--;
                    if (c.DownedTurnsRemaining == 0)
                    {
                        ClockManager.AdvanceThreatClock(state, 1, events);
                        CampaignConsequenceEngine.AdvanceWorldClock(state, 1, events, scenario);
                        events?.Add($"DOWNED_PRESSURE_TICK:{c.Id}");
                    }
                }
            }

            if (boss.IsResolved || state.EndingId == CampaignConsequenceEngine.AgeOfAshEndingId)
                return;

            // Party wipe check
            bool anyoneStanding = state.Characters.Any(c => !c.IsDowned && !c.IsPermanentlyOut);
            if (!anyoneStanding)
            {
                boss.IsResolved = true;
                boss.ResolvedEndingId = CampaignConsequenceEngine.AgeOfAshEndingId;
                boss.ResolvedSceneId = CampaignConsequenceEngine.AgeOfAshSceneId;
                state.EndingId = CampaignConsequenceEngine.AgeOfAshEndingId;
                if (scenario?.GetScene(CampaignConsequenceEngine.AgeOfAshSceneId) != null)
                    state.CurrentSceneId = CampaignConsequenceEngine.AgeOfAshSceneId;
                events?.Add($"ENDING_REACHED:{CampaignConsequenceEngine.AgeOfAshEndingId}");
                return;
            }

            // WorldClock >= 4/8 pressure adds extra Lock/Poison die pressure
            CampaignConsequenceEngine.ApplyWorldClockCounterPressure(state, rng, events);

            // Advance round & Foresight cycle
            ForesightPool.AdvanceTurnAndCheckRefresh(state, rng, events);
            boss.ActedHeroIdsThisRound.Clear();
            boss.RoundNumber++;

            // Cassian 3-round timeout resolution
            if (boss.BossId == CassianBossId && boss.MaxRounds > 0 && boss.RoundNumber > boss.MaxRounds)
            {
                ResolveCassianTimeout(state, boss, scenario, events);
                return;
            }

            QueueNextIntent(state, boss);
            CheckDoranForewarningOnTelegraph(state, boss, events);
        }

        private static string ApplyBossActionEffect(
            PartyState state,
            BossState boss,
            CharacterState actor,
            BossPlayerActionType actionType,
            int selfForesightBonus,
            bool fullEffect,
            List<string> events)
        {
            var stanceRules = D20Engine.GetStanceRules(actor != null ? actor.Stance : CombatStance.Balanced);
            int weaponPenalty = actor == null ? 0
                : actor.WeaponCondition == EquipmentCondition.Broken ? -4
                : actor.WeaponCondition == EquipmentCondition.Worn ? -2
                : 0;
            int rawDamage = Math.Max(2, 10 + stanceRules.DamageModifier + weaponPenalty + (selfForesightBonus / 2));
            int finalDamage = fullEffect ? rawDamage : Math.Max(1, (int)Math.Round(rawDamage * 0.7f));

            switch (actionType)
            {
                case BossPlayerActionType.SetTrap:
                    if (boss.NextIntent != null) boss.NextIntent.IsDisrupted = true;
                    ApplyDamageToBoss(boss, Math.Max(2, finalDamage / 2));
                    events?.Add("BOSS_INTENT_DISRUPTED");
                    return $"{actor?.Name} tuzak kurdu: {boss.NextIntent?.Title} yarılandı!";

                case BossPlayerActionType.SolveRune:
                    int runeDmg = boss.ShieldHp > 0 ? finalDamage + 4 : finalDamage;
                    ApplyDamageToBoss(boss, runeDmg);
                    if (boss.UnlockSilentSealRoute)
                    {
                        int add = (actor?.Scars != null && actor.Scars.Contains("scar_rune_echo") && fullEffect) ? 2 : 1;
                        boss.SealProgress = Math.Min(boss.SealGoal, boss.SealProgress + add);
                    }
                    return $"{actor?.Name} rün çözdü: {boss.DisplayName}'a {runeDmg} hasar!";

                case BossPlayerActionType.BindSeal:
                    int sealAdd = (fullEffect && actor?.Scars != null && actor.Scars.Contains("scar_rune_echo")) ? 2 : 1;
                    boss.SealProgress = Math.Min(boss.SealGoal, boss.SealProgress + sealAdd);
                    events?.Add($"BOSS_SEAL_PROGRESS:{boss.SealProgress}/{boss.SealGoal}");
                    return $"{actor?.Name} mühür düğümünü bağladı ({boss.SealProgress}/{boss.SealGoal})!";

                case BossPlayerActionType.ExposeBetrayal:
                    int exposeAdd = (fullEffect && CampaignConsequenceEngine.CountMajorBetrayalClues(state) >= 3) ? 2 : 1;
                    boss.ExposeProgress = Math.Min(boss.ExposeGoal, boss.ExposeProgress + exposeAdd);
                    events?.Add($"BOSS_EXPOSE_PROGRESS:{boss.ExposeProgress}/{boss.ExposeGoal}");
                    return $"{actor?.Name} ihanet kanıtını haykırdı ({boss.ExposeProgress}/{boss.ExposeGoal})!";

                default:
                    ApplyDamageToBoss(boss, finalDamage);
                    return $"{actor?.Name} {boss.DisplayName}'a {finalDamage} hasar indirdi!";
            }
        }

        private static void ApplyDamageToBoss(BossState boss, int dmg)
        {
            if (dmg <= 0) return;
            if (boss.ShieldHp > 0)
            {
                int absorbed = Math.Min(boss.ShieldHp, dmg);
                boss.ShieldHp -= absorbed;
                dmg -= absorbed;
            }
            if (dmg > 0)
            {
                boss.CurrentHp = Math.Max(0, boss.CurrentHp - dmg);
            }
        }

        private static void UpdatePhaseIfCrossed(PartyState state, BossState boss, List<string> events)
        {
            float ratio = boss.MaxHp > 0 ? (float)boss.CurrentHp / boss.MaxHp : 0f;
            int targetPhase = boss.CurrentPhaseIndex;
            for (int i = boss.Phases.Count - 1; i >= 0; i--)
            {
                if (ratio <= boss.Phases[i].HpThresholdRatio + 0.0001f)
                {
                    targetPhase = Math.Max(targetPhase, i);
                }
            }

            if (targetPhase != boss.CurrentPhaseIndex)
            {
                boss.CurrentPhaseIndex = targetPhase;
                events?.Add($"BOSS_PHASE_CHANGED:{targetPhase}");

                if (boss.BossId == VaelgorBossId && targetPhase >= 1)
                {
                    bool hasEnoughClues = CampaignConsequenceEngine.CountMajorBetrayalClues(state) >= 2;
                    if (hasEnoughClues)
                    {
                        boss.UnlockBrokenCrownRoute = true;
                        bool canSeal = !CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch1SorenBetrayed)
                                       || CampaignConsequenceEngine.HasFlag(state, "ch2_obelisk_ally")
                                       || (state.GetCharacter("mira")?.Scars?.Contains("scar_rune_echo") ?? false);
                        if (canSeal) boss.UnlockSilentSealRoute = true;
                        events?.Add("BOSS_ALTERNATE_ROUTES_UNLOCKED");
                    }
                }

                if (boss.BossId == VaelgorBossId && targetPhase >= 2)
                {
                    boss.KaelSacrificeAvailable = true;
                    events?.Add("BOSS_KAEL_SACRIFICE_UNLOCKED");
                }

                QueueNextIntent(state, boss);
            }
        }

        private static void CheckBossResolution(
            PartyState state, BossState boss, GoldenSliceScenarioData scenario, List<string> events)
        {
            if (boss.IsResolved) return;

            if (boss.BossId == CassianBossId)
            {
                if (boss.CurrentHp <= 0)
                {
                    CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch4CassianDefeated);
                    FinishBoss(state, boss, "fallen_paladin", "ending_fallen_paladin", scenario, events);
                }
                else if (boss.SealProgress >= boss.SealGoal)
                {
                    if ((boss.OpeningTactic ?? string.Empty).ToLowerInvariant().Contains("uprising"))
                    {
                        CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch4CityRebellion);
                        FinishBoss(state, boss, "undercity_revolt", "ending_undercity_revolt", scenario, events);
                    }
                    else
                    {
                        FinishBoss(state, boss, "emerald_escape", "ending_emerald_escape", scenario, events);
                    }
                }
                return;
            }

            // Vaelgor endings
            if (boss.UnlockSilentSealRoute && boss.SealProgress >= boss.SealGoal)
            {
                FinishBoss(state, boss, "silent_seal", "ending_silent_seal", scenario, events);
            }
            else if (boss.UnlockBrokenCrownRoute && boss.ExposeProgress >= boss.ExposeGoal)
            {
                FinishBoss(state, boss, "broken_crown", "ending_broken_crown", scenario, events);
            }
            else if (boss.CurrentHp <= 0)
            {
                FinishBoss(state, boss, "lord_of_ashes", "ending_lord_of_ashes", scenario, events);
            }
        }

        private static void ResolveCassianTimeout(
            PartyState state, BossState boss, GoldenSliceScenarioData scenario, List<string> events)
        {
            if (boss.SealProgress >= boss.SealGoal)
            {
                CampaignConsequenceEngine.GrantFlagOrClue(state, CampaignConsequenceEngine.Ch4CityRebellion);
                FinishBoss(state, boss, "undercity_revolt", "ending_undercity_revolt", scenario, events);
            }
            else
            {
                FinishBoss(state, boss, "betrayed_survivors", "ending_betrayed_survivors", scenario, events);
            }
        }

        private static void FinishBoss(
            PartyState state,
            BossState boss,
            string endingId,
            string nextSceneId,
            GoldenSliceScenarioData scenario,
            List<string> events)
        {
            boss.IsResolved = true;
            boss.ResolvedEndingId = endingId;
            boss.ResolvedSceneId = nextSceneId;
            state.ActiveBoss = null;

            if (!state.Stats.BossesDefeated.Contains(boss.BossId))
                state.Stats.BossesDefeated.Add(boss.BossId);

            if (scenario?.GetScene(nextSceneId) != null)
            {
                state.CurrentSceneId = nextSceneId;
                events?.Add($"SCENE_CHANGED:{nextSceneId}");
            }

            if (boss.BossId == VaelgorBossId)
            {
                state.EndingId = endingId;
                events?.Add($"ENDING_REACHED:{endingId}");
            }
            events?.Add($"BOSS_RESOLVED:{boss.BossId}:{endingId}");
        }

        private static void QueueNextIntent(PartyState state, BossState boss)
        {
            int partyCount = Math.Max(1, state.Members.Count);
            if (boss.BossId == CassianBossId)
            {
                boss.NextIntent = boss.RoundNumber % 2 == 1
                    ? new BossIntent
                    {
                        IntentType = BossIntentType.AmbushTrap,
                        Title = "Pusu Kapanı",
                        Description = "Ağır kılıç darbesi ve 1 zarı kilitler.",
                        BaseDamage = DifficultyScaler.ScaleDamage(7, partyCount)
                    }
                    : new BossIntent
                    {
                        IntentType = BossIntentType.HeavyStrike,
                        Title = "Kızıl Kavis",
                        Description = "Tek hedefe yüksek hasar ve zırh aşınması.",
                        BaseDamage = DifficultyScaler.ScaleDamage(9, partyCount)
                    };
                return;
            }

            if (boss.CurrentPhaseIndex == 0)
            {
                boss.NextIntent = boss.RoundNumber % 2 == 1
                    ? new BossIntent
                    {
                        IntentType = BossIntentType.AshStormPoison,
                        Title = "Kül Fırtınası",
                        Description = "2 Öngörü Zarını zehirler + kül hasarı.",
                        BaseDamage = DifficultyScaler.ScaleDamage(6, partyCount)
                    }
                    : new BossIntent
                    {
                        IntentType = BossIntentType.SealCrackLock,
                        Title = "Mühür Çatlağı",
                        Description = "En yüksek zarları kilitler + hasar.",
                        BaseDamage = DifficultyScaler.ScaleDamage(7, partyCount)
                    };
            }
            else if (boss.CurrentPhaseIndex == 1)
            {
                boss.NextIntent = boss.RoundNumber % 2 == 0
                    ? new BossIntent
                    {
                        IntentType = BossIntentType.FlameWave,
                        Title = "Alev Dalgası",
                        Description = "Tüm partiye ateş hasarı (Derin Yanık 1× yarıya indirir).",
                        BaseDamage = DifficultyScaler.ScaleDamage(7, partyCount)
                    }
                    : new BossIntent
                    {
                        IntentType = BossIntentType.HeavyStrike,
                        Title = "Kor Pençesi",
                        Description = "Yüksek hasar ve zırh aşınması.",
                        BaseDamage = DifficultyScaler.ScaleDamage(10, partyCount)
                    };
            }
            else
            {
                boss.NextIntent = new BossIntent
                {
                    IntentType = BossIntentType.AwakeningRoar,
                    Title = "Kül Kükremesi",
                    Description = "Ejderha'nın Uyanışı +1 ve tüm partiye alev hasarı!",
                    BaseDamage = DifficultyScaler.ScaleDamage(8, partyCount)
                };
            }
        }

        private static void CheckDoranForewarningOnTelegraph(PartyState state, BossState boss, List<string> events)
        {
            if (boss?.NextIntent?.IntentType == BossIntentType.AmbushTrap)
            {
                CampaignConsequenceEngine.ApplyDoranParanoiaForewarning(state, events);
            }
        }

        private static void ApplyStatusToNormalDice(
            PartyState state,
            ForesightDieStatus status,
            int count,
            IRandomProvider rng,
            List<string> events,
            bool avoidDoranIfParanoid)
        {
            int scaledCount = count + DifficultyScaler.GetCounterTargetBonus(state.Members.Count);
            var pool = state.Characters
                .Where(c => !c.IsDowned && !c.IsPermanentlyOut)
                .Where(c => !(avoidDoranIfParanoid && c.Role == HeroRole.Scout))
                .SelectMany(c => c.ForesightDice
                    .Where(d => !d.Used && d.Status == ForesightDieStatus.Normal)
                    .Select(d => (Owner: c, Die: d)))
                .OrderByDescending(x => x.Die.Value)
                .ToList();

            for (int i = 0; i < scaledCount && pool.Count > 0; i++)
            {
                int idx = status == ForesightDieStatus.Locked ? 0 : rng.NextInt(0, pool.Count);
                var pick = pool[idx];
                pick.Die.Status = status;
                if (status == ForesightDieStatus.Locked) pick.Die.LockTurnsRemaining = 1;
                events?.Add($"BOSS_DIE_{status.ToString().ToUpperInvariant()}:{pick.Owner.Id}:{pick.Die.Id}");
                pool.RemoveAt(idx);
            }
        }

        private static CharacterState PickStandingTarget(PartyState state, IRandomProvider rng)
        {
            var standing = state.Characters.Where(c => !c.IsDowned && !c.IsPermanentlyOut).ToList();
            if (standing.Count == 0) return null;
            return standing[rng.NextInt(0, standing.Count)];
        }

        private static void MarkActed(BossState boss, string actorId)
        {
            if (!string.IsNullOrEmpty(actorId) && !boss.ActedHeroIdsThisRound.Contains(actorId))
                boss.ActedHeroIdsThisRound.Add(actorId);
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

        private static string GetActionDisplayLabel(BossPlayerActionType actionType)
        {
            switch (actionType)
            {
                case BossPlayerActionType.SolveRune: return "Rün Çöz";
                case BossPlayerActionType.SetTrap: return "Tuzak Kur";
                case BossPlayerActionType.BindSeal: return "Mührü Bağla";
                case BossPlayerActionType.ExposeBetrayal: return "İhaneti İfşa Et";
                default: return "Saldırı";
            }
        }
    }
}
