using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Audio;
using Zindan.Core;
using Zindan.Core.Combat;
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
        [SerializeField] private TextAsset chapter5JsonAsset;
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
        [SerializeField] private TextMeshProUGUI worldClockText;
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
        [SerializeField] private BossHudUI bossHudUI;
        [SerializeField] private CampInterludeUI campInterludeUI;
        [SerializeField] private CampaignChronicleUI campaignChronicleUI;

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
            var session = CampaignSessionManager.Instance;
            if (session != null && session.ActivePartyState != null && session.ActivePartyState.Characters.Count > 0)
            {
                StartWithCustomParty(session.ActivePartyState);
            }
            else
            {
                StartNewSlice(GamePlayMode.Solo);
            }
        }

        public void StartWithCustomParty(PartyState customState)
        {
            if (_scenario == null) LoadScenario();
            if (_scenario == null || customState == null) return;

            _state = customState;
            if (string.IsNullOrEmpty(_state.CurrentSceneId))
                _state.CurrentSceneId = _scenario.StartSceneId;
            _selectedActorId = _state.Characters[0].Id;
            _selectedSelfDieId = string.Empty;
            _hotseatVoterIndex = 0;
            _lastAppliedRegion = string.IsNullOrEmpty(_state.CurrentRegionId) ? "tavern" : _state.CurrentRegionId;

            regionController?.SetRegionImmediate(_lastAppliedRegion);
            regionController?.ApplyWorldClockAtmosphere((int)CampaignConsequenceEngine.GetWorldClockStage(_state));
            juiceController?.SetWorldClockCrimsonTint((int)CampaignConsequenceEngine.GetWorldClockStage(_state));
            summaryUI?.Hide();
            campaignChronicleUI?.Hide();
            campInterludeUI?.Hide();
            bossHudUI?.Hide();
            assistWindowUI?.Hide();
            juiceController?.SetClutchFocus(false);
            RefreshAll();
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
            ObsidianTheme.ApplyCrispFont(worldClockText);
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
            string baseJson = scenarioJsonAsset != null && !string.IsNullOrEmpty(scenarioJsonAsset.text)
                ? scenarioJsonAsset.text
                : TryReadDataFile("story_golden_slice.json");

            if (string.IsNullOrEmpty(baseJson))
            {
                Debug.LogError("[Zindan] story_golden_slice.json bulunamadı!");
                return;
            }

            string ch5Json = chapter5JsonAsset != null && !string.IsNullOrEmpty(chapter5JsonAsset.text)
                ? chapter5JsonAsset.text
                : TryReadDataFile("story_chapter5_kizil_zindan.json");

            _scenario = !string.IsNullOrEmpty(ch5Json)
                ? ScenarioLoader.LoadCampaign(baseJson, ch5Json)
                : ScenarioLoader.LoadFromJson(baseJson);
        }

        private static string TryReadDataFile(string fileName)
        {
            string p1 = Path.Combine(Application.dataPath, "_Project", "Data", fileName);
            if (File.Exists(p1)) return File.ReadAllText(p1);
            string p2 = Path.Combine(Application.streamingAssetsPath, "Data", fileName);
            if (File.Exists(p2)) return File.ReadAllText(p2);
            return string.Empty;
        }

        public void StartNewSlice(GamePlayMode mode)
        {
            if (_scenario == null) LoadScenario();
            if (_scenario == null) return;

            _state = _scenario.IsFullCampaign
                ? PartyState.CreateCampaignDefault(_rng, mode)
                : PartyState.CreateDefault(_rng, mode);
            _state.CurrentSceneId = _scenario.StartSceneId;
            _selectedActorId = _state.Characters[0].Id;
            _selectedSelfDieId = string.Empty;
            _hotseatVoterIndex = 0;
            _lastAppliedRegion = "tavern";

            regionController?.SetRegionImmediate("tavern");
            regionController?.ApplyWorldClockAtmosphere(0);
            juiceController?.SetWorldClockCrimsonTint(0);
            summaryUI?.Hide();
            campaignChronicleUI?.Hide();
            campInterludeUI?.Hide();
            bossHudUI?.Hide();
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
                partyStripUI.OnKaelBoostRequested += dieId =>
                {
                    var warrior = _state.Characters.Find(h => h.Role == HeroRole.Warrior && !h.IsDowned && !h.IsPermanentlyOut);
                    if (warrior != null) RunCommand(new KaelBoostDieCommand { ActorId = warrior.Id, DieId = dieId, Boost = 1 });
                };
                partyStripUI.OnMiraMergeRequested += () =>
                {
                    var mage = _state.Characters.Find(h => h.Role == HeroRole.Mage && !h.IsDowned && !h.IsPermanentlyOut);
                    var usable = mage?.ForesightDice.FindAll(d => !d.Used && d.Status != ForesightDieStatus.Locked);
                    if (mage != null && usable != null && usable.Count >= 2)
                        RunCommand(new MiraMergeDiceCommand { ActorId = mage.Id, FirstDieId = usable[0].Id, SecondDieId = usable[1].Id });
                };
                partyStripUI.OnVexReviveRequested += targetId =>
                {
                    var alch = _state.Characters.Find(h => h.Role == HeroRole.Alchemist && !h.IsDowned && !h.IsPermanentlyOut);
                    if (alch != null) RunCommand(new VexReviveAllyCommand { ActorId = alch.Id, TargetCharacterId = targetId });
                };
                partyStripUI.OnBardSootheRequested += (bardId, dieId) =>
                    RunCommand(new BardSootheClockCommand { ActorId = bardId, DieId = dieId });
                partyStripUI.OnRogueFlipRequested += (rogueId, dieId) =>
                    RunCommand(new RogueFlipDieCommand { ActorId = rogueId, DieId = dieId });
                partyStripUI.OnRogueSplitRequested += (rogueId, dieId) =>
                    RunCommand(new RogueSplitDieCommand { ActorId = rogueId, DieId = dieId });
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

            if (campInterludeUI != null)
            {
                campInterludeUI.OnCampActionSelected += action =>
                {
                    RunCommand(new SelectCampActionCommand
                    {
                        ActorId = _selectedActorId,
                        Action = action,
                        FocusTargetCharacterId = _selectedActorId
                    });
                };
                campInterludeUI.OnAdvanceChapterRequested += () =>
                {
                    RunCommand(new AdvanceToNextChapterCommand());
                };
            }

            if (campaignChronicleUI != null)
            {
                campaignChronicleUI.OnRestartCampaignRequested += () => StartNewSlice(_state != null ? _state.PlayMode : GamePlayMode.Solo);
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
                case HeroRole.Bard: return "bard";
                case HeroRole.Rogue: return "rogue";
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
                else if (ev.StartsWith("BOSS_PHASE_CHANGED:"))
                {
                    juiceController?.PlayBossPhaseTransitionJuice();
                }
                else if (ev.StartsWith("WORLD_CLOCK_STAGE:"))
                {
                    int stage = (int)CampaignConsequenceEngine.GetWorldClockStage(_state);
                    regionController?.ApplyWorldClockAtmosphere(stage);
                    juiceController?.SetWorldClockCrimsonTint(stage);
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
            var standing = _state.Characters.FindAll(c => !c.IsPermanentlyOut);
            if (standing.Count == 0) standing = _state.Characters;

            var voter = standing[Mathf.Clamp(_hotseatVoterIndex, 0, standing.Count - 1)];
            RunCommand(new CastVoteCommand { ActorId = voter.Id, OptionId = choice.Id });
            _hotseatVoterIndex++;
            if (standing.Count == 1 || _hotseatVoterIndex >= standing.Count)
            {
                _hotseatVoterIndex = 0;
                RunCommand(new ResolveVoteCommand());
            }
            else
            {
                _selectedActorId = standing[_hotseatVoterIndex].Id;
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

            string speakerId = (scene == null || scene.HideNpc) ? "none" : scene.SpeakerId;
            npcPresenter?.QueueShowNpc(speakerId);
            RefreshTopHud();
            partyStripUI?.Render(_state, _selectedActorId, _selectedSelfDieId);

            if (_state.ActiveCamp != null)
            {
                bossHudUI?.Hide();
                campInterludeUI?.Render(_state);
                return;
            }
            campInterludeUI?.Hide();

            if ((scene != null && scene.SceneType == "Ending") || _state.EndingId == CampaignConsequenceEngine.AgeOfAshEndingId)
            {
                bossHudUI?.Hide();
                var endScene = scene != null && scene.SceneType == "Ending"
                    ? scene
                    : _scenario.GetScene($"ending_{_state.EndingId}");
                if (_state.CampaignMode && campaignChronicleUI != null)
                {
                    summaryUI?.Hide();
                    campaignChronicleUI.Show(_state, endScene);
                }
                else
                {
                    summaryUI?.Show(_state, endScene);
                }
                return;
            }

            if (_state.ActiveBoss != null && !_state.ActiveBoss.IsResolved)
            {
                bossHudUI?.Render(_state.ActiveBoss);
                RefreshBossPanel(_state.ActiveBoss);
                return;
            }

            bossHudUI?.Hide();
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

            if (worldClockText != null && _state.WorldClock != null)
            {
                int wc = _state.WorldClock.CurrentSegments;
                string stageLabel = CampaignConsequenceEngine.GetWorldClockStageLabel(CampaignConsequenceEngine.GetWorldClockStage(_state));
                worldClockText.text = $"BÖLÜM {_state.CurrentChapter}/5  •  UYANIŞ {wc}/{_state.WorldClock.TotalSegments} ({stageLabel})";
            }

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

            string votePrompt = string.Empty;
            if (scene.SceneType == "GroupVote")
            {
                var standing = _state.Characters.FindAll(c => !c.IsPermanentlyOut);
                if (standing.Count == 0) standing = _state.Characters;
                var curVoter = standing[Mathf.Clamp(_hotseatVoterIndex, 0, standing.Count - 1)];
                string pTag = !string.IsNullOrEmpty(curVoter.PlayerLabel) && curVoter.PlayerLabel != "Solo" ? $" ({curVoter.PlayerLabel})" : string.Empty;
                votePrompt = standing.Count == 1
                    ? $"\n\n<color=#6E1419>◈ KARAR: {curVoter.Name}{pTag} tek oyla seçimi onaylar.</color>"
                    : $"\n\n<color=#6E1419>◈ OYLAMA SIRASI: {curVoter.Name}{pTag} ({_state.Votes.Count}/{standing.Count} oy verildi)</color>";
            }

            string atmoFormatted = PartyRoleResolver.FormatTextForParty(_state, scene.Atmosphere);
            string dilFormatted = PartyRoleResolver.FormatTextForParty(_state, scene.Dilemma);
            if (narrativeBodyText != null)
                narrativeBodyText.text = $"{atmoFormatted}\n\n<color=#110B07><b><i>{dilFormatted}</i></b></color>{votePrompt}";

            if (statusLogText != null)
            {
                statusLogText.text = _state.EventLog.Count > 0
                    ? "« " + _state.EventLog[_state.EventLog.Count - 1] + " »"
                    : "« Alt şeritten bir kahramanın kemik Öngörü Zarını seçip d20 atışına takviye yapabilirsin. »";
            }

            if (choicesContainer == null) return;
            for (int i = choicesContainer.childCount - 1; i >= 0; i--)
                Destroy(choicesContainer.GetChild(i).gameObject);

            var availableChoices = CampaignConsequenceEngine.GetAvailableChoices(_state, scene);
            foreach (var choice in availableChoices)
            {
                CreateChoiceButton(scene, choice);
            }
        }

        private void RefreshBossPanel(BossState boss)
        {
            if (boss == null) return;
            var actor = _state.GetCharacter(_selectedActorId) ?? _state.ActiveCharacter;

            if (speakerHeaderText != null)
                speakerHeaderText.text = $"{boss.DisplayName.ToUpperInvariant()}\n<size=11><color=#3B2B1E>{boss.CurrentPhase.Title} • Tur {boss.RoundNumber}</color></size>";
            if (sceneTitleText != null)
                sceneTitleText.text = $"Boss Savaşı — {boss.CurrentPhase.Title}";

            string rev = boss.CurrentPhase.RevelationText;
            string last = string.IsNullOrEmpty(boss.LastBossMessage) ? string.Empty : $"\n\n<color=#6E1419><b>{boss.LastBossMessage}</b></color>";
            if (narrativeBodyText != null)
                narrativeBodyText.text = $"{rev}{last}\n\n<color=#110B07><b><i>Aktif Kahraman: {actor?.Name} — Hamleni seç (d20 + Öngörü + Duruş).</i></b></color>";

            if (choicesContainer == null) return;
            for (int i = choicesContainer.childCount - 1; i >= 0; i--)
                Destroy(choicesContainer.GetChild(i).gameObject);

            if (actor != null && !actor.IsDowned && !actor.IsPermanentlyOut && !boss.ActedHeroIdsThisRound.Contains(actor.Id))
            {
                int dc = Mathf.Max(11, boss.CurrentPhase.ArmorDc + boss.ArmorDcOffset);
                CreateBossActionButton(actor.Id, BossPlayerActionType.Strike, "Saldırı (Çelik / Vuruş)", "Boss kalkanına ve canına doğrudan darbe indir.", $"{dc}+", false);
                CreateBossActionButton(actor.Id, BossPlayerActionType.SolveRune, "Rün Çöz (Kalkan Del)", "Kalkan varsa ekstra +4 hasar verir. [Rün Yankısı +3]", $"{dc}+", false);
                CreateBossActionButton(actor.Id, BossPlayerActionType.SetTrap, "Tuzak Kur (Niyet Boz)", "Boss'un sıradaki niyetini yarıya indir.", $"{dc}+", false);
                if (boss.UnlockSilentSealRoute)
                    CreateBossActionButton(actor.Id, BossPlayerActionType.BindSeal, $"Mührü Bağla ({boss.SealProgress}/{boss.SealGoal})", "Sessiz Mühür alternatif finalini ilerlet.", $"{dc}+", false);
                if (boss.UnlockBrokenCrownRoute)
                    CreateBossActionButton(actor.Id, BossPlayerActionType.ExposeBetrayal, $"İhaneti İfşa Et ({boss.ExposeProgress}/{boss.ExposeGoal})", "Kırık Tacın Hesabı finalini ilerlet.", $"{dc}+", false);
                if (actor.Role == HeroRole.Warrior)
                    CreateBossActionButton(actor.Id, BossPlayerActionType.SupportGuard, "Arkadaşı Koru (Kalkan)", "Seçilen/yaralı yoldaşın sıradaki hasarını üstlen.", "DST", false);
                if (actor.Role == HeroRole.Alchemist)
                    CreateBossActionButton(actor.Id, BossPlayerActionType.SupportCleanseAndHeal, "Arıt ve Kaldır (Simya)", "Zehir temizler ve yere düşen arkadaşı ayağa kaldırır.", "DST", false);
                if (actor.Role == HeroRole.Warrior && boss.KaelSacrificeAvailable)
                    CreateBossActionButton(actor.Id, BossPlayerActionType.KaelSacrificeStrike, "Son Fedakârlık (Kael)", "Kael 0 HP'ye inerek 18 mutlak hasar + Mühür ilerletir!", "FED", true);
            }

            CreateActionBanner(
                "BossTurunuCoz",
                "◈ Boss Turunu Çözümle (Sıradaki Niyet)",
                boss.NextIntent != null ? $"{boss.NextIntent.Title}: {boss.NextIntent.Description}" : "Düşman hamlesini uygula.",
                "TUR",
                true,
                () => RunCommand(new ResolveBossTurnCommand()));
        }

        private void CreateBossActionButton(string actorId, BossPlayerActionType actionType, string label, string desc, string badge, bool isDanger)
        {
            CreateActionBanner($"BossAct_{actionType}", label, desc, badge, isDanger, () =>
            {
                bool rollsD20 = actionType != BossPlayerActionType.SupportGuard
                                && actionType != BossPlayerActionType.SupportCleanseAndHeal
                                && actionType != BossPlayerActionType.KaelSacrificeStrike;
                if (rollsD20)
                {
                    audioManager?.PlayDiceRoll();
                    juiceController?.SetClutchFocus(true);
                }

                var res = RunCommand(new ExecuteBossPlayerActionCommand
                {
                    ActorId = actorId,
                    ActionType = actionType,
                    SelfForesightDieId = _selectedSelfDieId,
                    AllowAssistWindow = true
                });
                _selectedSelfDieId = string.Empty;

                if (res.Events.Contains("ASSIST_WINDOW_OPENED") && _state.PendingRoll != null)
                {
                    assistWindowUI?.ShowRoll(_state, _state.PendingRoll);
                }
                else if (rollsD20)
                {
                    juiceController?.SetClutchFocus(false);
                }
            });
        }

        private void CreateActionBanner(string id, string label, string desc, string rightTag, bool isDanger, System.Action onClick)
        {
            var go = new GameObject(id);
            go.transform.SetParent(choicesContainer, false);
            var rect = go.AddComponent<RectTransform>();
            rect.localScale = Vector3.one;

            var bg = go.AddComponent<Image>();
            if (uiSprites != null && uiSprites.buttonBanner != null)
            {
                bg.sprite = uiSprites.buttonBanner;
                bg.type = Image.Type.Sliced;
            }
            bg.color = isDanger
                ? new Color(0.96f, 0.80f, 0.76f, 0.98f)
                : ObsidianTheme.ParchmentTint;

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 6, 6);
            hlg.spacing = 10f;
            hlg.childControlHeight = true;
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 52f;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            go.AddComponent<GrimoireButtonFX>().CaptureCurrentAsBase();

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<TextMeshProUGUI>();
            ObsidianTheme.ApplyCrispFont(txt);
            txt.fontSize = 13.5f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = ObsidianTheme.TextPrimary;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.textWrappingMode = TextWrappingModes.Normal;
            txt.richText = true;
            txt.text = $"{label}\n<size=10.5><color=#3B2B1E>{desc}</color></size>";
            txt.raycastTarget = false;
            txt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            if (!string.IsNullOrEmpty(rightTag))
            {
                var tagGo = new GameObject("Tag");
                tagGo.transform.SetParent(go.transform, false);
                var tagTxt = tagGo.AddComponent<TextMeshProUGUI>();
                ObsidianTheme.ApplyCrispFont(tagTxt);
                tagTxt.fontSize = 11f;
                tagTxt.fontStyle = FontStyles.Bold;
                tagTxt.color = isDanger ? ObsidianTheme.StatusThreat : ObsidianTheme.HeadingAccent;
                tagTxt.alignment = TextAlignmentOptions.MidlineRight;
                tagTxt.text = rightTag;
                tagTxt.raycastTarget = false;
                var tLe = tagGo.AddComponent<LayoutElement>();
                tLe.preferredWidth = 38f;
                tLe.flexibleWidth = 0f;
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
            txt.text = $"{PartyRoleResolver.FormatTextForParty(_state, choice.Label)}\n<size=11.5><color=#3B2B1E>{PartyRoleResolver.FormatTextForParty(_state, choice.Description)}</color></size>";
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
