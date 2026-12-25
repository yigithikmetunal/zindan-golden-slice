using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public sealed class ForesightActionResult
    {
        public bool Success { get; set; }
        public int EffectiveBonus { get; set; }
        public int HpCostOrDamage { get; set; }
        public bool OverloadTriggered { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Party-wide 2x d6 per-character Foresight Pool (refreshes every 3 turns),
    /// supporting Locked/Poisoned counter-mechanics, all 4 hero class manipulations
    /// (Kael, Mira, Doran, Vex), and live Ally Assist sharing.
    /// </summary>
    public static class ForesightPool
    {
        public const int DicePerCharacter = 2;
        public const int SoloDicePerCharacter = 3;
        public const int MaxRogueDiceCount = 4;
        public const int CycleTurns = 3;
        public const int StandardLockBreakHp = 3;
        public const int DoranLockBreakHp = 1;
        public const int PoisonDamage = 3;
        public const int OverloadHpCost = 3;

        private static int ClampD6(int v) => Math.Max(1, Math.Min(6, v));

        public static int GetDiceCountForMember(PartyState state)
        {
            return (state != null && state.Characters.Count == 1) ? SoloDicePerCharacter : DicePerCharacter;
        }

        public static int GetTurnsUntilRefresh(int turnCounter)
        {
            int safe = Math.Max(1, turnCounter);
            return CycleTurns - ((safe - 1) % CycleTurns);
        }

        public static void RefreshAllCharacters(PartyState state, IRandomProvider rng)
        {
            if (state == null || rng == null) return;
            int diceCount = GetDiceCountForMember(state);
            foreach (var c in state.Characters)
            {
                c.ForesightDice.Clear();
                for (int i = 0; i < diceCount; i++)
                {
                    int val = ClampD6(rng.RollDie(6));
                    c.ForesightDice.Add(new ForesightDie($"{c.Id}_t{state.TurnCounter}_d{i + 1}", val));
                }
            }
        }

        public static int AdvanceTurnAndCheckRefresh(PartyState state, IRandomProvider rng, List<string> events)
        {
            state.TurnCounter++;
            int totalPoisonExplosion = 0;

            if (state.TurnCounter % CycleTurns == 1)
            {
                foreach (var c in state.Characters)
                {
                    int unspentPoison = c.ForesightDice.Count(d => !d.Used && d.Status == ForesightDieStatus.Poisoned);
                    if (unspentPoison > 0)
                    {
                        int dmg = unspentPoison * PoisonDamage;
                        totalPoisonExplosion += dmg;
                        ScarManager.ApplyDamage(state, c, dmg, events);
                    }
                }
                RefreshAllCharacters(state, rng);
                events?.Add("FORESIGHT_POOL_REFRESHED");
            }
            else
            {
                foreach (var c in state.Characters)
                {
                    foreach (var d in c.ForesightDice)
                    {
                        if (!d.Used && d.Status == ForesightDieStatus.Locked)
                        {
                            d.LockTurnsRemaining = Math.Max(0, d.LockTurnsRemaining - 1);
                            if (d.LockTurnsRemaining == 0) d.Status = ForesightDieStatus.Normal;
                        }
                    }
                }
            }

            return totalPoisonExplosion;
        }

        public static ForesightDie FindUsableDie(CharacterState character, string dieId)
        {
            if (character == null || character.IsDowned || character.IsPermanentlyOut) return null;
            return character.ForesightDice.FirstOrDefault(
                d => d.Id == dieId && !d.Used && d.Status != ForesightDieStatus.Locked);
        }

        public static ForesightActionResult ConsumeDie(PartyState state, CharacterState character, string dieId, List<string> events)
        {
            var die = FindUsableDie(character, dieId);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Kullanılabilir Öngörü zarı bulunamadı." };

            int poisonDmg = die.Status == ForesightDieStatus.Poisoned ? PoisonDamage : 0;
            bool acidImmunity = false;
            if (die.Status == ForesightDieStatus.Poisoned && character.Scars != null && character.Scars.Contains("scar_acid_mark"))
            {
                poisonDmg = 0;
                acidImmunity = true;
                character.Hp = Math.Min(character.MaxHp, character.Hp + 2);
                events?.Add("SCAR_SYNERGY_VEX_ACID_IMMUNITY:2");
            }
            int bonus = die.Value + die.OverloadBonus;

            die.Used = true;
            die.Status = ForesightDieStatus.Normal;
            die.LockTurnsRemaining = 0;

            if (poisonDmg > 0)
            {
                ScarManager.ApplyDamage(state, character, poisonDmg, events);
                events?.Add($"POISON_DIE_DAMAGE:{character.Id}:{poisonDmg}");
            }

            return new ForesightActionResult
            {
                Success = true,
                EffectiveBonus = bonus,
                HpCostOrDamage = poisonDmg,
                Message = acidImmunity
                    ? $"{character.Name} +{bonus} Öngörü zarı harcadı (Asit İzi: zehir emildi, +2 HP)."
                    : $"{character.Name} +{bonus} Öngörü zarı harcadı."
            };
        }

        // ======================== HERO CLASS MANIPULATIONS ========================

        /// <summary>Kael (Savaşçı): sacrifices 2 HP (+1) or 4 HP (+2) to boost a Foresight die within [1..6].</summary>
        public static ForesightActionResult KaelBoostDie(CharacterState kael, string dieId, int boost)
        {
            if (kael == null || kael.Role != HeroRole.Warrior || kael.IsDowned || kael.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Kael zar zorlaması yapabilir." };
            if (boost != 1 && boost != 2)
                return new ForesightActionResult { Success = false, Message = "Kael yalnızca +1 veya +2 artırabilir." };

            var die = FindUsableDie(kael, dieId);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Kael'in kullanılabilir zarı yok." };

            int cost = boost == 2 ? 4 : 2;
            if (kael.Hp <= cost)
                return new ForesightActionResult { Success = false, Message = $"Yetersiz can (en az {cost + 1} HP gerekir)." };

            int prev = die.Value;
            die.Value = ClampD6(die.Value + boost);
            kael.Hp -= cost;
            return new ForesightActionResult
            {
                Success = true,
                HpCostOrDamage = cost,
                Message = $"Kael can feda etti (-{cost} HP): zar {prev} → {die.Value}."
            };
        }

        /// <summary>Kael (Savaşçı): steps in front of an ally to intercept their next incoming hit.</summary>
        public static ForesightActionResult KaelGuardAlly(CharacterState kael, CharacterState ally)
        {
            if (kael == null || kael.Role != HeroRole.Warrior || kael.IsDowned || kael.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Kael şu an koruma üstlenemez." };
            if (ally == null || ally.Id == kael.Id)
                return new ForesightActionResult { Success = false, Message = "Geçerli bir takım arkadaşı seçilmelidir." };

            kael.GuardingAllyId = ally.Id;
            return new ForesightActionResult
            {
                Success = true,
                Message = $"Kael, {ally.Name} için kalkanını öne sürdü."
            };
        }

        /// <summary>Mira (Büyücü): merges two usable dice (clamped to 6; sum > 6 triggers Overload: +2 power, -3 HP).</summary>
        public static ForesightActionResult MiraMergeDice(PartyState state, CharacterState mira, string firstDieId, string secondDieId, List<string> events)
        {
            if (mira == null || mira.Role != HeroRole.Mage || mira.IsDowned || mira.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Mira zar birleştirebilir." };
            if (firstDieId == secondDieId)
                return new ForesightActionResult { Success = false, Message = "Aynı zar kendisiyle birleştirilemez." };

            var d1 = FindUsableDie(mira, firstDieId);
            var d2 = FindUsableDie(mira, secondDieId);
            if (d1 == null || d2 == null)
                return new ForesightActionResult { Success = false, Message = "Birleştirme için iki kullanılabilir zar gerekir." };

            int rawSum = d1.Value + d2.Value;
            bool overload = rawSum > 6;
            d1.Value = ClampD6(rawSum);
            if (overload)
            {
                d1.OverloadBonus = 2;
                ScarManager.ApplyDamage(state, mira, OverloadHpCost, events);
                events?.Add("MIRA_OVERLOAD");
            }

            mira.ForesightDice.Remove(d2);
            return new ForesightActionResult
            {
                Success = true,
                OverloadTriggered = overload,
                HpCostOrDamage = overload ? OverloadHpCost : 0,
                Message = overload
                    ? $"Mira Aşırı Yük Birleştirmesi ({rawSum} → 6 +2 Güç, -{OverloadHpCost} HP)!"
                    : $"Mira iki zarı birleştirdi → {d1.Value}."
            };
        }

        /// <summary>Mira (Büyücü): Overloads a single die by +2; if exceeding 6, grants +2 Overload power at 3 HP cost.</summary>
        public static ForesightActionResult MiraOverloadDie(PartyState state, CharacterState mira, string dieId, List<string> events)
        {
            if (mira == null || mira.Role != HeroRole.Mage || mira.IsDowned || mira.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Mira Aşırı Yük kullanabilir." };

            var die = FindUsableDie(mira, dieId);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Kullanılabilir zar bulunamadı." };

            int raw = die.Value + 2;
            bool overload = raw > 6;
            die.Value = ClampD6(raw);
            if (overload)
            {
                die.OverloadBonus = 2;
                ScarManager.ApplyDamage(state, mira, OverloadHpCost, events);
                events?.Add("MIRA_OVERLOAD");
            }

            return new ForesightActionResult
            {
                Success = true,
                OverloadTriggered = overload,
                HpCostOrDamage = overload ? OverloadHpCost : 0,
                Message = overload
                    ? $"Mira Aşırı Yük patlattı (6 +2 Güç, -{OverloadHpCost} HP)!"
                    : $"Mira zarı rünle güçlendirdi → {die.Value}."
            };
        }

        /// <summary>Unlocks a Locked die by paying HP: 1 HP for Doran (Scout), 3 HP for others.</summary>
        public static ForesightActionResult UnlockDieWithHp(CharacterState character, string dieId)
        {
            if (character == null || character.IsDowned || character.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Karakter kilit açabilecek durumda değil." };

            var die = character.ForesightDice.FirstOrDefault(
                d => d.Id == dieId && !d.Used && d.Status == ForesightDieStatus.Locked);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Kilitli zar bulunamadı." };

            int cost = character.Role == HeroRole.Scout ? DoranLockBreakHp : StandardLockBreakHp;
            if (character.Hp <= cost)
                return new ForesightActionResult { Success = false, Message = $"Kilidi kırmak için en az {cost + 1} HP gerekir." };

            character.Hp -= cost;
            die.Status = ForesightDieStatus.Normal;
            die.LockTurnsRemaining = 0;

            return new ForesightActionResult
            {
                Success = true,
                HpCostOrDamage = cost,
                Message = $"{character.Name} {cost} HP ödeyerek kilitli zarı (+{die.Value}) açtı."
            };
        }

        /// <summary>Vex (Simyacı): cleanses any Poisoned die across the party. With Asit İzi scar, also restores +2 HP.</summary>
        public static ForesightActionResult VexCleansePoisonedDie(
            CharacterState vex, CharacterState target, string dieId, List<string> events = null)
        {
            if (vex == null || vex.Role != HeroRole.Alchemist || vex.IsDowned || vex.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Vex zehir temizleyebilir." };
            if (target == null)
                return new ForesightActionResult { Success = false, Message = "Hedef karakter bulunamadı." };

            var die = target.ForesightDice.FirstOrDefault(
                d => d.Id == dieId && !d.Used && d.Status == ForesightDieStatus.Poisoned);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Zehirli zar bulunamadı." };

            die.Status = ForesightDieStatus.Normal;
            bool hasAcidMark = vex.Scars != null && vex.Scars.Contains("scar_acid_mark");
            if (hasAcidMark)
            {
                target.Hp = Math.Min(target.MaxHp, target.Hp + 2);
                events?.Add("SCAR_SYNERGY_VEX_ACID_IMMUNITY:2");
            }
            return new ForesightActionResult
            {
                Success = true,
                Message = hasAcidMark
                    ? $"Vex (Asit İzi) zehri bedelsiz arıttı ve {target.Name} +2 HP yenilendi (+{die.Value})."
                    : $"Vex panzehirle {target.Name}'in zehirli zarını (+{die.Value}) temizledi."
            };
        }

        /// <summary>Vex (Simyacı): rallies a Downed (but not permanently out) ally back to 40% HP.</summary>
        public static ForesightActionResult VexReviveDownedAlly(CharacterState vex, CharacterState ally)
        {
            if (vex == null || vex.Role != HeroRole.Alchemist || vex.IsDowned || vex.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Vex müdahale edebilir." };
            if (ally == null || !ally.IsDowned || ally.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Ayağa kaldırılabilecek yere serilmiş yoldaş yok." };

            int recoverHp = Math.Max(1, (int)Math.Round(ally.MaxHp * ScarManager.RecoveryRatio));
            ally.Hp = Math.Max(ally.Hp, recoverHp);
            ally.IsDowned = false;
            ally.DownedTurnsRemaining = 0;
            return new ForesightActionResult
            {
                Success = true,
                Message = $"Vex iksirle {ally.Name}'i ayağa kaldırdı ({ally.Hp}/{ally.MaxHp} HP)."
            };
        }

        /// <summary>Ozan (Bard): spends one usable Foresight die to pull the active Threat Clock back by -1.</summary>
        public static ForesightActionResult BardSootheClock(
            PartyState state, CharacterState bard, string dieId, List<string> events = null)
        {
            if (bard == null || bard.Role != HeroRole.Bard || bard.IsDowned || bard.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Ozan tehdit saatini yatıştırabilir." };
            if (state?.ThreatClock == null || state.ThreatClock.CurrentSegments <= 0)
                return new ForesightActionResult { Success = false, Message = "Geri çekilecek aktif tehdit ilerlemesi yok." };

            var spend = ConsumeDie(state, bard, dieId, events);
            if (!spend.Success) return spend;

            int prev = state.ThreatClock.CurrentSegments;
            state.ThreatClock.CurrentSegments = Math.Max(0, prev - 1);
            events?.Add("BARD_SOOTHED_CLOCK:1");
            return new ForesightActionResult
            {
                Success = true,
                EffectiveBonus = spend.EffectiveBonus,
                HpCostOrDamage = spend.HpCostOrDamage,
                Message = $"{bard.Name} bir ezgiyle gerilimi düşürdü: {state.ThreatClock.Name} {prev} → {state.ThreatClock.CurrentSegments}/{state.ThreatClock.TotalSegments}."
            };
        }

        /// <summary>Gölge Hırsızı (Rogue): flips a usable Foresight die to (7 - value) within [1..6].</summary>
        public static ForesightActionResult RogueFlipDie(
            CharacterState rogue, string dieId, List<string> events = null)
        {
            if (rogue == null || rogue.Role != HeroRole.Rogue || rogue.IsDowned || rogue.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Gölge Hırsızı zarı ters çevirebilir." };

            var die = FindUsableDie(rogue, dieId);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Ters çevrilecek kullanılabilir zar bulunamadı." };

            int prev = die.Value;
            die.Value = ClampD6(7 - prev);
            events?.Add($"ROGUE_FLIPPED_DIE:{prev}->{die.Value}");
            return new ForesightActionResult
            {
                Success = true,
                Message = $"{rogue.Name} zarın yüzünü çevirdi: {prev} → {die.Value}."
            };
        }

        /// <summary>Gölge Hırsızı (Rogue): splits a usable die (>= 2) into two smaller dice for self and Assist use.</summary>
        public static ForesightActionResult RogueSplitDie(
            CharacterState rogue, string dieId, List<string> events = null)
        {
            if (rogue == null || rogue.Role != HeroRole.Rogue || rogue.IsDowned || rogue.IsPermanentlyOut)
                return new ForesightActionResult { Success = false, Message = "Yalnızca ayaktaki Gölge Hırsızı zarı bölebilir." };

            var die = FindUsableDie(rogue, dieId);
            if (die == null)
                return new ForesightActionResult { Success = false, Message = "Bölünecek kullanılabilir zar bulunamadı." };
            if (die.Value < 2)
                return new ForesightActionResult { Success = false, Message = "1 değerindeki zar bölünemez." };
            int activeCount = rogue.ForesightDice.Count(d => !d.Used);
            if (activeCount >= MaxRogueDiceCount)
                return new ForesightActionResult { Success = false, Message = $"Aynı anda en fazla {MaxRogueDiceCount} aktif zar taşınabilir." };

            int orig = die.Value;
            int first = orig / 2;
            int second = orig - first;
            die.Value = first;
            var splitDie = new ForesightDie($"{die.Id}_s{rogue.ForesightDice.Count + 1}", second)
            {
                Status = die.Status
            };
            rogue.ForesightDice.Add(splitDie);
            events?.Add($"ROGUE_SPLIT_DIE:{orig}->{first}+{second}");
            return new ForesightActionResult
            {
                Success = true,
                Message = $"{rogue.Name} {orig} zarını ikiye böldü: {first} ve {second}."
            };
        }

        // ======================== ENEMY COUNTER-MECHANICS ========================

        public static (string lockedOwnerId, string lockedDieId, string poisonedOwnerId, string poisonedDieId) ApplySpellhunterCounter(
            PartyState state, IRandomProvider rng)
        {
            string lockedOwner = string.Empty, lockedDie = string.Empty;
            string poisonedOwner = string.Empty, poisonedDie = string.Empty;

            // Lock highest available die across the entire party
            var allNormal = state.Characters
                .Where(c => !c.IsDowned && !c.IsPermanentlyOut)
                .SelectMany(c => c.ForesightDice.Where(d => !d.Used && d.Status == ForesightDieStatus.Normal)
                    .Select(d => (Owner: c, Die: d)))
                .OrderByDescending(x => x.Die.Value)
                .ToList();

            if (allNormal.Count > 0)
            {
                var top = allNormal[0];
                top.Die.Status = ForesightDieStatus.Locked;
                top.Die.LockTurnsRemaining = 1;
                lockedOwner = top.Owner.Id;
                lockedDie = top.Die.Id;
                allNormal.RemoveAt(0);
            }

            // Poison one remaining normal die (+1 extra target when party size == 5)
            int poisonTargets = 1 + Combat.DifficultyScaler.GetCounterTargetBonus(state.Characters.Count);
            for (int p = 0; p < poisonTargets && allNormal.Count > 0; p++)
            {
                int idx = rng.NextInt(0, allNormal.Count);
                var victim = allNormal[idx];
                victim.Die.Status = ForesightDieStatus.Poisoned;
                if (string.IsNullOrEmpty(poisonedOwner))
                {
                    poisonedOwner = victim.Owner.Id;
                    poisonedDie = victim.Die.Id;
                }
                allNormal.RemoveAt(idx);
            }

            return (lockedOwner, lockedDie, poisonedOwner, poisonedDie);
        }

        // ======================== ALLY ASSIST (4s WINDOW) ========================

        public static ForesightActionResult ApplyAllyAssist(
            PartyState state,
            CharacterState helper,
            string dieId,
            List<string> events)
        {
            var pending = state.PendingRoll;
            if (pending == null || !pending.AssistWindowOpen || pending.Resolved)
                return new ForesightActionResult { Success = false, Message = "Şu an açık bir Assist penceresi yok." };

            bool isSoloClutch = state.Characters.Count == 1;
            if (helper == null || (!isSoloClutch && helper.Id == pending.ActorId))
                return new ForesightActionResult { Success = false, Message = "Yardım başka bir takım arkadaşından gelmelidir." };

            if (state.Characters.Count >= 5 && pending.Contributions.Count >= 1)
                return new ForesightActionResult { Success = false, Message = "5 kişilik partide zar başına en fazla 1 dış Assist yapılabilir." };

            var previousTier = pending.CurrentTier;
            var consume = ConsumeDie(state, helper, dieId, events);
            if (!consume.Success) return consume;

            pending.AssistBonus += consume.EffectiveBonus;
            var contrib = new AssistContribution
            {
                HelperId = helper.Id,
                HelperName = helper.Name,
                ActorId = pending.ActorId,
                DieId = dieId,
                BonusValue = consume.EffectiveBonus
            };
            pending.Contributions.Add(contrib);
            state.Stats.Assists.Add(contrib);

            if (isSoloClutch && helper.Id == pending.ActorId)
                events?.Add("SELF_CLUTCH_ASSIST_APPLIED");
            events?.Add($"ASSIST_APPLIED:{helper.Id}:{pending.ActorId}:{consume.EffectiveBonus}");
            if (pending.CurrentTier == D20OutcomeTier.Full && previousTier != D20OutcomeTier.Full)
            {
                events?.Add("ASSIST_UPGRADED_TO_FULL");
            }

            string msg = (isSoloClutch && helper.Id == pending.ActorId)
                ? $"{helper.Name} son şans olarak kendi +{consume.EffectiveBonus} Öngörü Zarını yaktı! Yeni toplam: {pending.Total} ({pending.CurrentTier})."
                : $"{helper.Name} +{consume.EffectiveBonus} Öngörü Zarıyla yardım etti! Yeni toplam: {pending.Total} ({pending.CurrentTier}).";

            return new ForesightActionResult
            {
                Success = true,
                EffectiveBonus = consume.EffectiveBonus,
                HpCostOrDamage = consume.HpCostOrDamage,
                Message = msg
            };
        }
    }
}
