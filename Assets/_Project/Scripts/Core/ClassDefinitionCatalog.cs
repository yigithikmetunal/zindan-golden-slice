using System;
using System.Collections.Generic;
using System.Linq;

namespace Zindan.Core
{
    public sealed class ClassDefinition
    {
        public CharacterClassType ClassType { get; }
        public HeroRole Role => (HeroRole)ClassType;
        public string DisplayName { get; }
        public string ShortTag { get; }
        public int BaseHp { get; }
        public int BaseModifier { get; }
        public string ManipulationSummary { get; }
        public string StorySpecialty { get; }
        public string SignatureScarId { get; }
        public string SignatureScarName { get; }
        public string AccentHex { get; }
        public IReadOnlyList<string> DefaultNames { get; }
        public IReadOnlyList<string> PortraitIds { get; }

        public ClassDefinition(
            CharacterClassType classType,
            string displayName,
            string shortTag,
            int baseHp,
            int baseModifier,
            string manipulationSummary,
            string storySpecialty,
            string signatureScarId,
            string signatureScarName,
            string accentHex,
            string[] defaultNames,
            string[] portraitIds)
        {
            ClassType = classType;
            DisplayName = displayName;
            ShortTag = shortTag;
            BaseHp = baseHp;
            BaseModifier = baseModifier;
            ManipulationSummary = manipulationSummary;
            StorySpecialty = storySpecialty;
            SignatureScarId = signatureScarId;
            SignatureScarName = signatureScarName;
            AccentHex = accentHex;
            DefaultNames = defaultNames;
            PortraitIds = portraitIds;
        }
    }

    /// <summary>
    /// Central pure C# registry of all 6 playable character classes, default gothic names,
    /// portrait variant IDs, and tactical party synergy summaries.
    /// </summary>
    public static class ClassDefinitionCatalog
    {
        public const int MinPartySize = 1;
        public const int MaxPartySize = 5;
        public const int SoloBonusHp = 6;

        public static readonly IReadOnlyList<ClassDefinition> All = new List<ClassDefinition>
        {
            new ClassDefinition(
                CharacterClassType.Warrior,
                "Savaşçı",
                "Ön Saf & Kalkan",
                24,
                2,
                "Can feda ederek Öngörü Zarını +1/+2 artırır; çatışmada yaralı arkadaşının hasarını üstlenir (GuardAlly).",
                "Ağır çatışma, kalkan hattı ve Ejderha Çeliği düelloları.",
                "scar_deep_burn",
                "Derin Yanık",
                "#C8413E",
                new[] { "Kael", "Demir", "Borin", "Tarkan", "Sera" },
                new[] { "warrior_01", "warrior_02" }),

            new ClassDefinition(
                CharacterClassType.Mage,
                "Büyücü",
                "Rün & Gizem",
                18,
                2,
                "İki Öngörü Zarını birleştirir (Merge) veya tek zarı Aşırı Yükle (Overcharge) güçlendirir.",
                "Parşömen çözme, obelisk rünleri ve mühür bağlama ritüelleri.",
                "scar_rune_echo",
                "Rün Yankısı",
                "#5CA8E6",
                new[] { "Mira", "Elara", "Soren", "Nyx", "Caelen" },
                new[] { "mage_01", "mage_02" }),

            new ClassDefinition(
                CharacterClassType.Scout,
                "Gözcü / Okçu",
                "Keşif & Pusu",
                20,
                2,
                "Keşif ve yalan kontrollerinde doğal +1 avantaj kazanır; kilitli zarı yalnızca 1 HP ödeyerek açar.",
                "İz sürme, pusu sezme, gizli geçitler ve ihanet kanıtları.",
                "scar_paranoia",
                "Paranoya",
                "#B9B08A",
                new[] { "Doran", "Bozkurt", "Lina", "Arel", "Kuzgun" },
                new[] { "scout_01", "scout_02" }),

            new ClassDefinition(
                CharacterClassType.Alchemist,
                "Simyacı",
                "Şifa & Zehir",
                20,
                2,
                "Zehirli Öngörü Zarlarını temizler, ekibi iyileştirir ve yere serilen (Downed) yoldaşı ayağa kaldırır.",
                "Zehir analizi, kükürt/kül direnci ve sahra tedavisi.",
                "scar_acid_mark",
                "Asit İzi",
                "#84CC16",
                new[] { "Vex", "Sila", "Koray", "Maren", "Zehra" },
                new[] { "alchemist_01", "alchemist_02" }),

            new ClassDefinition(
                CharacterClassType.Bard,
                "Ozan",
                "Diplomasi & Moral",
                19,
                2,
                "Bir Öngörü Zarı yakarak aktif Tehdit Saatini -1 geri çeker (SootheClock); ikna ve oylamalarda +2 etki sağlar.",
                "Alaric/Vaelen müzakeresi, Brokk pazarlığı ve Zümrüt şehir ayaklanması.",
                "scar_hoarse_echo",
                "Kısık Yankı",
                "#E0A84C",
                new[] { "Oran", "Efsun", "Lir", "Ayla", "Tuna" },
                new[] { "bard_01", "bard_02" }),

            new ClassDefinition(
                CharacterClassType.Rogue,
                "Gölge Hırsızı",
                "Sızma & Manipülasyon",
                19,
                2,
                "Bir Öngörü Zarını ters çevirir (7 - değer) veya yüksek zarı iki küçük zara böler (SplitDie).",
                "Blöf, kilit kırma, köprü pususunu tersine çevirme ve gizli sızma.",
                "scar_shadow_wound",
                "Gölge Yara",
                "#9B6BFF",
                new[] { "Gölge", "Karan", "Sarp", "Maya", "Vural" },
                new[] { "rogue_01", "rogue_02" })
        };

