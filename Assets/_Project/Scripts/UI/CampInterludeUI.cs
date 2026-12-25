using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Inter-chapter Journey & Camp Interlude overlay (B1->B2, B2->B3, B3->B4, B4->B5):
    /// displays the 5-stop campaign route, WorldClock level, collected clues/allies,
    /// dynamic 4-hero banter, max-2 camp action buttons, and "Yola Çık".
    /// </summary>
    public sealed class CampInterludeUI : MonoBehaviour
    {
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private TextMeshProUGUI routeMapText;
        [SerializeField] private TextMeshProUGUI badgesText;
        [SerializeField] private TextMeshProUGUI banterText;
        [SerializeField] private TextMeshProUGUI actionCounterText;
        [SerializeField] private Button healActionBtn;
        [SerializeField] private Button repairActionBtn;
        [SerializeField] private Button cluesActionBtn;
        [SerializeField] private Button watchActionBtn;
        [SerializeField] private Button proceedButton;

        public event Action<CampActionType> OnCampActionSelected;
        public event Action OnAdvanceChapterRequested;

        private void Awake()
        {
            ObsidianTheme.ApplyCrispFont(headerText);
            ObsidianTheme.ApplyCrispFont(routeMapText);
            ObsidianTheme.ApplyCrispFont(badgesText);
            ObsidianTheme.ApplyCrispFont(banterText);
            ObsidianTheme.ApplyCrispFont(actionCounterText);

            if (healActionBtn != null) healActionBtn.onClick.AddListener(() => OnCampActionSelected?.Invoke(CampActionType.HealAndCleanse));
            if (repairActionBtn != null) repairActionBtn.onClick.AddListener(() => OnCampActionSelected?.Invoke(CampActionType.RepairAndUnlock));
            if (cluesActionBtn != null) cluesActionBtn.onClick.AddListener(() => OnCampActionSelected?.Invoke(CampActionType.CombineClues));
            if (watchActionBtn != null) watchActionBtn.onClick.AddListener(() => OnCampActionSelected?.Invoke(CampActionType.WatchAndFocus));
            if (proceedButton != null) proceedButton.onClick.AddListener(() => OnAdvanceChapterRequested?.Invoke());

            if (rootPanel != null) rootPanel.SetActive(false);
        }

        public void Render(PartyState state)
        {
            var camp = state?.ActiveCamp;
            if (camp == null)
            {
                Hide();
                return;
            }

            if (rootPanel != null) rootPanel.SetActive(true);

            if (headerText != null)
            {
                int wc = state.WorldClock != null ? state.WorldClock.CurrentSegments : 0;
                int wcMax = state.WorldClock != null ? state.WorldClock.TotalSegments : 8;
                string stageLabel = CampaignConsequenceEngine.GetWorldClockStageLabel(CampaignConsequenceEngine.GetWorldClockStage(state));
                headerText.text = $"KAMP MOLASI — BÖLÜM {camp.FromChapter} → BÖLÜM {camp.ToChapter}  <size=13><color=#6E1419>• Ejderha'nın Uyanışı {wc}/{wcMax} ({stageLabel})</color></size>";
            }

            if (routeMapText != null)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < camp.RouteStops.Count; i++)
                {
                    var s = camp.RouteStops[i];
                    if (i > 0) sb.Append("  →  ");
                    if (s.IsNext) sb.Append($"<color=#6E1419><b>[{s.DisplayName}]</b></color>");
                    else if (s.Completed) sb.Append($"<color=#166534>✓ {s.DisplayName}</color>");
                    else sb.Append($"<color=#3B2B1E>{s.DisplayName}</color>");
                }
                routeMapText.text = sb.ToString();
            }

            if (badgesText != null)
            {
                badgesText.text = camp.CollectedBadges.Count > 0
                    ? "<b>Toplananlar:</b> " + string.Join("  •  ", camp.CollectedBadges)
                    : "<b>Toplananlar:</b> Henüz önemli bir kanıt veya müttefik yok.";
            }

            if (banterText != null)
            {
                var sb = new StringBuilder();
                foreach (var b in camp.Banter)
                {
                    sb.AppendLine($"<b>{b.SpeakerName}:</b> “{b.Line}”");
                }
                banterText.text = sb.ToString().TrimEnd();
            }

            int remaining = Mathf.Max(0, camp.MaxActions - camp.ActionsUsed);
            if (actionCounterText != null)
            {
                actionCounterText.text = $"Kalan Kamp Aksiyonu: <b>{remaining} / {camp.MaxActions}</b>";
            }

            bool canAct = remaining > 0;
            if (healActionBtn != null) healActionBtn.interactable = canAct && !camp.SelectedActions.Contains(CampActionType.HealAndCleanse);
            if (repairActionBtn != null) repairActionBtn.interactable = canAct && !camp.SelectedActions.Contains(CampActionType.RepairAndUnlock);
            if (cluesActionBtn != null) cluesActionBtn.interactable = canAct && !camp.SelectedActions.Contains(CampActionType.CombineClues);
            if (watchActionBtn != null) watchActionBtn.interactable = canAct && !camp.SelectedActions.Contains(CampActionType.WatchAndFocus);
        }

        public void Hide()
        {
            if (rootPanel != null) rootPanel.SetActive(false);
        }
    }
}
