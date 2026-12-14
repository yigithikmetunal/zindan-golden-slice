using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Audio;
using Zindan.Core;
using Zindan.Stage;

namespace Zindan.UI
{
    /// <summary>
    /// End-to-end Golden Slice ("Kül Gecesi — Altın Kadeh Hanı") session coordinator using crisp TextMeshProUGUI.
    /// Executes every action through JSON-serializable IGameCommand + CommandProcessor,
    /// supporting both Solo and 4-Player Hotseat play modes cleanly.
    /// </summary>
    public sealed class GoldenSliceController : MonoBehaviour
    {
        [Header("Stage & Audio")]
        [SerializeField] private NpcStagePresenter npcPresenter;
        [SerializeField] private GameJuiceController juiceController;
        [SerializeField] private GoldenSliceAudioManager audioManager;

        [Header("Top-Left HUD (Threat Clock + Controls)")]
        [SerializeField] private Image clockRadialFill;
        [SerializeField] private TextMeshProUGUI clockValueText;
        [SerializeField] private Button modeToggleButton;
        [SerializeField] private TextMeshProUGUI modeToggleLabel;
        [SerializeField] private Button fastRollToggleButton;
        [SerializeField] private TextMeshProUGUI fastRollToggleLabel;
        [SerializeField] private Button stanceAggressiveBtn;
        [SerializeField] private Button stanceBalancedBtn;
        [SerializeField] private Button stanceDefensiveBtn;
        [SerializeField] private TextMeshProUGUI stanceStatusText;

        [Header("Center-Bottom Story & Vote Panel")]
        [SerializeField] private TextMeshProUGUI speakerHeaderText;
        [SerializeField] private TextMeshProUGUI sceneTitleText;
        [SerializeField] private TextMeshProUGUI narrativeBodyText;
        [SerializeField] private TextMeshProUGUI statusLogText;
        [SerializeField] private Transform choicesContainer;

        [Header("Modular UI Sub-Panels")]
        [SerializeField] private PartyStripUI partyStripUI;
        [SerializeField] private AssistWindowUI assistWindowUI;
        [SerializeField] private GoldenSliceSummaryUI summaryUI;

        private IRandomProvider _rng;
        private GoldenSliceScenarioData _scenario;
        private PartyState _state;
        private string _selectedActorId = "kael";
        private string _selectedSelfDieId = string.Empty;
        private int _hotseatVoterIndex;

        private void Awake()
        {
            _rng = new SystemRandomProvider();
            ApplyFontsToSceneLabels();
            LoadScenario();
            WireButtonsAndEvents();
        }

        private void Start()
        {
            StartNewSlice(GamePlayMode.Solo);
        }

        private void ApplyFontsToSceneLabels()
        {
            ObsidianTheme.ApplyCrispFont(clockValueText);
            ObsidianTheme.ApplyCrispFont(modeToggleLabel);
            ObsidianTheme.ApplyCrispFont(fastRollToggleLabel);
            ObsidianTheme.ApplyCrispFont(stanceStatusText);
            ObsidianTheme.ApplyCrispFont(speakerHeaderText);
            ObsidianTheme.ApplyCrispFont(sceneTitleText);
            ObsidianTheme.ApplyCrispFont(narrativeBodyText);
            ObsidianTheme.ApplyCrispFont(statusLogText);
        }

        private void LoadScenario()
        {
            string path = Path.Combine(Application.dataPath, "_Project", "Data", "story_golden_slice.json");
            if (!File.Exists(path))
            {
                path = Path.Combine(Application.streamingAssetsPath, "Data", "story_golden_slice.json");
            }
            if (!File.Exists(path))
            {
                Debug.LogError($"[Zindan] story_golden_slice.json bulunamadı: {path}");
                return;
            }
            _scenario = ScenarioLoader.LoadFromFile(path);
        }

        public void StartNewSlice(GamePlayMode mode)
        {
            if (_scenario == null) LoadScenario();
            if (_scenario == null) return;

            _state = PartyState.CreateDefault(_rng, mode);
            _state.CurrentSceneId = _scenario.StartSceneId;
            _selectedActorId = _state.Characters[0].Id;
            _selectedSelfDieId = string.Empty;
            _hotseatVoterIndex = 0;

            summaryUI?.Hide();
            assistWindowUI?.Hide();
            juiceController?.SetClutchFocus(false);
            RefreshAll();
        }

