using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Centered D20 Roll Modal + 4-Second Live Ally Assist Rescue Window using crisp TextMeshProUGUI.
    /// </summary>
    public sealed class AssistWindowUI : MonoBehaviour
    {
        public const float AssistWindowSeconds = 4.0f;

        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Outline cardOutline;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI dieValueText;
        [SerializeField] private TextMeshProUGUI mathBreakdownText;
        [SerializeField] private TextMeshProUGUI verdictText;
        [SerializeField] private GameObject assistSectionRoot;
        [SerializeField] private Image countdownBarFill;
        [SerializeField] private TextMeshProUGUI countdownLabel;
        [SerializeField] private Transform assistButtonsRoot;
        [SerializeField] private Button skipOrContinueButton;
        [SerializeField] private TextMeshProUGUI skipOrContinueLabel;

        private Coroutine _activeRoutine;
        private bool _windowActive;
        private float _timeRemaining;

        public bool FastRollEnabled { get; set; }
        public Vector2 DieScreenPosition => dieValueText != null ? (Vector2)dieValueText.rectTransform.position : new Vector2(Screen.width * 0.5f, Screen.height * 0.55f);

        public event Action<string, string> OnAssistDieClicked;
        public event Action OnWindowFinished;

        private void Awake()
        {
            ObsidianTheme.ApplyCrispFont(titleText);
            ObsidianTheme.ApplyCrispFont(dieValueText);
            ObsidianTheme.ApplyCrispFont(mathBreakdownText);
            ObsidianTheme.ApplyCrispFont(verdictText);
            ObsidianTheme.ApplyCrispFont(countdownLabel);
            ObsidianTheme.ApplyCrispFont(skipOrContinueLabel);

            if (skipOrContinueButton != null)
            {
                skipOrContinueButton.onClick.AddListener(HandleSkipOrContinue);
            }
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        public void ShowRoll(PartyState state, PendingRollState roll)
        {
            if (modalRoot == null || roll == null) return;
            modalRoot.SetActive(true);
            if (assistSectionRoot != null) assistSectionRoot.SetActive(false);

            if (titleText != null) titleText.text = $"{roll.Label.ToUpperInvariant()}  •  1d20 (Hedef {roll.FullThreshold}+)";
            if (verdictText != null) verdictText.text = "Zar atılıyor...";
            if (skipOrContinueButton != null) skipOrContinueButton.interactable = false;

            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _activeRoutine = StartCoroutine(AnimateAndRunAssistRoutine(state, roll));
        }

        public void RefreshAfterAssist(PartyState state, PendingRollState roll)
        {
            if (roll == null) return;
            UpdateRollReadout(roll);
            RebuildAssistButtons(state, roll);

            if (roll.CurrentTier == D20OutcomeTier.Full)
            {
                _windowActive = false;
                if (countdownLabel != null) countdownLabel.text = "KURTARILDI! ARKADAŞ YARDIMIYLA TAM BAŞARI!";
                if (countdownBarFill != null)
                {
                    countdownBarFill.fillAmount = 1f;
                    countdownBarFill.color = ObsidianTheme.StatusFull;
                }
                if (skipOrContinueLabel != null) skipOrContinueLabel.text = "Devam Et";
            }
        }

        public void Hide()
        {
            _windowActive = false;
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        private IEnumerator AnimateAndRunAssistRoutine(PartyState state, PendingRollState roll)
        {
            float rollDur = FastRollEnabled ? 0.14f : 0.62f;
            float elapsed = 0f;
            float tick = 0f;

            while (elapsed < rollDur)
            {
                elapsed += Time.unscaledDeltaTime;
                tick += Time.unscaledDeltaTime;
                if (tick >= 0.05f)
                {
                    tick = 0f;
                    if (dieValueText != null) dieValueText.text = UnityEngine.Random.Range(1, 21).ToString();
                }
                yield return null;
            }

            UpdateRollReadout(roll);
            if (skipOrContinueButton != null) skipOrContinueButton.interactable = true;

            if (roll.AssistWindowOpen && roll.CurrentTier != D20OutcomeTier.Full)
            {
                _windowActive = true;
                _timeRemaining = AssistWindowSeconds;
                if (assistSectionRoot != null) assistSectionRoot.SetActive(true);
                if (skipOrContinueLabel != null) skipOrContinueLabel.text = "Pas Geç (Sonucu Onayla)";
                RebuildAssistButtons(state, roll);

                while (_windowActive && _timeRemaining > 0f)
                {
                    _timeRemaining = Mathf.Max(0f, _timeRemaining - Time.unscaledDeltaTime);
                    if (countdownBarFill != null)
                    {
                        countdownBarFill.fillAmount = _timeRemaining / AssistWindowSeconds;
                        countdownBarFill.color = ObsidianTheme.AccentGold;
                    }
                    if (countdownLabel != null)
                    {
                        countdownLabel.text = $"ARKADAŞ YARDIMI PENCERESİ — {_timeRemaining:0.0} sn! Bir Öngörü Zarı yak!";
                    }
                    yield return null;
                }

                if (_windowActive)
                {
                    _windowActive = false;
                    CompleteWindow();
                }
            }
            else
            {
                if (assistSectionRoot != null) assistSectionRoot.SetActive(false);
                if (skipOrContinueLabel != null) skipOrContinueLabel.text = "Devam Et";
            }

            _activeRoutine = null;
        }

        private void UpdateRollReadout(PendingRollState roll)
        {
            if (dieValueText != null) dieValueText.text = roll.RawRoll.ToString();

            string selfStr = roll.SelfForesightBonus > 0 ? $" +Öngörü({roll.SelfForesightBonus})" : string.Empty;
            string assistStr = roll.AssistBonus > 0 ? $" +Assist({roll.AssistBonus})" : string.Empty;
            if (mathBreakdownText != null)
            {
                mathBreakdownText.text = $"Zar: {roll.RawRoll}  Mod: +{roll.BaseModifier}{selfStr}{assistStr}  =  TOPLAM {roll.Total}";
            }

            Color col = roll.CurrentTier == D20OutcomeTier.Full ? ObsidianTheme.StatusFull
                : roll.CurrentTier == D20OutcomeTier.Partial ? ObsidianTheme.StatusPartial
                : ObsidianTheme.StatusThreat;

            if (cardOutline != null) cardOutline.effectColor = col;
            if (verdictText != null)
            {
                verdictText.color = col;
                verdictText.text = roll.CurrentTier == D20OutcomeTier.Full
                    ? $"{roll.FullThreshold}+ TAM BAŞARI (BEDELSİZ)"
                    : roll.CurrentTier == D20OutcomeTier.Partial
                        ? $"10–{roll.FullThreshold - 1} BEDELLİ BAŞARI (Tehdit +1)"
                        : "≤9 BAŞARISIZLIK (Ağır Darbe & Tehdit +2)";
            }
        }

        private void RebuildAssistButtons(PartyState state, PendingRollState roll)
        {
            if (assistButtonsRoot == null || state == null) return;
            for (int i = assistButtonsRoot.childCount - 1; i >= 0; i--)
                Destroy(assistButtonsRoot.GetChild(i).gameObject);

            if (roll.CurrentTier == D20OutcomeTier.Full) return;

            foreach (var ally in state.Characters)
            {
                if (ally.Id == roll.ActorId || ally.IsDowned || ally.IsPermanentlyOut) continue;
                foreach (var die in ally.ForesightDice)
                {
                    if (die.Used || die.Status == ForesightDieStatus.Locked) continue;

                    int previewTotal = roll.Total + die.Value + die.OverloadBonus;
                    bool rescues = previewTotal >= roll.FullThreshold;
                    string poisonWarn = die.Status == ForesightDieStatus.Poisoned ? " [ZEHİR]" : string.Empty;
                    string label = $"{ally.Name} +{die.Value + die.OverloadBonus}{poisonWarn} (→{previewTotal})";

                    string hid = ally.Id;
                    string did = die.Id;

                    var go = new GameObject("AssistBtn_" + hid + "_" + did);
                    go.transform.SetParent(assistButtonsRoot, false);
                    var bg = go.AddComponent<Image>();
                    bg.color = rescues ? new Color(0.16f, 0.25f, 0.16f, 0.96f) : ObsidianTheme.BgElevated;

                    var outl = go.AddComponent<Outline>();
                    outl.effectDistance = new Vector2(1.4f, -1.4f);
                    outl.effectColor = rescues ? ObsidianTheme.StatusFull : ObsidianTheme.AccentGold;

                    var le = go.AddComponent<LayoutElement>();
                    le.minHeight = 38f;
                    le.preferredWidth = 185f;

                    var btn = go.AddComponent<Button>();
                    btn.onClick.AddListener(() => OnAssistDieClicked?.Invoke(hid, did));

                    var txtGo = new GameObject("Label");
                    txtGo.transform.SetParent(go.transform, false);
                    var txt = txtGo.AddComponent<TextMeshProUGUI>();
                    ObsidianTheme.ApplyCrispFont(txt);
                    txt.fontSize = 13;
                    txt.fontStyle = FontStyles.Bold;
                    txt.color = ObsidianTheme.TextPrimary;
                    txt.alignment = TextAlignmentOptions.Center;
                    txt.text = label;
                    txt.raycastTarget = false;
                    var rt = txt.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }
        }

        private void HandleSkipOrContinue()
        {
            _windowActive = false;
            CompleteWindow();
        }

        private void CompleteWindow()
        {
            Hide();
            OnWindowFinished?.Invoke();
        }
    }
}
