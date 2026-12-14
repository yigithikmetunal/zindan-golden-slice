using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Bottom 4-Character Party Strip (Kael, Mira, Doran, Vex) using crisp TextMeshProUGUI:
    /// Displays HP bar, Permanent Scar count, active turn gold highlight,
    /// per-character 2x d6 Foresight Dice (Normal / Ice-Blue Locked / Acid-Green Poisoned),
    /// and quick class manipulation controls.
    /// </summary>
    public sealed class PartyStripUI : MonoBehaviour
    {
        [SerializeField] private Transform cardsRoot;

        private readonly Dictionary<string, RectTransform> _cardRects = new Dictionary<string, RectTransform>();

        public event Action<string> OnCharacterSelected;
        public event Action<string, string> OnSelfDieSelected;
        public event Action<string, string> OnUnlockDieRequested;
        public event Action<string, string> OnVexCleanseRequested;
        public event Action<string> OnKaelBoostRequested;
        public event Action OnMiraMergeRequested;
        public event Action<string> OnVexReviveRequested;

        public Vector2 GetCharacterScreenPosition(string characterId)
        {
            if (_cardRects.TryGetValue(characterId, out var rect) && rect != null)
            {
                return rect.position;
            }
            return new Vector2(Screen.width * 0.5f, 100f);
        }

        public void Render(PartyState state, string selectedActorId, string selectedSelfDieId)
        {
            if (cardsRoot == null || state == null) return;
            for (int i = cardsRoot.childCount - 1; i >= 0; i--)
                Destroy(cardsRoot.GetChild(i).gameObject);
            _cardRects.Clear();

            var vex = state.GetCharacter("vex");
            bool vexStanding = vex != null && !vex.IsDowned && !vex.IsPermanentlyOut;

            foreach (var c in state.Characters)
            {
                bool isActive = c.Id == selectedActorId;
                CreateHeroCard(c, isActive, selectedSelfDieId, vexStanding);
            }
        }

        private void CreateHeroCard(CharacterState c, bool isActive, string selectedDieId, bool vexStanding)
        {
            var cardGo = new GameObject("HeroCard_" + c.Id);
            cardGo.transform.SetParent(cardsRoot, false);
            var cardRect = cardGo.AddComponent<RectTransform>();
            _cardRects[c.Id] = cardRect;

            var bg = cardGo.AddComponent<Image>();
            bg.color = c.IsPermanentlyOut
                ? new Color(0.14f, 0.06f, 0.07f, 0.88f)
                : isActive ? ObsidianTheme.BgElevated : ObsidianTheme.BgSurface;

            var outline = cardGo.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            outline.effectColor = c.IsDowned
                ? ObsidianTheme.StatusThreat
                : isActive ? ObsidianTheme.AccentGold : ObsidianTheme.BorderGold;

            var le = cardGo.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = 112f;

            var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 8);
            vlg.spacing = 4f;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;

            var headerBtn = cardGo.AddComponent<Button>();
            string capturedHeroId = c.Id;
            headerBtn.onClick.AddListener(() => OnCharacterSelected?.Invoke(capturedHeroId));

            string statusTag = c.IsPermanentlyOut ? " [SAF DIŞI]"
                : c.IsDowned ? " [YERE SERİLDİ]"
                : c.FocusBonus > 0 ? $" [+{c.FocusBonus} ODAK]"
                : string.Empty;
            string scarTag = c.Scars.Count > 0 ? $"  •  İz:{c.Scars.Count}" : string.Empty;

            CreateTmp(cardGo.transform, $"{c.Name.ToUpperInvariant()} — {c.Title}{statusTag}", 14,
                isActive ? ObsidianTheme.AccentGold : ObsidianTheme.TextPrimary, FontStyles.Bold);

            // HP Bar
            var hpBarBg = new GameObject("HpBarBg");
            hpBarBg.transform.SetParent(cardGo.transform, false);
            var hpBgImg = hpBarBg.AddComponent<Image>();
            hpBgImg.color = new Color(0.05f, 0.04f, 0.06f, 0.9f);
            var hpLe = hpBarBg.AddComponent<LayoutElement>();
            hpLe.minHeight = 18f;

            var hpFillGo = new GameObject("Fill");
            hpFillGo.transform.SetParent(hpBarBg.transform, false);
            var hpFill = hpFillGo.AddComponent<Image>();
            hpFill.color = c.IsDowned ? ObsidianTheme.StatusThreat : ObsidianTheme.AccentCrimson;
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillAmount = c.MaxHp > 0 ? Mathf.Clamp01((float)c.Hp / c.MaxHp) : 0f;
            Stretch(hpFill.rectTransform);

            var hpText = CreateTmp(hpBarBg.transform, $"HP {c.Hp}/{c.MaxHp}{scarTag}", 11, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(hpText.rectTransform);

            // Foresight Dice Row
            var diceRow = new GameObject("DiceRow");
            diceRow.transform.SetParent(cardGo.transform, false);
            var hlg = diceRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlHeight = true;
            hlg.childControlWidth = false;
            hlg.childForceExpandWidth = false;
            var drLe = diceRow.AddComponent<LayoutElement>();
            drLe.minHeight = 34f;

            foreach (var d in c.ForesightDice)
            {
                bool isLocked = !d.Used && d.Status == ForesightDieStatus.Locked;
                bool isPoison = !d.Used && d.Status == ForesightDieStatus.Poisoned;
                bool isSelected = isActive && d.Id == selectedDieId;

                string lbl = d.Used ? "—"
                    : isLocked ? $"KİLİT +{d.Value}"
                    : isPoison ? $"ZEHİR +{d.Value}"
                    : d.OverloadBonus > 0 ? $"+{d.Value + d.OverloadBonus}*"
                    : $"+{d.Value}";

                Color border = d.Used ? ObsidianTheme.TextMuted
                    : isLocked ? ObsidianTheme.StatusLocked
                    : isPoison ? ObsidianTheme.StatusPoison
                    : isSelected ? ObsidianTheme.AccentGold
                    : ObsidianTheme.BorderGold;

                string capturedDieId = d.Id;
                CreateMiniButton(diceRow.transform, lbl, !d.Used && !c.IsDowned && !c.IsPermanentlyOut, border, isLocked || isPoison ? 84f : 50f, () =>
                {
                    if (isLocked) OnUnlockDieRequested?.Invoke(capturedHeroId, capturedDieId);
                    else if (isPoison && vexStanding) OnVexCleanseRequested?.Invoke(capturedHeroId, capturedDieId);
                    else OnSelfDieSelected?.Invoke(capturedHeroId, capturedDieId);
                });
            }

            if (!c.IsDowned && !c.IsPermanentlyOut)
            {
                if (c.Role == HeroRole.Warrior && c.Hp > 2)
                {
                    var usable = c.ForesightDice.Find(d => !d.Used && d.Status != ForesightDieStatus.Locked && d.Value < 6);
                    if (usable != null)
                    {
                        string uid = usable.Id;
                        CreateMiniButton(diceRow.transform, "+1(-2HP)", true, ObsidianTheme.AccentGold, 76f, () => OnKaelBoostRequested?.Invoke(uid));
                    }
                }
                else if (c.Role == HeroRole.Mage)
                {
                    int usableCount = c.ForesightDice.FindAll(d => !d.Used && d.Status != ForesightDieStatus.Locked).Count;
                    if (usableCount >= 2)
                    {
                        CreateMiniButton(diceRow.transform, "Birleştir", true, ObsidianTheme.StatusLocked, 72f, () => OnMiraMergeRequested?.Invoke());
                    }
                }
            }
            else if (c.IsDowned && !c.IsPermanentlyOut && vexStanding)
            {
                CreateMiniButton(diceRow.transform, "Vex Kaldır", true, ObsidianTheme.StatusFull, 86f, () => OnVexReviveRequested?.Invoke(capturedHeroId));
            }
        }

        private static TextMeshProUGUI CreateTmp(Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var go = new GameObject("TMP_Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            ObsidianTheme.ApplyCrispFont(t);
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        private static void CreateMiniButton(Transform parent, string label, bool interactable, Color borderColor, float width, Action onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = ObsidianTheme.BgVoid;
            var outline = go.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.effectColor = borderColor;
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minHeight = 30f;

            var btn = go.AddComponent<Button>();
            btn.interactable = interactable;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateTmp(go.transform, label, 12, interactable ? ObsidianTheme.TextPrimary : ObsidianTheme.TextMuted, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(txt.rectTransform);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
