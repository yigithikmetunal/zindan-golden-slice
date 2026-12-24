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
    /// End-to-end Golden Slice session coordinator with the Tabletop Grimoire interface:
    /// compact top-left threat dial, slim top-right utility pills (Solo/Hotseat, Fast Roll, Stance cycler),
    /// right-side charred parchment story/vote page with wax-sealed choice banners,
    /// and bottom-left 4-hero carved-bone dice dock.
    /// </summary>
    public sealed class GoldenSliceController : MonoBehaviour
    {
        [Header("Stage, Audio & UI Sprites")]
        [SerializeField] private TextAsset scenarioJsonAsset;
        [SerializeField] private NpcStagePresenter npcPresenter;
        [SerializeField] private StageRegionController regionController;
        [SerializeField] private GameJuiceController juiceController;
        [SerializeField] private GoldenSliceAudioManager audioManager;
        [SerializeField] private GrimoireUiSprites uiSprites;
        [SerializeField] private AttackVfxOverlay attackVfxOverlay;
        [SerializeField] private FloatingCalloutUI floatingCalloutUI;

        [Header("Top-Left Threat Clock & Top-Right Slim Pills")]
        [SerializeField] private Image clockRadialFill;
        [SerializeField] private TextMeshProUGUI clockValueText;
        [SerializeField] private Button modeToggleButton;
        [SerializeField] private TextMeshProUGUI modeToggleLabel;
        [SerializeField] private Button fastRollToggleButton;
        [SerializeField] private TextMeshProUGUI fastRollToggleLabel;
        [SerializeField] private Button stanceCycleButton;
        [SerializeField] private TextMeshProUGUI stanceCycleLabel;
        [SerializeField] private Button stanceAggressiveBtn;
        [SerializeField] private Button stanceBalancedBtn;
        [SerializeField] private Button stanceDefensiveBtn;
        [SerializeField] private TextMeshProUGUI stanceStatusText;
        [SerializeField] private Button quitButton;

        [Header("Right-Side Grimoire Story & Vote Page")]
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
        private string _lastAppliedRegion = "tavern";

        private void Awake()
        {
            _rng = new SystemRandomProvider();
            if (uiSprites == null) uiSprites = GrimoireUiSprites.LoadDefault();
            ApplyFontsToSceneLabels();
            LoadScenario();
            WireButtonsAndEvents();
        }

        private void Start()
        {
            StartNewSlice(GamePlayMode.Solo);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                QuitGame();
            }
        }

        private static void QuitGame()
        {
            Application.Quit();
        }

        private void ApplyFontsToSceneLabels()
        {
            ObsidianTheme.ApplyCrispFont(clockValueText);
            ObsidianTheme.ApplyCrispFont(modeToggleLabel);
            ObsidianTheme.ApplyCrispFont(fastRollToggleLabel);
            ObsidianTheme.ApplyCrispFont(stanceCycleLabel);
            ObsidianTheme.ApplyCrispFont(stanceStatusText);
            ObsidianTheme.ApplyCrispFont(speakerHeaderText);
            ObsidianTheme.ApplyCrispFont(sceneTitleText);
            ObsidianTheme.ApplyCrispFont(narrativeBodyText);
            ObsidianTheme.ApplyCrispFont(statusLogText);
        }

        private void LoadScenario()
        {
            if (scenarioJsonAsset != null && !string.IsNullOrEmpty(scenarioJsonAsset.text))
            {
                _scenario = ScenarioLoader.LoadFromJson(scenarioJsonAsset.text);
                return;
            }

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
            _lastAppliedRegion = "tavern";

            regionController?.SetRegionImmediate("tavern");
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

            if (stanceCycleButton != null)
            {
                stanceCycleButton.onClick.AddListener(() =>
                {
                    if (_state == null) return;
                    var actor = _state.GetCharacter(_selectedActorId) ?? _state.ActiveCharacter;
                    if (actor == null) return;
                    CombatStance next = actor.Stance == CombatStance.Balanced
                        ? CombatStance.Aggressive
                        : actor.Stance == CombatStance.Aggressive
                            ? CombatStance.Defensive
                            : CombatStance.Balanced;
                    RunCommand(new SetStanceCommand { ActorId = actor.Id, Stance = next });
                });
            }

            if (stanceAggressiveBtn != null) stanceAggressiveBtn.onClick.AddListener(() => RunCommand(new SetStanceCommand { ActorId = _selectedActorId, Stance = CombatStance.Aggressive }));
            if (stanceBalancedBtn != null) stanceBalancedBtn.onClick.AddListener(() => RunCommand(new SetStanceCommand { ActorId = _selectedActorId, Stance = CombatStance.Balanced }));
            if (stanceDefensiveBtn != null) stanceDefensiveBtn.onClick.AddListener(() => RunCommand(new SetStanceCommand { ActorId = _selectedActorId, Stance = CombatStance.Defensive }));
            if (quitButton != null) quitButton.onClick.AddListener(QuitGame);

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
                        Vector2 from = partyStripUI != null ? partyStripUI.GetCharacterScreenPosition(helperId) : new Vector2(Screen.width * 0.3f, 90f);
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
            string lungeHeroId = ReactToEvents(res.Events);
            RefreshAll();
            if (!string.IsNullOrEmpty(lungeHeroId))
            {
                partyStripUI?.PlayAttackLunge(lungeHeroId);
            }
            return res;
        }

        private static string ToRoleKey(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Warrior: return "warrior";
                case HeroRole.Mage: return "mage";
                case HeroRole.Scout: return "scout";
                case HeroRole.Alchemist: return "alchemist";
                default: return "warrior";
            }
        }

        private static AttackStyle ToAttackStyle(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Warrior: return AttackStyle.WarriorSlash;
                case HeroRole.Mage: return AttackStyle.MageBolt;
                case HeroRole.Scout: return AttackStyle.ScoutArrow;
                case HeroRole.Alchemist: return AttackStyle.AlchemistFlask;
                default: return AttackStyle.WarriorSlash;
            }
        }

        private string ReactToEvents(List<string> events)
        {
            if (events == null || events.Count == 0) return null;

            string actorId = !string.IsNullOrEmpty(_state?.PendingRoll?.ActorId)
                ? _state.PendingRoll.ActorId
                : _selectedActorId;
            CharacterState actor = _state?.GetCharacter(actorId);
            HeroRole actorRole = actor != null ? actor.Role : HeroRole.Warrior;
            string roleKey = ToRoleKey(actorRole);
            AttackStyle attackStyle = ToAttackStyle(actorRole);

            var cam = Camera.main;
            Vector2 targetPos = (cam != null && npcPresenter != null)
                ? (Vector2)cam.WorldToScreenPoint(npcPresenter.PortraitWorldPosition)
                : new Vector2(Screen.width * 0.36f, Screen.height * 0.62f);
            Vector2 fromPos = partyStripUI != null
                ? partyStripUI.GetCharacterScreenPosition(actorId)
                : new Vector2(Screen.width * 0.25f, Screen.height * 0.14f);
            Vector2 attackDir = (targetPos - fromPos).sqrMagnitude > 0.01f
                ? (targetPos - fromPos).normalized
                : new Vector2(0.3f, 1f).normalized;

            bool hasScarOrOut = false;
            bool hasEnemyCounterInBatch = false;
            bool hasHeroAttackInBatch = false;
            for (int i = 0; i < events.Count; i++)
            {
                string e = events[i];
                if (e.StartsWith("SCAR_AWARDED:") || e.StartsWith("CHARACTER_PERMANENTLY_OUT:"))
                    hasScarOrOut = true;
                else if (e == "ROLL_FAILURE" || e.StartsWith("ENEMY_LOCKED_DIE:") || e.StartsWith("ENEMY_POISONED_DIE:"))
                    hasEnemyCounterInBatch = true;
                else if (e == "ROLL_FULL_SUCCESS" || e == "ROLL_PARTIAL_SUCCESS")
                    hasHeroAttackInBatch = true;
            }

            bool heroAttackPlayed = false;
            bool enemyCounterPlayed = false;
            bool hitstopPlayed = false;
            string lungeHeroId = null;

            foreach (var ev in events)
            {
                if (ev == "ROLL_FULL_SUCCESS")
                {
                    bool isCrit = _state != null && _state.PendingRoll != null && _state.PendingRoll.RawRoll == 20;
                    CalloutKind kind = isCrit ? CalloutKind.CritHit : CalloutKind.FullHit;
                    float hitstop = (!hitstopPlayed && !hasScarOrOut) ? (isCrit ? 0.08f : 0.045f) : 0f;

                    audioManager?.PlayRoleAttackSfx(roleKey, isCrit);
                    attackVfxOverlay?.PlayAttack(attackStyle, fromPos, targetPos, isCrit);
                    npcPresenter?.PlayHitReaction(-1f, isCrit);
                    juiceController?.PlayAttackPunch(attackDir, isCrit ? 0.24f : 0.15f, isCrit ? 0.24f : 0.18f, hitstop);
                    floatingCalloutUI?.ShowOutcomeCallout(kind, targetPos);
                    heroAttackPlayed = true;
                    lungeHeroId = actorId;
                    if (hitstop > 0f) hitstopPlayed = true;
                }
                else if (ev == "ROLL_PARTIAL_SUCCESS")
                {
                    audioManager?.PlayRoleAttackSfx(roleKey, false);
                    attackVfxOverlay?.PlayAttack(attackStyle, fromPos, targetPos, false);
                    npcPresenter?.PlayHitReaction(-1f, false);
                    juiceController?.PlayAttackPunch(attackDir, 0.10f, 0.15f, 0f);
                    floatingCalloutUI?.ShowOutcomeCallout(CalloutKind.PartialHit, targetPos);
                    heroAttackPlayed = true;
                    lungeHeroId = actorId;
                }
                else if (ev == "ROLL_FAILURE")
                {
                    float failHitstop = (!hitstopPlayed && !hasScarOrOut) ? 0.04f : 0f;

                    if (!enemyCounterPlayed)
                    {
                        enemyCounterPlayed = true;
                        audioManager?.PlayEnemyCounterSfx();
                        attackVfxOverlay?.PlayAttack(AttackStyle.EnemyCounter, targetPos, fromPos, false);
                        npcPresenter?.PlayCounterLunge(1f);
                    }
                    juiceController?.PlayAttackPunch(-attackDir, 0.18f, 0.20f, failHitstop);
                    floatingCalloutUI?.ShowOutcomeCallout(CalloutKind.Evaded, targetPos);
                    if (failHitstop > 0f) hitstopPlayed = true;
                }
                else if (ev.StartsWith("CLOCK_ADVANCED:"))
                {
                    juiceController?.PlayClockAdvanceJuice(_state.ThreatClock.CurrentSegments);
                }
                else if (ev.StartsWith("SCAR_AWARDED:") || ev.StartsWith("CHARACTER_PERMANENTLY_OUT:"))
                {
                    if (!hitstopPlayed)
                    {
                        hitstopPlayed = true;
                        juiceController?.PlayScarHitstopJuice();
                    }
                    if (!hasEnemyCounterInBatch && !enemyCounterPlayed && !hasHeroAttackInBatch)
                    {
                        npcPresenter?.PlayTensionShakeAndFlash();
                    }
                }
                else if (ev.StartsWith("ENEMY_LOCKED_DIE:") || ev.StartsWith("ENEMY_POISONED_DIE:"))
                {
                    if (!enemyCounterPlayed)
                    {
                        enemyCounterPlayed = true;
                        string[] parts = ev.Split(':');
                        string ownerId = (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1])) ? parts[1] : actorId;
                        Vector2 counterTargetPos = partyStripUI != null
                            ? partyStripUI.GetCharacterScreenPosition(ownerId)
                            : fromPos;

                        audioManager?.PlayEnemyCounterSfx();
                        attackVfxOverlay?.PlayAttack(AttackStyle.EnemyCounter, targetPos, counterTargetPos, false);
                        if (!heroAttackPlayed && !hasHeroAttackInBatch)
                        {
                            npcPresenter?.PlayCounterLunge(1f);
                        }
                    }
                }
                else if (ev.StartsWith("REGION_CHANGED:"))
                {
                    string nextRegion = ev.Substring("REGION_CHANGED:".Length);
                    _lastAppliedRegion = nextRegion;
                    regionController?.TransitionToRegion(nextRegion);
                }
                else if (ev.StartsWith("CLOCK_RESET:"))
                {
                    audioManager?.PlayClockBell();
                }
                else if (ev.StartsWith("PARTY_HEALED:") || ev == "PARTY_POISON_CLEANSED" || ev.StartsWith("KAEL_AUTO_GUARD:"))
                {
                    audioManager?.PlayAssistChime();
                }
            }

            return lungeHeroId;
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

            if (scene != null && !string.IsNullOrEmpty(scene.RegionId) && scene.RegionId != _lastAppliedRegion)
            {
                _lastAppliedRegion = scene.RegionId;
                regionController?.TransitionToRegion(scene.RegionId);
            }

            npcPresenter?.QueueShowNpc(scene != null ? scene.SpeakerId : "npc_soren");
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
                clockValueText.text = $"{clk.Name.ToUpperInvariant()}\n<size=18><color=#6E1419>{clk.CurrentSegments} / {clk.TotalSegments}</color></size>";

            if (modeToggleLabel != null)
                modeToggleLabel.text = _state.PlayMode == GamePlayMode.Solo ? "Mod: SOLO" : "Mod: HOTSEAT";

            if (fastRollToggleLabel != null)
            {
                bool fast = assistWindowUI != null && assistWindowUI.FastRollEnabled;
                fastRollToggleLabel.text = fast ? "Hızlı Zar: AÇIK" : "Hızlı Zar: KAPALI";
            }

            var actor = _state.GetCharacter(_selectedActorId) ?? _state.ActiveCharacter;
            if (actor != null)
            {
                string shortStance = actor.Stance == CombatStance.Aggressive ? "SALDIRGAN"
                    : actor.Stance == CombatStance.Defensive ? "SAVUNMACI"
                    : "DENGELİ";

                if (stanceCycleLabel != null)
                    stanceCycleLabel.text = $"Duruş: {shortStance}";

                if (stanceStatusText != null)
                {
                    stanceStatusText.text = actor.Stance == CombatStance.Aggressive
                        ? $"{actor.Name}: 13+ Tam, +2 Hasar, ≤9: 1.5× Hasar"
                        : actor.Stance == CombatStance.Defensive
                            ? $"{actor.Name}: 10–14 Saat İlerlemez, -2 Hasar"
                            : $"{actor.Name}: 15+ Tam / 10–14 Bedelli / ≤9 Fail";
                }
            }
        }

        private void RefreshStoryPanel(GoldenSliceSceneData scene)
        {
            if (scene == null) return;

            if (speakerHeaderText != null)
                speakerHeaderText.text = $"{scene.SpeakerName.ToUpperInvariant()}\n<size=11><color=#3B2B1E>{scene.SpeakerRole}</color></size>";
            if (sceneTitleText != null)
                sceneTitleText.text = scene.Title;

            string votePrompt = scene.SceneType == "GroupVote"
                ? $"\n\n<color=#6E1419>◈ OYLAMA SIRASI: {_state.Characters[Mathf.Clamp(_hotseatVoterIndex, 0, _state.Characters.Count - 1)].Name} ({_state.Votes.Count}/4 oy verildi)</color>"
                : string.Empty;

            if (narrativeBodyText != null)
                narrativeBodyText.text = $"{scene.Atmosphere}\n\n<color=#110B07><b><i>{scene.Dilemma}</i></b></color>{votePrompt}";

            if (statusLogText != null)
            {
                statusLogText.text = _state.EventLog.Count > 0
                    ? "« " + _state.EventLog[_state.EventLog.Count - 1] + " »"
                    : "« Alt şeritten bir kahramanın kemik Öngörü Zarını seçip d20 atışına takviye yapabilirsin. »";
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
            bool isImportant = choice.IsClutchCheck || scene.SceneType == "GroupVote" || scene.SceneType == "Transition";

            var go = new GameObject("Choice_" + choice.Id);
            go.transform.SetParent(choicesContainer, false);
            var rect = go.AddComponent<RectTransform>();
            rect.localScale = Vector3.one;

            var bg = go.AddComponent<Image>();
            if (uiSprites != null && uiSprites.buttonBanner != null)
            {
                bg.sprite = uiSprites.buttonBanner;
                bg.type = Image.Type.Sliced;
            }
            bg.color = choice.IsClutchCheck
                ? new Color(0.96f, 0.80f, 0.76f, 0.98f)
                : ObsidianTheme.ParchmentTint;

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 8, 8);
            hlg.spacing = 10f;
            hlg.childControlHeight = true;
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 64f;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => HandleChoiceClicked(scene, choice));

            var fx = go.AddComponent<GrimoireButtonFX>();
            fx.CaptureCurrentAsBase();

            // Left Marker: Sculpted crimson Wax Seal on Clutch/Vote choices, antique gold diamond on others
            if (isImportant && uiSprites != null && uiSprites.waxSeal != null)
            {
                var sealGo = new GameObject("WaxSeal");
                sealGo.transform.SetParent(go.transform, false);
                var sealImg = sealGo.AddComponent<Image>();
                sealImg.sprite = uiSprites.waxSeal;
                sealImg.preserveAspect = true;
                sealImg.raycastTarget = false;
                var sLe = sealGo.AddComponent<LayoutElement>();
                sLe.preferredWidth = 28f;
                sLe.preferredHeight = 28f;
                sLe.flexibleWidth = 0f;
            }
            else
            {
                var bulletGo = new GameObject("Bullet");
                bulletGo.transform.SetParent(go.transform, false);
                var bTxt = bulletGo.AddComponent<TextMeshProUGUI>();
                ObsidianTheme.ApplyCrispFont(bTxt);
                bTxt.text = "◈";
                bTxt.fontSize = 15;
                bTxt.color = ObsidianTheme.HeadingAccent;
                bTxt.alignment = TextAlignmentOptions.Center;
                bTxt.raycastTarget = false;
                var bLe = bulletGo.AddComponent<LayoutElement>();
                bLe.preferredWidth = 18f;
                bLe.flexibleWidth = 0f;
            }

            // Middle: Choice title + sepia description
            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<TextMeshProUGUI>();
            ObsidianTheme.ApplyCrispFont(txt);
            txt.fontSize = 14.5f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = ObsidianTheme.TextPrimary;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.textWrappingMode = TextWrappingModes.Normal;
            txt.richText = true;
            txt.text = $"{choice.Label}\n<size=11.5><color=#3B2B1E>{choice.Description}</color></size>";
            txt.raycastTarget = false;
            txt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // Right: Compact DC / Tag badge
            if (choice.Dc > 0)
            {
                var dcGo = new GameObject("DcTag");
                dcGo.transform.SetParent(go.transform, false);
                var dcTxt = dcGo.AddComponent<TextMeshProUGUI>();
                ObsidianTheme.ApplyCrispFont(dcTxt);
                dcTxt.fontSize = 11.5f;
                dcTxt.fontStyle = FontStyles.Bold;
                dcTxt.color = choice.IsClutchCheck ? ObsidianTheme.StatusThreat : ObsidianTheme.HeadingAccent;
                dcTxt.alignment = TextAlignmentOptions.MidlineRight;
                dcTxt.text = $"{choice.Dc}+\n<size=9>TAM</size>";
                dcTxt.richText = true;
                dcTxt.raycastTarget = false;
                var dcLe = dcGo.AddComponent<LayoutElement>();
                dcLe.preferredWidth = 38f;
                dcLe.flexibleWidth = 0f;
            }
        }
    }
}