        private void WireButtonsAndEvents()
        {
            if (modeToggleButton != null)
            {
                modeToggleButton.onClick.AddListener(() =>
                {
                    if (_state == null) return;
                    var next = _state.PlayMode == GamePlayMode.Solo ? GamePlayMode.Hotseat : GamePlayMode.Solo;
                    _state.PlayMode = next;
                    _hotseatVoterIndex = 0;
                    RefreshAll();
                });
            }

            if (fastRollToggleButton != null)
            {
                fastRollToggleButton.onClick.AddListener(() =>
                {
                    if (assistWindowUI != null) assistWindowUI.FastRollEnabled = !assistWindowUI.FastRollEnabled;
                    RefreshTopHud();
                });
            }

            if (stanceAggressiveBtn != null) stanceAggressiveBtn.onClick.AddListener(() => RunCommand(new SetStanceCommand { ActorId = _selectedActorId, Stance = CombatStance.Aggressive }));
            if (stanceBalancedBtn != null) stanceBalancedBtn.onClick.AddListener(() => RunCommand(new SetStanceCommand { ActorId = _selectedActorId, Stance = CombatStance.Balanced }));
            if (stanceDefensiveBtn != null) stanceDefensiveBtn.onClick.AddListener(() => RunCommand(new SetStanceCommand { ActorId = _selectedActorId, Stance = CombatStance.Defensive }));

            if (partyStripUI != null)
            {
                partyStripUI.OnCharacterSelected += id =>
                {
                    _selectedActorId = id;
                    _selectedSelfDieId = string.Empty;
                    RefreshAll();
                };
                partyStripUI.OnSelfDieSelected += (heroId, dieId) =>
                {
                    _selectedActorId = heroId;
                    _selectedSelfDieId = _selectedSelfDieId == dieId ? string.Empty : dieId;
                    RefreshAll();
                };
                partyStripUI.OnUnlockDieRequested += (heroId, dieId) => RunCommand(new UnlockDieCommand { ActorId = heroId, DieId = dieId });
                partyStripUI.OnVexCleanseRequested += (targetId, dieId) => RunCommand(new VexCleanseDieCommand { ActorId = "vex", TargetCharacterId = targetId, DieId = dieId });
                partyStripUI.OnKaelBoostRequested += dieId => RunCommand(new KaelBoostDieCommand { ActorId = "kael", DieId = dieId, Boost = 1 });
                partyStripUI.OnMiraMergeRequested += () =>
                {
                    var mira = _state.GetCharacter("mira");
                    var usable = mira?.ForesightDice.FindAll(d => !d.Used && d.Status != ForesightDieStatus.Locked);
                    if (usable != null && usable.Count >= 2)
                        RunCommand(new MiraMergeDiceCommand { ActorId = "mira", FirstDieId = usable[0].Id, SecondDieId = usable[1].Id });
                };
                partyStripUI.OnVexReviveRequested += targetId => RunCommand(new VexReviveAllyCommand { ActorId = "vex", TargetCharacterId = targetId });
            }

            if (assistWindowUI != null)
            {
                assistWindowUI.OnAssistDieClicked += (helperId, dieId) =>
                {
                    var res = RunCommand(new AssistRollCommand { ActorId = helperId, DieId = dieId });
                    if (res.Success)
                    {
                        Vector2 from = partyStripUI != null ? partyStripUI.GetCharacterScreenPosition(helperId) : new Vector2(Screen.width * 0.5f, 90f);
                        Vector2 to = assistWindowUI.DieScreenPosition;
                        juiceController?.PlayAssistJuice(from, to);
                        assistWindowUI.RefreshAfterAssist(_state, _state.PendingRoll);
                    }
                };
                assistWindowUI.OnWindowFinished += () =>
                {
                    juiceController?.SetClutchFocus(false);
                    RunCommand(new FinalizePendingRollCommand());
                };
            }

            if (summaryUI != null)
            {
                summaryUI.OnReplayRequested += () => StartNewSlice(_state != null ? _state.PlayMode : GamePlayMode.Solo);
            }
        }

