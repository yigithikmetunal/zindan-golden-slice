using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Mini Campaign Chronicle overlay triggered upon reaching any of the 3 Golden Slice endings,
    /// using crisp TextMeshProUGUI.
    /// </summary>
    public sealed class GoldenSliceSummaryUI : MonoBehaviour
    {
        [SerializeField] private GameObject summaryRoot;
        [SerializeField] private TextMeshProUGUI endingTitleText;
        [SerializeField] private TextMeshProUGUI epilogueText;
        [SerializeField] private TextMeshProUGUI statsAndAssistsText;
        [SerializeField] private Button replayButton;

        public event Action OnReplayRequested;

        private void Awake()
        {
            ObsidianTheme.ApplyCrispFont(endingTitleText);
            ObsidianTheme.ApplyCrispFont(epilogueText);
            ObsidianTheme.ApplyCrispFont(statsAndAssistsText);

            if (replayButton != null)
                replayButton.onClick.AddListener(() => OnReplayRequested?.Invoke());
            if (summaryRoot != null)
                summaryRoot.SetActive(false);
        }

        public void Show(PartyState state, GoldenSliceSceneData endingScene)
        {
            if (summaryRoot != null) summaryRoot.SetActive(true);

            if (endingTitleText != null)
            {
                endingTitleText.text = endingScene != null
                    ? $"KÜL GECESİ SONA ERDİ — {endingScene.Title.ToUpperInvariant()}"
                    : "KÜL GECESİ SONA ERDİ";
            }

            if (epilogueText != null && endingScene != null)
            {
                epilogueText.text = $"{endingScene.Atmosphere}\n\n{endingScene.Dilemma}";
            }

            if (statsAndAssistsText != null && state != null)
            {
                var sb = new StringBuilder();
                var st = state.Stats;
                sb.AppendLine($"ZAR DAĞILIMI: Tam Başarı {st.FullSuccesses}  •  Bedelli {st.PartialSuccesses}  •  Başarısız {st.Failures}  (Nat20: {st.Nat20Count}, Nat1: {st.Nat1Count})");
                string clockLabel = state.ThreatClock != null ? state.ThreatClock.Name.ToUpperInvariant() : "TEHDİT SAATİ";
                sb.AppendLine($"{clockLabel}: {state.ThreatClock.CurrentSegments}/{state.ThreatClock.TotalSegments}  •  MOD: {state.PlayMode}");
                sb.AppendLine();

                sb.AppendLine($"ARKADAŞ YARDIMLARI (ASSIST — {st.Assists.Count} kez):");
                if (st.Assists.Count == 0)
                    sb.AppendLine("• Bu gece kimse Öngörü Zarıyla kurtarma yapmadı.");
                else
                {
                    foreach (var a in st.Assists)
                    {
                        var target = state.GetCharacter(a.ActorId);
                        sb.AppendLine($"• {a.HelperName} → {target?.Name ?? a.ActorId} (+{a.BonusValue} Öngörü Zarı)");
                    }
                }

                sb.AppendLine();
                sb.AppendLine("ALINAN KALICI İZLER:");
                bool anyScar = false;
                foreach (var c in state.Characters)
                {
                    if (c.Scars.Count > 0)
                    {
                        anyScar = true;
                        sb.AppendLine($"• {c.Name}: {string.Join(", ", c.Scars)}");
                    }
                }
                if (!anyScar) sb.AppendLine("• Parti bu geceyi kalıcı bir iz almadan atlattı.");

                statsAndAssistsText.text = sb.ToString();
            }
        }

        public void Hide()
        {
            if (summaryRoot != null) summaryRoot.SetActive(false);
        }
    }
}
