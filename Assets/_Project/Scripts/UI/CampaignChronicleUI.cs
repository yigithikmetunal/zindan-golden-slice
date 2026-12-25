using System;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Full 5-Chapter Campaign Chronicle screen presented upon reaching any of the 4 Grand Endings
    /// (Küllerin Efendisi, Kırık Tacın Hesabı, Sessiz Mühür, Kül Çağı):
    /// shows ending card, dynamic title, WorldClock final level, vote history across 5 chapters,
    /// allies & clues, total Assists + top lifesaver hero, Permanent Scars, and "Yeni Sefer Başlat".
    /// </summary>
    public sealed class CampaignChronicleUI : MonoBehaviour
    {
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private TextMeshProUGUI endingTitleText;
        [SerializeField] private TextMeshProUGUI dynamicTitleText;
        [SerializeField] private TextMeshProUGUI epilogueText;
        [SerializeField] private TextMeshProUGUI chronicleDetailsText;
        [SerializeField] private Button restartCampaignButton;

        public event Action OnRestartCampaignRequested;

        private void Awake()
        {
            ObsidianTheme.ApplyCrispFont(endingTitleText);
            ObsidianTheme.ApplyCrispFont(dynamicTitleText);
            ObsidianTheme.ApplyCrispFont(epilogueText);
            ObsidianTheme.ApplyCrispFont(chronicleDetailsText);

            if (restartCampaignButton != null)
                restartCampaignButton.onClick.AddListener(() => OnRestartCampaignRequested?.Invoke());

            if (rootPanel != null) rootPanel.SetActive(false);
        }

        public void Show(PartyState state, GoldenSliceSceneData endingScene)
        {
            if (rootPanel != null) rootPanel.SetActive(true);

            string endingName = endingScene != null ? endingScene.Title : (state?.EndingId ?? "Sefer Sonu");
            if (endingTitleText != null)
                endingTitleText.text = $"SEFER KRONİĞİ — {endingName.ToUpperInvariant()}";

            if (dynamicTitleText != null)
                dynamicTitleText.text = $"Kazanılan Unvan: {ComputeHeroTitle(state)}";

            if (epilogueText != null && endingScene != null)
                epilogueText.text = $"{endingScene.Atmosphere}\n\n<b><i>{endingScene.Dilemma}</i></b>";

            if (chronicleDetailsText != null && state != null)
            {
                var sb = new StringBuilder();
                var st = state.Stats;
                int wc = state.WorldClock != null ? state.WorldClock.CurrentSegments : 0;
                int wcMax = state.WorldClock != null ? state.WorldClock.TotalSegments : 8;
                sb.AppendLine($"<b>DÜNYA SAATİ:</b> Ejderha'nın Uyanışı {wc}/{wcMax}  •  <b>ZARLAR:</b> Tam {st.FullSuccesses} / Bedelli {st.PartialSuccesses} / Fail {st.Failures} (Nat20: {st.Nat20Count}, Nat1: {st.Nat1Count})");

                // Top lifesaver (MVP Assist hero)
                var topHelper = st.Assists
                    .GroupBy(a => a.HelperName)
                    .OrderByDescending(g => g.Count())
                    .FirstOrDefault();
                string mvpStr = topHelper != null ? $"{topHelper.Key} ({topHelper.Count()} kurtarma)" : "Yok";
                sb.AppendLine($"<b>ARKADAŞ YARDIMLARI (ASSIST):</b> Toplam {st.Assists.Count}  •  <b>En Çok Can Kurtaran:</b> {mvpStr}");

                if (st.VoteHistory.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("<b>KRİTİK OYLAMALAR:</b>");
                    foreach (var v in st.VoteHistory.Take(6))
                        sb.AppendLine($"• {v}");
                }

                sb.AppendLine();
                sb.AppendLine($"<b>TOPLANAN KANITLAR ({state.Clues.Count}):</b> " + (state.Clues.Count > 0 ? string.Join(", ", state.Clues) : "Yok"));

                sb.AppendLine("<b>ALINAN KALICI İZLER:</b>");
                bool anyScar = false;
                foreach (var c in state.Characters)
                {
                    if (c.Scars.Count > 0)
                    {
                        anyScar = true;
                        var names = c.Scars.Select(id => ScarManager.GetScar(id)?.Name ?? id);
                        sb.AppendLine($"• {c.Name}: {string.Join(", ", names)}");
                    }
                }
                if (!anyScar) sb.AppendLine("• Parti bu 5 bölümlük seferi hiç iz almadan tamamladı!");

                chronicleDetailsText.text = sb.ToString();
            }
        }

        public void Hide()
        {
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        private static string ComputeHeroTitle(PartyState state)
        {
            if (state == null) return "Kül Yolcuları";
            if (state.EndingId == CampaignConsequenceEngine.AgeOfAshEndingId) return "Kül Çağı'nın Düşen Gölgeleri";
            if (state.EndingId == "broken_crown") return "Kırık Tacın Tanıkları";
            if (state.EndingId == "silent_seal") return "Sessiz Mührün Bekçileri";
            int totalScars = state.Characters.Sum(c => c.Scars.Count);
            if (totalScars >= 3) return "Yaralı Efsaneler";
            if (state.Stats.Assists.Count >= 3) return "Kaderi Paylaşan Yoldaşlar";
            return "Küllerin Efendileri";
        }
    }
}