        private CommandExecutionResult RunCommand(IGameCommand cmd)
        {
            var res = CommandProcessor.Execute(_state, cmd, _rng, _scenario);
            ReactToEvents(res.Events);
            RefreshAll();
            return res;
        }

        private void ReactToEvents(List<string> events)
        {
            if (events == null) return;
            foreach (var ev in events)
            {
                if (ev.StartsWith("CLOCK_ADVANCED:"))
                {
                    juiceController?.PlayClockAdvanceJuice(_state.ThreatClock.CurrentSegments);
                }
                else if (ev.StartsWith("SCAR_AWARDED:") || ev.StartsWith("CHARACTER_PERMANENTLY_OUT:"))
                {
                    juiceController?.PlayScarHitstopJuice();
                    npcPresenter?.PlayTensionShakeAndFlash();
                }
                else if (ev.StartsWith("ENEMY_LOCKED_DIE:"))
                {
                    npcPresenter?.PlayTensionShakeAndFlash();
                }
            }
        }

        private void HandleChoiceClicked(GoldenSliceSceneData scene, GoldenSliceChoiceData choice)
        {
            if (scene.SceneType == "GroupVote")
            {
                HandleVoteClick(choice);
                return;
            }

            string actorId = !string.IsNullOrEmpty(choice.RecommendedCharacterId) && _state.PlayMode == GamePlayMode.Solo
                ? choice.RecommendedCharacterId
                : _selectedActorId;

            if (choice.Dc > 0)
            {
                audioManager?.PlayDiceRoll();
                if (choice.IsClutchCheck) juiceController?.SetClutchFocus(true);
            }

            var res = RunCommand(new ExecuteD20CheckCommand
            {
                ActorId = actorId,
                ChoiceId = choice.Id,
                SelfForesightDieId = _selectedSelfDieId,
                AllowAssistWindow = true
            });
            _selectedSelfDieId = string.Empty;

            if (res.Events.Contains("ASSIST_WINDOW_OPENED") && _state.PendingRoll != null)
            {
                assistWindowUI?.ShowRoll(_state, _state.PendingRoll);
            }
            else if (choice.IsClutchCheck)
            {
                juiceController?.SetClutchFocus(false);
            }
        }

        private void HandleVoteClick(GoldenSliceChoiceData choice)
        {
            var voter = _state.Characters[Mathf.Clamp(_hotseatVoterIndex, 0, _state.Characters.Count - 1)];
            RunCommand(new CastVoteCommand { ActorId = voter.Id, OptionId = choice.Id });
            _hotseatVoterIndex++;
            if (_hotseatVoterIndex >= _state.Characters.Count)
            {
                _hotseatVoterIndex = 0;
                RunCommand(new ResolveVoteCommand());
            }
            else
            {
                _selectedActorId = _state.Characters[_hotseatVoterIndex].Id;
                RefreshAll();
            }
        }

        private void RefreshAll()
        {
            if (_state == null || _scenario == null) return;
            var scene = _scenario.GetScene(_state.CurrentSceneId);

            npcPresenter?.ShowNpc(scene != null ? scene.SpeakerId : "npc_soren");
            RefreshTopHud();
            partyStripUI?.Render(_state, _selectedActorId, _selectedSelfDieId);

            if (scene != null && scene.SceneType == "Ending")
            {
                summaryUI?.Show(_state, scene);
                return;
            }

            RefreshStoryPanel(scene);
        }

