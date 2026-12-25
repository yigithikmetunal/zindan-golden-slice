using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core.Combat;

namespace Zindan.UI
{
    /// <summary>
    /// Top-center Boss HP / Shield / Phase Bar + Next Intent Telegraph banner
    /// used during both Chapter 4 (Sör Cassian Bridge Duel) and Chapter 5 (Külkanat Vaelgor).
    /// </summary>
    public sealed class BossHudUI : MonoBehaviour
    {
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private TextMeshProUGUI bossNameText;
        [SerializeField] private TextMeshProUGUI phaseAndProgressText;
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpLabelText;
        [SerializeField] private TextMeshProUGUI intentText;

        private void Awake()
        {
            ObsidianTheme.ApplyCrispFont(bossNameText);
            ObsidianTheme.ApplyCrispFont(phaseAndProgressText);
            ObsidianTheme.ApplyCrispFont(hpLabelText);
            ObsidianTheme.ApplyCrispFont(intentText);
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        public void Render(BossState boss)
        {
            if (boss == null || boss.IsResolved)
            {
                Hide();
                return;
            }

            if (rootPanel != null) rootPanel.SetActive(true);

            if (bossNameText != null)
                bossNameText.text = $"{boss.DisplayName.ToUpperInvariant()}  <size=12><color=#3B2B1E>Tur {boss.RoundNumber}</color></size>";

            if (phaseAndProgressText != null)
            {
                string routes = boss.UnlockSilentSealRoute || boss.UnlockBrokenCrownRoute
                    ? $"  •  Mühür {boss.SealProgress}/{boss.SealGoal}  •  İfşa {boss.ExposeProgress}/{boss.ExposeGoal}"
                    : boss.BossId == BossEncounterEngine.CassianBossId
                        ? $"  •  Tuzak/İsyan {boss.SealProgress}/{boss.SealGoal}"
                        : string.Empty;
                phaseAndProgressText.text = $"{boss.CurrentPhase.Title}{routes}";
            }

            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = boss.MaxHp > 0 ? Mathf.Clamp01((float)boss.CurrentHp / boss.MaxHp) : 0f;
                hpFillImage.color = boss.CurrentPhaseIndex >= 2 ? ObsidianTheme.StatusThreat : ObsidianTheme.AccentCrimson;
            }

            if (hpLabelText != null)
            {
                string shield = boss.ShieldHp > 0 ? $"  (+{boss.ShieldHp} Kalkan)" : string.Empty;
                hpLabelText.text = $"{boss.CurrentHp} / {boss.MaxHp} HP{shield}";
            }

            if (intentText != null)
            {
                if (boss.NextIntent != null)
                {
                    string dis = boss.NextIntent.IsDisrupted ? " [YARILANDI]" : string.Empty;
                    intentText.text = $"◈ SIRADAKİ NİYET: <b>{boss.NextIntent.Title}{dis}</b> — {boss.NextIntent.Description}";
                }
                else
                {
                    intentText.text = string.Empty;
                }
            }
        }

        public void Hide()
        {
            if (rootPanel != null) rootPanel.SetActive(false);
        }
    }
}