        public static ClassDefinition Get(CharacterClassType classType)
        {
            return All.FirstOrDefault(d => d.ClassType == classType) ?? All[0];
        }

        public static ClassDefinition Get(HeroRole role)
        {
            return Get((CharacterClassType)role);
        }

        public static string GetDefaultName(CharacterClassType classType, int seedIndex)
        {
            var def = Get(classType);
            int idx = Math.Abs(seedIndex) % def.DefaultNames.Count;
            return def.DefaultNames[idx];
        }

        public static string GetDefaultPortraitId(CharacterClassType classType, int variantIndex = 0)
        {
            var def = Get(classType);
            int idx = Math.Abs(variantIndex) % def.PortraitIds.Count;
            return def.PortraitIds[idx];
        }

        public static string BuildPartySynergySummary(IEnumerable<CharacterClassType> classes)
        {
            var list = classes?.ToList() ?? new List<CharacterClassType>();
            if (list.Count == 0) return "Henüz karakter seçilmedi.";

            bool hasFrontline = list.Contains(CharacterClassType.Warrior);
            bool hasArcane = list.Contains(CharacterClassType.Mage);
            bool hasHeal = list.Contains(CharacterClassType.Alchemist);
            bool hasControl = list.Contains(CharacterClassType.Scout)
                              || list.Contains(CharacterClassType.Rogue)
                              || list.Contains(CharacterClassType.Bard);

            var parts = new List<string>
            {
                $"Ön Saf: {(hasFrontline ? "Var" : "Eksik")}",
                $"Gizem: {(hasArcane ? "Var" : "Eksik")}",
                $"Keşif/İkna: {(hasControl ? "Var" : "Eksik")}",
                $"Şifa: {(hasHeal ? "Var" : "Eksik")}"
            };

            string suffix = (!hasHeal || !hasFrontline)
                ? " — Dikkatli Oyna!"
                : list.Count == 1
                    ? " — Tek Kişilik Solo Avantajı (+6 HP, 3×d6)"
                    : " — Dengeli Ekip!";

            return string.Join("  |  ", parts) + suffix;
        }
    }
}
