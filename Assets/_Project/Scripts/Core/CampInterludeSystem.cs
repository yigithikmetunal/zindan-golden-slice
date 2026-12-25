using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Zindan.Core
{
    public enum CampActionType
    {
        HealAndCleanse,
        RepairAndUnlock,
        CombineClues,
        WatchAndFocus
    }

    [Serializable]
    public sealed class RouteStopStatus
    {
        [JsonProperty("regionId")] public string RegionId { get; set; } = string.Empty;
        [JsonProperty("displayName")] public string DisplayName { get; set; } = string.Empty;
        [JsonProperty("chapterNumber")] public int ChapterNumber { get; set; }
        [JsonProperty("completed")] public bool Completed { get; set; }
        [JsonProperty("isNext")] public bool IsNext { get; set; }
    }

    [Serializable]
    public sealed class CampBanterLine
    {
        [JsonProperty("characterId")] public string CharacterId { get; set; } = string.Empty;
        [JsonProperty("speakerName")] public string SpeakerName { get; set; } = string.Empty;
        [JsonProperty("line")] public string Line { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class CampInterludeState
    {
        [JsonProperty("fromChapter")] public int FromChapter { get; set; }
        [JsonProperty("toChapter")] public int ToChapter { get; set; }
        [JsonProperty("targetSceneId")] public string TargetSceneId { get; set; } = string.Empty;
        [JsonProperty("maxActions")] public int MaxActions { get; set; } = 2;
        [JsonProperty("actionsUsed")] public int ActionsUsed { get; set; }
        [JsonProperty("selectedActions")] public List<CampActionType> SelectedActions { get; set; } = new List<CampActionType>();
        [JsonProperty("routeStops")] public List<RouteStopStatus> RouteStops { get; set; } = new List<RouteStopStatus>();
        [JsonProperty("collectedBadges")] public List<string> CollectedBadges { get; set; } = new List<string>();
        [JsonProperty("banter")] public List<CampBanterLine> Banter { get; set; } = new List<CampBanterLine>();
    }

    /// <summary>
    /// Inter-chapter Journey & Camp Interlude system (B1->B2, B2->B3, B3->B4, B4->B5):
    /// tracks the 5-stop campaign route, reactive 4-hero banter, collected clue/ally badges,
    /// and a strict limit of 2 Camp Actions before marching into the next chapter.
    /// </summary>
    public static class CampInterludeSystem
    {
        public const int DefaultMaxActions = 2;

        private static readonly (int chapter, string regionId, string name)[] RouteStops =
        {
            (1, "tavern", "Altın Kadeh Hanı"),
            (2, "forest", "Fısıldayan Orman"),
            (3, "mines", "Demirçekiç Madenleri"),
            (4, "undercity", "Zümrüt Yeraltı Şehri"),
            (5, "dungeon", "Kızıl Zindan")
        };

        public static CampInterludeState BeginCamp(
            PartyState state,
            int fromChapter,
            int toChapter,
            string nextSceneId,
            List<string> events)
        {
            if (state == null) return null;

            var camp = new CampInterludeState
            {
                FromChapter = fromChapter,
                ToChapter = toChapter,
                TargetSceneId = nextSceneId ?? string.Empty,
                MaxActions = DefaultMaxActions,
                ActionsUsed = 0
            };

            foreach (var stop in RouteStops)
            {
                camp.RouteStops.Add(new RouteStopStatus
                {
                    ChapterNumber = stop.chapter,
                    RegionId = stop.regionId,
                    DisplayName = stop.name,
                    Completed = stop.chapter <= fromChapter,
                    IsNext = stop.chapter == toChapter
                });
            }

            camp.CollectedBadges = BuildCollectedBadges(state);
            camp.Banter = BuildDynamicBanter(state, fromChapter);

            state.ActiveCamp = camp;
            events?.Add($"CAMP_STARTED:B{fromChapter}_TO_B{toChapter}");
            return camp;
        }

        public static bool SelectAction(
            PartyState state,
            CampActionType action,
            string focusTargetCharacterId,
            IRandomProvider rng,
            List<string> events,
            out string message)
        {
            var camp = state?.ActiveCamp;
            if (camp == null)
            {
                message = "Aktif bir kamp molası yok.";
                return false;
            }
            if (camp.ActionsUsed >= camp.MaxActions)
            {
                message = "Kamp aksiyon hakkı doldu (en fazla 2 seçim).";
                return false;
            }
            if (camp.SelectedActions.Contains(action))
            {
                message = "Bu kamp aksiyonu zaten seçildi.";
                return false;
            }

            switch (action)
            {
                case CampActionType.HealAndCleanse:
                    foreach (var c in state.Characters)
                    {
                        if (c.IsPermanentlyOut) continue;
                        c.Hp = Math.Min(c.MaxHp, c.Hp + 6);
                        if (c.Hp > 0 && c.IsDowned)
                        {
                            c.IsDowned = false;
                            c.DownedTurnsRemaining = 0;
                        }
                        foreach (var d in c.ForesightDice)
                        {
                            if (!d.Used && d.Status == ForesightDieStatus.Poisoned)
                                d.Status = ForesightDieStatus.Normal;
                        }
                    }
                    CampaignConsequenceEngine.ApplyVexAcidImmunityOnSulfurOrAsh(state, events);
                    message = "Vex yaraları sardı: hayattaki tüm kahramanlar +6 HP iyileşti ve zehirli zarlar temizlendi.";
                    break;

                case CampActionType.RepairAndUnlock:
                    foreach (var c in state.Characters)
                    {
                        c.WeaponCondition = EquipmentCondition.Intact;
                        c.ArmorCondition = EquipmentCondition.Intact;
                        foreach (var d in c.ForesightDice)
                        {
                            if (!d.Used && d.Status == ForesightDieStatus.Locked)
                            {
                                d.Status = ForesightDieStatus.Normal;
                                d.LockTurnsRemaining = 0;
                            }
                        }
                    }
                    message = "Kael ve Doran ekipmanları onardı: silah/zırhlar sağlamlaştı, tüm kilitli zarlar açıldı.";
                    break;

                case CampActionType.CombineClues:
                    state.CampTacticalBonus += 2;
                    message = "Mira toplanan ipuçlarını birleştirdi: sonraki kritik oylama veya boss fazı için +2 taktik avantajı!";
                    break;

                case CampActionType.WatchAndFocus:
                    ForesightPool.RefreshAllCharacters(state, rng ?? new SystemRandomProvider());
                    var target = !string.IsNullOrEmpty(focusTargetCharacterId)
                        ? state.GetCharacter(focusTargetCharacterId)
                        : state.ActiveCharacter;
                    if (target != null && !target.IsPermanentlyOut)
                    {
                        target.FocusBonus += 1;
                    }
                    message = target != null
                        ? $"Nöbet ve hazırlık tamam: Öngörü Havuzları yenilendi ve {target.Name} +1 Odak kazandı."
                        : "Nöbet ve hazırlık tamam: Öngörü Havuzları yenilendi.";
                    break;

                default:
                    message = "Geçersiz kamp aksiyonu.";
                    return false;
            }

            camp.SelectedActions.Add(action);
            camp.ActionsUsed++;
            events?.Add($"CAMP_ACTION:{action}");
            return true;
        }

        public static string AdvanceFromCamp(
            PartyState state,
            GoldenSliceScenarioData scenario,
            IRandomProvider rng,
            List<string> events)
        {
            var camp = state?.ActiveCamp;
            if (camp == null) return state?.CurrentSceneId ?? string.Empty;

            string chapterTag = $"B{camp.FromChapter}";
            if (!state.Stats.ChaptersCompleted.Contains(chapterTag))
                state.Stats.ChaptersCompleted.Add(chapterTag);

            state.CurrentChapter = camp.ToChapter;
            string resolvedNext = CampaignConsequenceEngine.ResolveDynamicSceneId(state, camp.TargetSceneId, scenario);
            state.ActiveCamp = null;
            events?.Add($"CHAPTER_ADVANCED:{state.CurrentChapter}");
            return resolvedNext;
        }

        private static List<string> BuildCollectedBadges(PartyState state)
        {
            var badges = new List<string>();
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.ClueCouncilPact)) badges.Add("Kanıt: Konsey Antlaşması");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch1SorenBetrayed)) badges.Add("Karar: Soren Teslim Edildi");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch2VaelenAlly)) badges.Add("Müttefik: Vaelen");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.ClueBrokenSeal)) badges.Add("Kanıt: Kırık Mühür");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3DragonsteelBlade)) badges.Add("Silah: Ejderha Çeliği");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3GuildTruth)) badges.Add("Kanıt: Lonca İtirafı");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch3SecretPassage)) badges.Add("Rota: Gizli Alt Tünel");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.ClueCassianBetrayal)) badges.Add("Kanıt: Cassian İhaneti");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CityRebellion)) badges.Add("Müttefik: Zümrüt İsyanı");
            if (CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CassianDefeated)) badges.Add("Zafer: Cassian Devrildi");
            return badges;
        }

        private static List<CampBanterLine> BuildDynamicBanter(PartyState state, int fromChapter)
        {
            bool sorenBetrayed = CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch1SorenBetrayed);
            bool vaelenAlly = CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch2VaelenAlly);
            bool brokkSecret = CampaignConsequenceEngine.HasFlag(state, "brokk_secret_kept");
            bool cassianDefeated = CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CassianDefeated);
            bool cityRevolt = CampaignConsequenceEngine.HasFlag(state, CampaignConsequenceEngine.Ch4CityRebellion);

            if (state.IsCustomParty)
            {
                return BuildCustomPartyBanter(state, fromChapter, sorenBetrayed, vaelenAlly, brokkSecret, cassianDefeated, cityRevolt);
            }

            if (fromChapter == 1 && sorenBetrayed)
            {
                return new List<CampBanterLine>
                {
                    new CampBanterLine { CharacterId = "kael", SpeakerName = "Kael", Line = "Altın kesesi ağır geldi ama vicdanım daha ağır; bir daha silahsız bir çırağı zincire vurmam." },
                    new CampBanterLine { CharacterId = "mira", SpeakerName = "Mira", Line = "Konseyin mührünü kendi ellerimizle ateşin içine attık. Umarım ormandaki rünler bizi affeder." },
                    new CampBanterLine { CharacterId = "doran", SpeakerName = "Doran", Line = "Hayatta kaldık, kâğıt da cepte. Asıl soru şu: Alaric o belgeyi bizi kurtarmak için mi verdi, yem yapmak için mi?" },
                    new CampBanterLine { CharacterId = "vex", SpeakerName = "Vex", Line = "Duyguyla panzehir yapılmaz; Soren'in zehir izi hâlâ parşömen mühründe duruyor." }
                };
            }

            if (fromChapter == 1)
            {
                return new List<CampBanterLine>
                {
                    new CampBanterLine { CharacterId = "kael", SpeakerName = "Kael", Line = "Çırağı kurtardık ama Alaric'in kılıcı arkamızda; ormana hızlı girmemiz şart." },
                    new CampBanterLine { CharacterId = "mira", SpeakerName = "Mira", Line = "Soren'in parşömenindeki damga hâlâ sıcak; Konsey ile Krallık aynı yalanı paylaşıyor." },
                    new CampBanterLine { CharacterId = "doran", SpeakerName = "Doran", Line = "Çamların arasında rüzgâr ters esiyor. Vaelen'in tazıları sabaha kalmaz kokumuzu alır." },
                    new CampBanterLine { CharacterId = "vex", SpeakerName = "Vex", Line = "Ateşi düşük tutun. Soren'in yarasındaki gümüş tozu dumanla bile iz bırakır." }
                };
            }

            if (fromChapter == 2)
            {
                return new List<CampBanterLine>
                {
                    new CampBanterLine { CharacterId = "kael", SpeakerName = "Kael", Line = vaelenAlly ? "Vaelen maskesini indirdi ama ben sırtımı hâlâ çeliğe yaslayarak uyurum." : "Obelisk sustu ama dağdaki duman durmuyor; demir ocaklarında bir ihanet pişiyor." },
                    new CampBanterLine { CharacterId = "mira", SpeakerName = "Mira", Line = "Taş obeliskteki çatlak doğuştan değil; aşağıdan biri kasten zincire darbe indirmiş." },
                    new CampBanterLine { CharacterId = "doran", SpeakerName = "Doran", Line = vaelenAlly ? "Büyü-Avcısının gösterdiği havalandırma yarığı dar ama temiz." : "Kükürt kokusu rüzgârla geliyor; gözümüzü maden kirişlerinden ayırmayalım." },
                    new CampBanterLine { CharacterId = "vex", SpeakerName = "Vex", Line = "Şişelerim azalıyor. Demirçekiç'e inerken herkes nefes bezini hazır tutsun." }
                };
            }

            if (fromChapter == 3)
            {
                return new List<CampBanterLine>
                {
                    new CampBanterLine { CharacterId = "kael", SpeakerName = "Kael", Line = brokkSecret ? "Ejderha çeliği elimi ısıtıyor; Brokk'un sırrını taşıyorsak bu kılıç hakkını vermeli." : "Gerçek Lonca'nın yüzüne çarpıldı; şimdi aşağıda bizi ne bekliyor bakalım." },
                    new CampBanterLine { CharacterId = "mira", SpeakerName = "Mira", Line = brokkSecret ? "Cücelerin kazma izlerini saklamak beni rahatsız ediyor. Bir gün bunun bedeli çıkacak." : "Kırık mühürün rün çizgisi doğrudan Zümrüt Şehir'in köprüsüne uzanıyor." },
                    new CampBanterLine { CharacterId = "doran", SpeakerName = "Doran", Line = "Ak pelerinli şövalyeler genelde en pahalı bıçakları taşır. Sör Cassian'a dikkat." },
                    new CampBanterLine { CharacterId = "vex", SpeakerName = "Vex", Line = "Ciğerlerimdeki kükürt hâlâ geçmedi. Turkuaz sis umarım daha az zehirlidir." }
                };
            }

            // Chapter 4 -> Chapter 5 (before Kızıl Zindan)
            return new List<CampBanterLine>
            {
                new CampBanterLine { CharacterId = "kael", SpeakerName = "Kael", Line = cassianDefeated ? "Cassian'ın güneş broşu kırıldı. Şimdi sıra o kanlı tacın gerçek sahibinde." : "İhanet köprüsünü aştık; Kızıl Zindan'da artık hiçbir kalkan yarım kalmayacak." },
                new CampBanterLine { CharacterId = "mira", SpeakerName = "Mira", Line = "Üç fraksiyon da aynı zinciri gevşetmiş. Vaelgor'un karşısında kılıç kadar hakikat de keskin olacak." },
                new CampBanterLine { CharacterId = "doran", SpeakerName = "Doran", Line = cityRevolt ? "Zümrüt Şehir'in meşaleleri sırtımızı kolluyor; ilk kez yalnız girmiyoruz." : "Bir dost daha arkadan vurdu. Külkanat'ın kapısında kimseyi sorgusuz bırakmayacağım." },
                new CampBanterLine { CharacterId = "vex", SpeakerName = "Vex", Line = "Son panzehirler hazır. Bu gece ya külleri mühürleriz ya da küllerde kalırız." }
            };
        }

        private static List<CampBanterLine> BuildCustomPartyBanter(
            PartyState state,
            int fromChapter,
            bool sorenBetrayed,
            bool vaelenAlly,
            bool brokkSecret,
            bool cassianDefeated,
            bool cityRevolt)
        {
            var lines = new List<CampBanterLine>();
            foreach (var c in state.Characters)
            {
                if (c.IsPermanentlyOut) continue;
                lines.Add(new CampBanterLine
                {
                    CharacterId = c.Id,
                    SpeakerName = c.Name,
                    Line = GetRoleBanterLine(c.Role, fromChapter, sorenBetrayed, vaelenAlly, brokkSecret, cassianDefeated, cityRevolt)
                });
            }
            return lines;
        }

        private static string GetRoleBanterLine(
            HeroRole role,
            int fromChapter,
            bool sorenBetrayed,
            bool vaelenAlly,
            bool brokkSecret,
            bool cassianDefeated,
            bool cityRevolt)
        {
            switch (role)
            {
                case HeroRole.Warrior:
                    if (fromChapter == 1 && sorenBetrayed) return "Altın kesesi ağır geldi ama bir daha silahsız bir çırağı zincire vurmama izin vermeyeceğim.";
                    if (fromChapter == 3 && brokkSecret) return "Ejderha çeliği avucumu ısıtıyor; Brokk'un sırrını taşıyorsak bu kılıç hakkını vermeli.";
                    if (fromChapter >= 4 && cassianDefeated) return "Cassian'ın güneş broşu kırıldı; sıra o kanlı tacın gerçek sahibinde.";
                    return "Kalkanları sıkı tutun. Kül fırtınasında ilk düşen olmamaya kararlıyım.";

                case HeroRole.Mage:
                    if (fromChapter == 1) return sorenBetrayed ? "Konsey mührünü kendi ellerimizle ateşin içine attık; rünler bunu unutmayacak." : "Parşömenin mühür çizgileri eski bir ihaneti fısıldıyor.";
                    if (fromChapter == 2) return "Çatlak obeliskteki enerji doğal değil; aşağıdan biri zincire bilerek vurmuş.";
                    if (fromChapter == 3) return brokkSecret ? "Kazma izlerini gizlemek büyüyü de kirletir." : "Kırık mühürün yankısı doğrudan Zümrüt Şehir'e uzanıyor.";
                    return "Üç fraksiyon aynı zinciri gevşetmiş; Vaelgor'un karşısında hakikat kılıç kadar keskin olacak.";

                case HeroRole.Scout:
                    if (fromChapter == 1) return "Rüzgâr ters esiyor; Vaelen'in tazıları sabaha kalmaz kokumuzu alır.";
                    if (fromChapter == 2) return vaelenAlly ? "Avcının gösterdiği geçit dar ama temiz; yine de tetikte olalım." : "Kükürt kokusu geliyor; gözünüzü tavan kirişlerinden ayırmayın.";
                    if (fromChapter >= 4 && cityRevolt) return "Zümrüt Şehir'in meşaleleri sırtımızı kolluyor; ilk kez yalnız değiliz.";
                    return "Ak pelerinli şövalyeler genelde en pahalı bıçakları taşır. Gölgeleri kontrol edin.";

                case HeroRole.Alchemist:
                    if (fromChapter == 1) return "Duyguyla panzehir yapılmaz; gümüş tozu dumanla bile iz bırakır.";
                    if (fromChapter == 2) return "Şişelerim azalıyor. Demirçekiç'e inerken herkes nefes bezini hazır tutsun.";
                    if (fromChapter == 3) return "Ciğerlerimdeki kükürt hâlâ geçmedi; sis umarım daha az zehirlidir.";
                    return "Son panzehirler hazır. Bu gece ya külleri mühürleriz ya da küllerde kalırız.";

                case HeroRole.Bard:
                    if (fromChapter == 1) return sorenBetrayed ? "Bu gece için yazacağım türkü karanlık olacak; altın, sessizlikten daha ağır çınlar." : "Hanın küllerinden yeni bir efsane doğuyor; kelimelerimiz kılıçtan önce ulaşacak.";
                    if (fromChapter == 2) return vaelenAlly ? "Büyü-Avcısının yüreğinde hâlâ bir çatlak vardı; doğru söz onu açtı." : "Ormanın fısıltıları bile bu şarkının kime yazıldığını soruyor.";
                    if (fromChapter == 3) return "Cüce örsünün ritmi bir ağıt gibiydi; gerçeği saklamak da söylemek de bir şarkı ister.";
                    return cityRevolt ? "Kule çanları şimdi bizim ezgimizle çalıyor; bu şehir artık bizimle yürür!" : "Külkanat'a karşı bile son sözü söyleyecek bir ses mutlaka kalır.";

                case HeroRole.Rogue:
                    if (fromChapter == 1) return sorenBetrayed ? "Hayatta kaldık, belge de cepte. Asıl soru: Alaric bizi kurtardı mı, yem mi yaptı?" : "Kilitli kapıları ve muhafızları geride bıraktık; ceplerimiz boş ama nefesimiz sağlam.";
                    if (fromChapter == 2) return "Tuzaklar amatörceydi; asıl pusu aşağıda, karanlığın içinde bekliyor.";
                    if (fromChapter == 3) return "Brokk'un sırrı pahalı bir koz; doğru anda masaya sürersek kapılar kendiliğinden açılır.";
                    return "İhanet köprüsünde bıçakların yönünü çevirdik; sıradaki kilit Ejderha'nın kendisi.";

                default:
                    return "Ateşi alçak tutun; yol uzun, şafak hâlâ uzakta.";
            }
        }
    }
}
