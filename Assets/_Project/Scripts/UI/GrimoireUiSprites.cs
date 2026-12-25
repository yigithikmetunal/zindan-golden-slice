using UnityEngine;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Registry of procedural Tabletop Grimoire UI sprites (charred parchment 9-slices,
    /// crimson wax seal, engraved threat dial, faceted d20 medallion, carved bone d6 pip faces,
    /// HP vial frame, and circular class crests).
    /// </summary>
    [CreateAssetMenu(fileName = "GrimoireUiSprites", menuName = "Zindan/UI/Grimoire UI Sprites")]
    public sealed class GrimoireUiSprites : ScriptableObject
    {
        [Header("9-Sliced Parchment & Leather Surfaces")]
        public Sprite parchmentPanel;
        public Sprite compactCard;
        public Sprite buttonBanner;
        public Sprite slimPill;
        public Sprite hpBarFrame;

        [Header("Ornaments & Dials")]
        public Sprite waxSeal;
        public Sprite clockDial;
        public Sprite clockFill;
        public Sprite d20Medallion;

        [Header("Carved Bone d6 Faces (Index 0 = 1 ... Index 5 = 6)")]
        public Sprite[] d6Faces = new Sprite[6];

        [Header("Class Crests")]
        public Sprite crestWarrior;
        public Sprite crestMage;
        public Sprite crestScout;
        public Sprite crestAlchemist;
        public Sprite crestBard;
        public Sprite crestRogue;

        public Sprite GetD6Face(int value)
        {
            if (d6Faces == null || d6Faces.Length == 0) return null;
            int idx = Mathf.Clamp(value, 1, 6) - 1;
            return idx < d6Faces.Length ? d6Faces[idx] : null;
        }

        public Sprite GetClassCrest(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Warrior: return crestWarrior;
                case HeroRole.Mage: return crestMage;
                case HeroRole.Scout: return crestScout;
                case HeroRole.Alchemist: return crestAlchemist;
                case HeroRole.Bard: return crestBard != null ? crestBard : crestMage;
                case HeroRole.Rogue: return crestRogue != null ? crestRogue : crestScout;
                default: return crestWarrior;
            }
        }

        public static GrimoireUiSprites LoadDefault()
        {
            return Resources.Load<GrimoireUiSprites>("GrimoireUiSprites");
        }
    }
}
