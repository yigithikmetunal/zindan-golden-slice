using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Bottom-Left Compact 4-Hero Tabletop Grimoire Dock (Kael, Mira, Doran, Vex):
    /// Stitched dark-vellum cards, engraved circular class crests, bronze HP vial bar,
    /// crimson Scar counter, and carved bone d6 pip dice icons (34x34) with hover FX.
    /// </summary>
    public sealed class PartyStripUI : MonoBehaviour
    {
        [SerializeField] private Transform cardsRoot;
        [SerializeField] private GrimoireUiSprites uiSprites;

        private const float LungeDuration = 0.26f;

        private readonly Dictionary<string, RectTransform> _cardRects = new Dictionary<string, RectTransform>();
        private Coroutine _lungeCoroutine;
        private RectTransform _lungeRect;
        private float _lungeBaseY;
        private Quaternion _lungeBaseRot = Quaternion.identity;
        private bool _lungeHasCapturedBase;

        public event Action<string> OnCharacterSelected;
        public event Action<string, string> OnSelfDieSelected;
        public event Action<string, string> OnUnlockDieRequested;
        public event Action<string, string> OnVexCleanseRequested;
        public event Action<string> OnKaelBoostRequested;
        public event Action OnMiraMergeRequested;
        public event Action<string> OnVexReviveRequested;
        public event Action<string, string> OnBardSootheRequested;
        public event Action<string, string> OnRogueFlipRequested;
        public event Action<string, string> OnRogueSplitRequested;

        private void OnDisable()
        {
            StopAttackLunge();
        }

        private void OnDestroy()
        {
            StopAttackLunge();
        }

        public Vector2 GetCharacterScreenPosition(string characterId)
        {
            if (_cardRects.TryGetValue(characterId, out var rect) && rect != null)
            {
                return rect.position;
            }
            return new Vector2(Screen.width * 0.3f, 90f);
        }

        public void PlayAttackLunge(string characterId, float distanceY = 24f, float tiltDeg = 4f)
        {
            StopAttackLunge();
            if (!isActiveAndEnabled || string.IsNullOrEmpty(characterId))
            {
                return;
            }

            if (!_cardRects.TryGetValue(characterId, out var rect) || rect == null)
            {
                return;
            }

            _lungeRect = rect;
            _lungeHasCapturedBase = false;
            _lungeCoroutine = StartCoroutine(AttackLungeRoutine(characterId, rect, distanceY, tiltDeg));
        }

        public void Render(PartyState state, string selectedActorId, string selectedSelfDieId)
        {
            if (cardsRoot == null || state == null) return;
            if (uiSprites == null) uiSprites = GrimoireUiSprites.LoadDefault();

            StopAttackLunge();

            for (int i = cardsRoot.childCount - 1; i >= 0; i--)
                Destroy(cardsRoot.GetChild(i).gameObject);
            _cardRects.Clear();

            var vex = state.Characters.Find(h => h.Role == HeroRole.Alchemist);
            bool vexStanding = vex != null && !vex.IsDowned && !vex.IsPermanentlyOut;

            // Dynamic dock width for 1..5 heroes (no overflow at 5, centered feel at 1)
            if (cardsRoot is RectTransform dockRect)
            {
                int count = Mathf.Clamp(state.Characters.Count, 1, 5);
                dockRect.sizeDelta = new Vector2(count == 1 ? 310f : count == 2 ? 560f : count == 3 ? 780f : count == 4 ? 980f : 1180f, dockRect.sizeDelta.y);
            }

            bool hasActiveThreat = state.ThreatClock != null && state.ThreatClock.CurrentSegments > 0;
            foreach (var c in state.Characters)
            {
                bool isActive = c.Id == selectedActorId;
                CreateHeroCard(c, isActive, selectedSelfDieId, vexStanding, hasActiveThreat);
            }
        }

        private IEnumerator AttackLungeRoutine(string characterId, RectTransform targetRect, float distanceY, float tiltDeg)
        {
            yield return null;

            if (!_cardRects.TryGetValue(characterId, out var rect) || rect == null || rect != targetRect)
            {
                ClearLungeState();
                yield break;
            }

            if (cardsRoot is RectTransform cardsRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardsRect);
            }

            _lungeBaseY = rect.localPosition.y;
            _lungeBaseRot = rect.localRotation;
            _lungeHasCapturedBase = true;

            float elapsed = 0f;
            while (elapsed < LungeDuration)
            {
                if (!_cardRects.TryGetValue(characterId, out rect) || rect == null || rect != targetRect)
                {
                    ClearLungeState();
                    yield break;
                }

                float t = Mathf.Clamp01(elapsed / LungeDuration);
                float factor;
                if (t < 0.35f)
                {
                    float u = t / 0.35f;
                    factor = 1f - (1f - u) * (1f - u);
                }
                else
                {
                    float u = (t - 0.35f) / 0.65f;
                    factor = 1f - (u * u * (3f - 2f * u));
                }

                Vector3 pos = rect.localPosition;
                pos.y = _lungeBaseY + distanceY * factor;
                rect.localPosition = pos;
                rect.localRotation = _lungeBaseRot * Quaternion.Euler(0f, 0f, tiltDeg * factor);

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (_cardRects.TryGetValue(characterId, out rect) && rect != null && rect == targetRect)
            {
                Vector3 pos = rect.localPosition;
                pos.y = _lungeBaseY;
                rect.localPosition = pos;
                rect.localRotation = _lungeBaseRot;
            }

            ClearLungeState();
        }

        private void StopAttackLunge()
        {
            if (_lungeCoroutine != null)
            {
                StopCoroutine(_lungeCoroutine);
                _lungeCoroutine = null;
            }

            if (_lungeHasCapturedBase && _lungeRect != null)
            {
                Vector3 pos = _lungeRect.localPosition;
                pos.y = _lungeBaseY;
                _lungeRect.localPosition = pos;
                _lungeRect.localRotation = _lungeBaseRot;
            }

            ClearLungeState();
        }

        private void ClearLungeState()
        {
            _lungeCoroutine = null;
            _lungeRect = null;
            _lungeHasCapturedBase = false;
        }

        private void CreateHeroCard(CharacterState c, bool isActive, string selectedDieId, bool vexStanding, bool hasActiveThreat)
        {
            var cardGo = new GameObject("HeroCard_" + c.Id);
            cardGo.transform.SetParent(cardsRoot, false);
            var cardRect = cardGo.AddComponent<RectTransform>();
            cardRect.localScale = Vector3.one;
            _cardRects[c.Id] = cardRect;

            var bg = cardGo.AddComponent<Image>();
            if (uiSprites != null && uiSprites.compactCard != null)
            {
                bg.sprite = uiSprites.compactCard;
                bg.type = Image.Type.Sliced;
            }

            if (c.IsPermanentlyOut)
                bg.color = new Color(0.68f, 0.56f, 0.54f, 0.92f);
            else if (c.IsDowned)
                bg.color = new Color(0.94f, 0.76f, 0.74f, 0.96f);
            else if (isActive)
                bg.color = new Color(1.00f, 0.98f, 0.90f, 0.99f);
            else
                bg.color = new Color(0.94f, 0.90f, 0.84f, 0.95f);

            if (isActive)
            {
                var activeOutline = cardGo.AddComponent<Outline>();
                activeOutline.effectDistance = new Vector2(1.6f, -1.6f);
                activeOutline.effectColor = ObsidianTheme.AccentGold;
            }

            var le = cardGo.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = 98f;

            var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 8);
            vlg.spacing = 4f;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;

            var headerBtn = cardGo.AddComponent<Button>();
            string capturedHeroId = c.Id;
            headerBtn.onClick.AddListener(() => OnCharacterSelected?.Invoke(capturedHeroId));

            var fx = cardGo.AddComponent<GrimoireButtonFX>();
            fx.CaptureCurrentAsBase();

            // Row 1: Class Crest + Name & Status
            var topRow = new GameObject("TopRow");
            topRow.transform.SetParent(cardGo.transform, false);
            var trH = topRow.AddComponent<HorizontalLayoutGroup>();
            trH.spacing = 7f;
            trH.childControlHeight = true;
            trH.childControlWidth = true;
            trH.childForceExpandWidth = false;
            trH.childAlignment = TextAnchor.MiddleLeft;
            topRow.AddComponent<LayoutElement>().minHeight = 28f;

            var crestSprite = uiSprites != null ? uiSprites.GetClassCrest(c.Role) : null;
            if (crestSprite != null)
            {
                var crestGo = new GameObject("ClassCrest");
                crestGo.transform.SetParent(topRow.transform, false);
                var crestImg = crestGo.AddComponent<Image>();
                crestImg.sprite = crestSprite;
                crestImg.preserveAspect = true;
                crestImg.raycastTarget = false;
                var cLe = crestGo.AddComponent<LayoutElement>();
                cLe.preferredWidth = 28f;
                cLe.preferredHeight = 28f;
                cLe.flexibleWidth = 0f;
            }

            string statusTag = c.IsPermanentlyOut ? " [SAF DIŞI]"
                : c.IsDowned ? " [YERE]"
                : c.FocusBonus > 0 ? $" [+{c.FocusBonus}]"
                : string.Empty;

            string subTitle = !string.IsNullOrEmpty(c.PlayerLabel) && c.PlayerLabel != "Solo"
                ? $"{c.Title} • {c.PlayerLabel}"
                : c.Title;
            var nameTxt = CreateTmp(
                topRow.transform,
                $"{c.Name.ToUpperInvariant()}{statusTag}\n<size=10><color=#3B2B1E>{subTitle}</color></size>",
                12.5f,
                isActive ? ObsidianTheme.HeadingAccent : ObsidianTheme.TextPrimary,
                FontStyles.Bold);
            nameTxt.richText = true;
            nameTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            if (c.Scars.Count > 0)
            {
                var scarTxt = CreateTmp(topRow.transform, $"İz:{c.Scars.Count}", 10, ObsidianTheme.StatusThreat, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
                var scLe = scarTxt.gameObject.AddComponent<LayoutElement>();
                scLe.preferredWidth = 34f;
                scLe.flexibleWidth = 0f;
            }

            // Row 2: Bronze-Framed Crimson HP Vial Bar
            var hpBarBg = new GameObject("HpBarBg");
            hpBarBg.transform.SetParent(cardGo.transform, false);
            var hpBgImg = hpBarBg.AddComponent<Image>();
            hpBgImg.color = new Color(0.06f, 0.04f, 0.04f, 0.94f);
            hpBgImg.raycastTarget = false;
            hpBarBg.AddComponent<LayoutElement>().minHeight = 14f;

            var hpFillGo = new GameObject("Fill");
            hpFillGo.transform.SetParent(hpBarBg.transform, false);
            var hpFill = hpFillGo.AddComponent<Image>();
            hpFill.color = c.IsDowned ? ObsidianTheme.StatusThreat : ObsidianTheme.AccentCrimson;
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillAmount = c.MaxHp > 0 ? Mathf.Clamp01((float)c.Hp / c.MaxHp) : 0f;
            hpFill.raycastTarget = false;
            Stretch(hpFill.rectTransform, 2f);

            if (uiSprites != null && uiSprites.hpBarFrame != null)
            {
                var frameGo = new GameObject("Frame");
                frameGo.transform.SetParent(hpBarBg.transform, false);
                var frameImg = frameGo.AddComponent<Image>();
                frameImg.sprite = uiSprites.hpBarFrame;
                frameImg.type = Image.Type.Sliced;
                frameImg.raycastTarget = false;
                Stretch(frameImg.rectTransform);
            }

            var hpText = CreateTmp(hpBarBg.transform, $"{c.Hp}/{c.MaxHp}", 10, ObsidianTheme.TextOnDark, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(hpText.rectTransform);

            // Row 3: Carved Bone d6 Pip Dice + Compact Utility Pill
            var diceRow = new GameObject("DiceRow");
            diceRow.transform.SetParent(cardGo.transform, false);
            var hlg = diceRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlHeight = true;
            hlg.childControlWidth = false;
            hlg.childForceExpandWidth = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            diceRow.AddComponent<LayoutElement>().minHeight = 36f;

            foreach (var d in c.ForesightDice)
            {
                bool isLocked = !d.Used && d.Status == ForesightDieStatus.Locked;
                bool isPoison = !d.Used && d.Status == ForesightDieStatus.Poisoned;
                bool isSelected = isActive && d.Id == selectedDieId;

                string capturedDieId = d.Id;
                CreateBoneDieButton(
                    diceRow.transform,
                    d,
                    isLocked,
                    isPoison,
                    isSelected,
                    !d.Used && !c.IsDowned && !c.IsPermanentlyOut,
                    () =>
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
                        CreateCompactPill(diceRow.transform, "+1(-2)", ObsidianTheme.AccentGold, 54f, () => OnKaelBoostRequested?.Invoke(uid));
                    }
                }
                else if (c.Role == HeroRole.Mage)
                {
                    int usableCount = c.ForesightDice.FindAll(d => !d.Used && d.Status != ForesightDieStatus.Locked).Count;
                    if (usableCount >= 2)
                    {
                        CreateCompactPill(diceRow.transform, "Birleş", ObsidianTheme.StatusLocked, 54f, () => OnMiraMergeRequested?.Invoke());
                    }
                }
                else if (c.Role == HeroRole.Bard && hasActiveThreat)
                {
                    var usable = c.ForesightDice.Find(d => !d.Used && d.Status != ForesightDieStatus.Locked);
                    if (usable != null)
                    {
                        string bid = c.Id;
                        string uid = usable.Id;
                        CreateCompactPill(diceRow.transform, "Yatıştır", ObsidianTheme.AccentGold, 56f, () => OnBardSootheRequested?.Invoke(bid, uid));
                    }
                }
                else if (c.Role == HeroRole.Rogue)
                {
                    var usable = c.ForesightDice.Find(d => !d.Used && d.Status != ForesightDieStatus.Locked);
                    if (usable != null)
                    {
                        string rid = c.Id;
                        string uid = usable.Id;
                        CreateCompactPill(diceRow.transform, "Çevir", ObsidianTheme.StatusLocked, 46f, () => OnRogueFlipRequested?.Invoke(rid, uid));
                        if (usable.Value >= 2 && c.ForesightDice.FindAll(d => !d.Used).Count < ForesightPool.MaxRogueDiceCount)
                        {
                            CreateCompactPill(diceRow.transform, "Böl", ObsidianTheme.AccentGold, 36f, () => OnRogueSplitRequested?.Invoke(rid, uid));
                        }
                    }
                }
            }
            else if (c.IsDowned && !c.IsPermanentlyOut && vexStanding)
            {
                CreateCompactPill(diceRow.transform, "Kaldır", ObsidianTheme.StatusFull, 58f, () => OnVexReviveRequested?.Invoke(capturedHeroId));
            }
        }

        private void CreateBoneDieButton(
            Transform parent,
            ForesightDie die,
            bool isLocked,
            bool isPoison,
            bool isSelected,
            bool interactable,
            Action onClick)
        {
            var go = new GameObject("Die_" + die.Id);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.localScale = Vector3.one;

            var img = go.AddComponent<Image>();
            Sprite face = uiSprites != null ? uiSprites.GetD6Face(die.Value) : null;
            if (face != null)
            {
                img.sprite = face;
                img.preserveAspect = true;
            }

            if (die.Used)
                img.color = new Color(0.55f, 0.50f, 0.45f, 0.30f);
            else if (isLocked)
                img.color = new Color(0.55f, 0.85f, 1.00f, 0.98f);
            else if (isPoison)
                img.color = new Color(0.68f, 0.96f, 0.36f, 0.98f);
            else if (isSelected)
                img.color = new Color(1.00f, 0.90f, 0.58f, 1.00f);
            else
                img.color = Color.white;

            if (isSelected)
            {
                var outl = go.AddComponent<Outline>();
                outl.effectDistance = new Vector2(1.8f, -1.8f);
                outl.effectColor = ObsidianTheme.AccentGold;
            }

            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 34f;
            le.preferredHeight = 34f;

            var btn = go.AddComponent<Button>();
            btn.interactable = interactable;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var fx = go.AddComponent<GrimoireButtonFX>();
            fx.CaptureCurrentAsBase();

            // Status micro-badge for Locked / Poisoned / Overload
            string badge = isLocked ? "KİLİT"
                : isPoison ? "ZEHİR"
                : (!die.Used && die.OverloadBonus > 0) ? $"+{die.OverloadBonus}"
                : string.Empty;

            if (!string.IsNullOrEmpty(badge))
            {
                var badgeGo = new GameObject("Badge");
                badgeGo.transform.SetParent(go.transform, false);
                var bBg = badgeGo.AddComponent<Image>();
                bBg.color = new Color(0.05f, 0.04f, 0.04f, 0.88f);
                bBg.raycastTarget = false;
                var bRect = bBg.rectTransform;
                bRect.anchorMin = new Vector2(0f, 0f);
                bRect.anchorMax = new Vector2(1f, 0f);
                bRect.pivot = new Vector2(0.5f, 0f);
                bRect.sizeDelta = new Vector2(8f, 13f);
                bRect.anchoredPosition = Vector2.zero;

                var bTxt = CreateTmp(
                    badgeGo.transform,
                    badge,
                    8.5f,
                    isLocked ? new Color(0.220f, 0.741f, 0.973f, 1f) : isPoison ? new Color(0.639f, 0.902f, 0.208f, 1f) : new Color(0.941f, 0.776f, 0.431f, 1f),
                    FontStyles.Bold,
                    TextAlignmentOptions.Center);
                Stretch(bTxt.rectTransform);
            }
        }

        private void CreateCompactPill(Transform parent, string label, Color tint, float width, Action onClick)
        {
            var go = new GameObject("Pill_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            if (uiSprites != null && uiSprites.slimPill != null)
            {
                img.sprite = uiSprites.slimPill;
                img.type = Image.Type.Sliced;
            }
            img.color = Color.Lerp(new Color(0.92f, 0.88f, 0.82f, 0.96f), tint, 0.28f);

            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 28f;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var fx = go.AddComponent<GrimoireButtonFX>();
            fx.CaptureCurrentAsBase();

            var txt = CreateTmp(go.transform, label, 10, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(txt.rectTransform);
        }

        private static TextMeshProUGUI CreateTmp(
            Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var go = new GameObject("TMP_Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.localScale = Vector3.one;
            ObsidianTheme.ApplyCrispFont(t);
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            rt.localScale = Vector3.one;
        }
    }
}