        private void RefreshTopHud()
        {
            if (_state == null) return;

            var clk = _state.ThreatClock;
            if (clockRadialFill != null)
            {
                clockRadialFill.fillAmount = clk.TotalSegments > 0
                    ? Mathf.Clamp01((float)clk.CurrentSegments / clk.TotalSegments)
                    : 0f;
                clockRadialFill.color = clk.CurrentSegments >= 3 ? ObsidianTheme.StatusThreat : ObsidianTheme.AccentCrimson;
            }
            if (clockValueText != null)
                clockValueText.text = $"{clk.Name.ToUpperInvariant()}\n{clk.CurrentSegments} / {clk.TotalSegments}";

            if (modeToggleLabel != null)
                modeToggleLabel.text = _state.PlayMode == GamePlayMode.Solo ? "Mod: SOLO (1 Oyuncu)" : "Mod: HOTSEAT (4 Arkadaş)";

            if (fastRollToggleLabel != null)
            {
                bool fast = assistWindowUI != null && assistWindowUI.FastRollEnabled;
                fastRollToggleLabel.text = fast ? "Hızlı Zar: AÇIK" : "Hızlı Zar: KAPALI";
            }

            var actor = _state.GetCharacter(_selectedActorId) ?? _state.ActiveCharacter;
            if (stanceStatusText != null && actor != null)
            {
                stanceStatusText.text = actor.Stance == CombatStance.Aggressive
                    ? $"Duruş ({actor.Name}): SALDIRGAN (13+ Tam, +2 Hasar, ≤9: 1.5× Hasar)"
                    : actor.Stance == CombatStance.Defensive
                        ? $"Duruş ({actor.Name}): SAVUNMACI (10–14 Saat İlerlemez, -2 Hasar)"
                        : $"Duruş ({actor.Name}): DENGELİ (15+ Tam / 10–14 Bedelli / ≤9 Fail)";
            }
        }

        private void RefreshStoryPanel(GoldenSliceSceneData scene)
        {
            if (scene == null) return;

            if (speakerHeaderText != null)
                speakerHeaderText.text = $"{scene.SpeakerName.ToUpperInvariant()}  —  {scene.SpeakerRole}";
            if (sceneTitleText != null)
                sceneTitleText.text = scene.Title;

            string votePrompt = scene.SceneType == "GroupVote"
                ? $"\n\n<color=#C89B3C>[OYLAMA SIRASI: {_state.Characters[Mathf.Clamp(_hotseatVoterIndex, 0, _state.Characters.Count - 1)].Name} ({_state.Votes.Count}/4 oy verildi)]</color>"
                : string.Empty;

            if (narrativeBodyText != null)
                narrativeBodyText.text = $"{scene.Atmosphere}\n\n{scene.Dilemma}{votePrompt}";

            if (statusLogText != null)
            {
                statusLogText.text = _state.EventLog.Count > 0
                    ? "Son Olay: " + _state.EventLog[_state.EventLog.Count - 1]
                    : "İpucu: Alt şeritten bir kahramanın Öngörü Zarını seçip d20 atışına takviye yapabilirsin.";
            }

            if (choicesContainer == null) return;
            for (int i = choicesContainer.childCount - 1; i >= 0; i--)
                Destroy(choicesContainer.GetChild(i).gameObject);

            foreach (var choice in scene.Choices)
            {
                CreateChoiceButton(scene, choice);
            }
        }

        private void CreateChoiceButton(GoldenSliceSceneData scene, GoldenSliceChoiceData choice)
        {
            var go = new GameObject("Choice_" + choice.Id);
            go.transform.SetParent(choicesContainer, false);

            var bg = go.AddComponent<Image>();
            bg.color = choice.IsClutchCheck ? new Color(0.20f, 0.08f, 0.10f, 0.96f) : ObsidianTheme.BgElevated;

            var outl = go.AddComponent<Outline>();
            outl.effectDistance = new Vector2(1.4f, -1.4f);
            outl.effectColor = choice.IsClutchCheck ? ObsidianTheme.AccentCrimson : ObsidianTheme.AccentGold;

            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 48f;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => HandleChoiceClicked(scene, choice));

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<TextMeshProUGUI>();
            ObsidianTheme.ApplyCrispFont(txt);
            txt.fontSize = 15;
            txt.fontStyle = FontStyles.Bold;
            txt.color = ObsidianTheme.TextPrimary;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.text = $"{choice.Label}\n<size=12><color=#9A9386>{choice.Description}</color></size>";
            txt.richText = true;
            txt.raycastTarget = false;

            var rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(14f, 6f);
            rt.offsetMax = new Vector2(-14f, -6f);
        }
    }
}
