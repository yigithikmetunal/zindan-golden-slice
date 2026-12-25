using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Obsidian & Gold 1-5 Player Character Creator & Party Setup screen:
    /// - Solo (1-5) / Hotseat (2-5) mode toggle
    /// - Classic 4-hero preset & random party quick-fill
    /// - 1-5 interactive party slots with add/remove & Hotseat player labels
    /// - Turkish-ready TMP_InputField name + randomizer dice button
    /// - 2x3 6-class selector grid with live Class Inspector (HP, Foresight, Manipulation, Scar Synergy)
    /// - Portrait variant switcher backed by PortraitCatalog
    /// - Live tactical synergy summary + Launch Campaign (executes CreateCustomPartyCommand -> loads Chapter 1)
    /// </summary>
    public sealed class PartySetupUI : MonoBehaviour
    {
        public const string GameplaySceneName = "GoldenSlice_KulGecesi";

        [Header("Catalogs & Mode Buttons")]
        [SerializeField] private PortraitCatalog portraitCatalog;
        [SerializeField] private GrimoireUiSprites uiSprites;
        [SerializeField] private Button soloModeBtn;
        [SerializeField] private Button hotseatModeBtn;
        [SerializeField] private TextMeshProUGUI soloModeLabel;
        [SerializeField] private TextMeshProUGUI hotseatModeLabel;
        [SerializeField] private Button classicPresetBtn;
        [SerializeField] private Button randomFillBtn;

        [Header("Party Slot Strip (1-5)")]
        [SerializeField] private Transform slotStripRoot;
        [SerializeField] private Button addCharacterBtn;
        [SerializeField] private TextMeshProUGUI partyCountLabel;

        [Header("Selected Character Editor")]
        [SerializeField] private TMP_InputField nameInputField;
        [SerializeField] private Button randomNameBtn;
        [SerializeField] private Image selectedPortraitImage;
        [SerializeField] private TextMeshProUGUI portraitLabel;
        [SerializeField] private Button prevPortraitBtn;
        [SerializeField] private Button nextPortraitBtn;
        [SerializeField] private Transform classGridRoot;
        [SerializeField] private TextMeshProUGUI inspectorTitleText;
        [SerializeField] private TextMeshProUGUI inspectorStatsText;
        [SerializeField] private TextMeshProUGUI inspectorDetailsText;

        [Header("Bottom Synergy & Launch Bar")]
        [SerializeField] private TextMeshProUGUI synergySummaryText;
        [SerializeField] private TextMeshProUGUI feedbackText;
        [SerializeField] private Button launchCampaignBtn;

        private readonly List<CharacterDraft> _drafts = new List<CharacterDraft>();
        private GamePlayMode _mode = GamePlayMode.Solo;
        private int _selectedIndex;
        private int _portraitVariantIndex;
        private int _nameSeed = 1;
        private bool _suppressNameCallback;
        private IRandomProvider _rng;

        private static readonly Color ColSurface = new Color(0.098f, 0.090f, 0.125f, 0.94f);
        private static readonly Color ColElevated = new Color(0.145f, 0.130f, 0.180f, 0.98f);
        private static readonly Color ColGold = new Color(0.784f, 0.608f, 0.235f, 1f);
        private static readonly Color ColCrimson = new Color(0.722f, 0.161f, 0.184f, 1f);
        private static readonly Color ColText = new Color(0.925f, 0.898f, 0.840f, 1f);
        private static readonly Color ColMuted = new Color(0.66f, 0.62f, 0.56f, 1f);

        private void Awake()
        {
            _rng = new SystemRandomProvider();
            if (uiSprites == null) uiSprites = GrimoireUiSprites.LoadDefault();
            ApplyFonts();
            WireControls();
        }

        private void Start()
        {
            LoadClassicPreset();
        }

        private void ApplyFonts()
        {
            ObsidianTheme.ApplyCrispFont(soloModeLabel);
            ObsidianTheme.ApplyCrispFont(hotseatModeLabel);
            ObsidianTheme.ApplyCrispFont(partyCountLabel);
            ObsidianTheme.ApplyCrispFont(portraitLabel);
            ObsidianTheme.ApplyCrispFont(inspectorTitleText);
            ObsidianTheme.ApplyCrispFont(inspectorStatsText);
            ObsidianTheme.ApplyCrispFont(inspectorDetailsText);
            ObsidianTheme.ApplyCrispFont(synergySummaryText);
            ObsidianTheme.ApplyCrispFont(feedbackText);
            if (nameInputField != null)
            {
                if (nameInputField.textComponent != null) ObsidianTheme.ApplyCrispFont(nameInputField.textComponent);
                if (nameInputField.placeholder is TextMeshProUGUI ph) ObsidianTheme.ApplyCrispFont(ph);
            }
        }

        private void WireControls()
        {
            if (soloModeBtn != null) soloModeBtn.onClick.AddListener(() => SetMode(GamePlayMode.Solo));
            if (hotseatModeBtn != null) hotseatModeBtn.onClick.AddListener(() => SetMode(GamePlayMode.Hotseat));
            if (classicPresetBtn != null) classicPresetBtn.onClick.AddListener(LoadClassicPreset);
            if (randomFillBtn != null) randomFillBtn.onClick.AddListener(FillRandomParty);
            if (addCharacterBtn != null) addCharacterBtn.onClick.AddListener(AddCharacterSlot);

            if (nameInputField != null)
            {
                nameInputField.onValueChanged.AddListener(val =>
                {
                    if (_suppressNameCallback || _drafts.Count == 0) return;
                    _drafts[_selectedIndex].Name = val;
                    RefreshSlotsOnly();
                });
            }
            if (randomNameBtn != null) randomNameBtn.onClick.AddListener(AssignRandomNameToSelected);
            if (prevPortraitBtn != null) prevPortraitBtn.onClick.AddListener(() => CyclePortrait(-1));
            if (nextPortraitBtn != null) nextPortraitBtn.onClick.AddListener(() => CyclePortrait(+1));
            if (launchCampaignBtn != null) launchCampaignBtn.onClick.AddListener(LaunchCampaign);
        }

        private void SetMode(GamePlayMode nextMode)
        {
            _mode = nextMode;
            if (_mode == GamePlayMode.Hotseat && _drafts.Count < 2)
            {
                AddCharacterSlot();
            }
            UpdatePlayerLabels();
            RefreshAll();
        }

        public void LoadClassicPreset()
        {
            _drafts.Clear();
            _drafts.Add(new CharacterDraft { Name = "Kael", ClassType = CharacterClassType.Warrior, PortraitId = "warrior_01" });
            _drafts.Add(new CharacterDraft { Name = "Mira", ClassType = CharacterClassType.Mage, PortraitId = "mage_01" });
            _drafts.Add(new CharacterDraft { Name = "Doran", ClassType = CharacterClassType.Scout, PortraitId = "scout_01" });
            _drafts.Add(new CharacterDraft { Name = "Vex", ClassType = CharacterClassType.Alchemist, PortraitId = "alchemist_01" });
            _selectedIndex = 0;
            UpdatePlayerLabels();
            SetFeedback("Klasik 4'lü ekip yüklendi. İstediğin gibi düzenleyebilir veya doğrudan başlayabilirsin.");
            RefreshAll();
        }

        private void FillRandomParty()
        {
            int targetCount = _mode == GamePlayMode.Solo
                ? _rng.NextInt(1, 6)
                : _rng.NextInt(2, 6);
            var classes = ClassDefinitionCatalog.All.Select(c => c.ClassType).ToList();
            _drafts.Clear();
            for (int i = 0; i < targetCount; i++)
            {
                var cls = classes[_rng.NextInt(0, classes.Count)];
                int v = _rng.NextInt(0, 2);
                _drafts.Add(new CharacterDraft
                {
                    Name = ClassDefinitionCatalog.GetDefaultName(cls, _rng.NextInt(0, 5)),
                    ClassType = cls,
                    PortraitId = ClassDefinitionCatalog.GetDefaultPortraitId(cls, v)
                });
            }
            _selectedIndex = 0;
            UpdatePlayerLabels();
            SetFeedback($"{targetCount} kişilik rastgele ekip oluşturuldu.");
            RefreshAll();
        }

        private void AddCharacterSlot()
        {
            if (_drafts.Count >= ClassDefinitionCatalog.MaxPartySize)
            {
                SetFeedback("Parti en fazla 5 karakter olabilir.");
                return;
            }
            var used = new HashSet<CharacterClassType>(_drafts.Select(d => d.ClassType));
            var nextClass = ClassDefinitionCatalog.All.FirstOrDefault(c => !used.Contains(c.ClassType))?.ClassType
                            ?? CharacterClassType.Bard;
            int idx = _drafts.Count;
            _drafts.Add(new CharacterDraft
            {
                Name = ClassDefinitionCatalog.GetDefaultName(nextClass, idx),
                ClassType = nextClass,
                PortraitId = ClassDefinitionCatalog.GetDefaultPortraitId(nextClass, 0)
            });
            _selectedIndex = _drafts.Count - 1;
            UpdatePlayerLabels();
            RefreshAll();
        }

        private void RemoveCharacterSlot(int index)
        {
            int minSize = _mode == GamePlayMode.Hotseat ? 2 : ClassDefinitionCatalog.MinPartySize;
            if (_drafts.Count <= minSize)
            {
                SetFeedback(_mode == GamePlayMode.Hotseat
                    ? "Hotseat modunda en az 2 oyuncu gereklidir."
                    : "Partide en az 1 karakter kalmalıdır.");
                return;
            }
            _drafts.RemoveAt(index);
            _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _drafts.Count - 1);
            UpdatePlayerLabels();
            RefreshAll();
        }

        private void AssignRandomNameToSelected()
        {
            if (_drafts.Count == 0) return;
            var d = _drafts[_selectedIndex];
            _nameSeed++;
            d.Name = ClassDefinitionCatalog.GetDefaultName(d.ClassType, _nameSeed);
            RefreshAll();
        }

        private void CyclePortrait(int delta)
        {
            if (_drafts.Count == 0) return;
            var d = _drafts[_selectedIndex];
            var def = ClassDefinitionCatalog.Get(d.ClassType);
            _portraitVariantIndex = (_portraitVariantIndex + delta + def.PortraitIds.Count) % def.PortraitIds.Count;
            d.PortraitId = def.PortraitIds[_portraitVariantIndex];
            RefreshEditor();
            RefreshSlotsOnly();
        }

        private void SelectClass(CharacterClassType classType)
        {
            if (_drafts.Count == 0) return;
            var d = _drafts[_selectedIndex];
            d.ClassType = classType;
            d.PortraitId = ClassDefinitionCatalog.GetDefaultPortraitId(classType, _portraitVariantIndex);
            RefreshAll();
        }

        private void UpdatePlayerLabels()
        {
            for (int i = 0; i < _drafts.Count; i++)
            {
                _drafts[i].PlayerLabel = _mode == GamePlayMode.Hotseat ? $"Oyuncu {i + 1}" : "Solo";
            }
        }

        private void RefreshAll()
        {
            RefreshModeButtons();
            RefreshSlotsOnly();
            RefreshEditor();
            RefreshClassGrid();
            RefreshSynergyBar();
        }

        private void RefreshModeButtons()
        {
            bool isSolo = _mode == GamePlayMode.Solo;
            if (soloModeBtn != null && soloModeBtn.targetGraphic is Image sImg)
                sImg.color = isSolo ? ColGold : ColSurface;
            if (soloModeLabel != null)
                soloModeLabel.color = isSolo ? ObsidianTheme.TextPrimary : ColText;

            if (hotseatModeBtn != null && hotseatModeBtn.targetGraphic is Image hImg)
                hImg.color = !isSolo ? ColCrimson : ColSurface;
            if (hotseatModeLabel != null)
                hotseatModeLabel.color = ColText;

            if (partyCountLabel != null)
                partyCountLabel.text = $"PARTİ: {_drafts.Count} / {ClassDefinitionCatalog.MaxPartySize}";
            if (addCharacterBtn != null)
                addCharacterBtn.interactable = _drafts.Count < ClassDefinitionCatalog.MaxPartySize;
        }

        private void RefreshSlotsOnly()
        {
            if (slotStripRoot == null) return;
            for (int i = slotStripRoot.childCount - 1; i >= 0; i--)
                Destroy(slotStripRoot.GetChild(i).gameObject);

            for (int i = 0; i < _drafts.Count; i++)
            {
                int idx = i;
                var d = _drafts[i];
                var def = ClassDefinitionCatalog.Get(d.ClassType);
                bool selected = i == _selectedIndex;

                var card = new GameObject($"Slot_{i + 1}");
                card.transform.SetParent(slotStripRoot, false);
                var img = card.AddComponent<Image>();
                img.color = selected ? ColElevated : ColSurface;
                var outl = card.AddComponent<Outline>();
                outl.effectDistance = new Vector2(selected ? 2f : 1f, selected ? -2f : -1f);
                outl.effectColor = selected ? ColGold : new Color(0.78f, 0.61f, 0.24f, 0.25f);

                var le = card.AddComponent<LayoutElement>();
                le.preferredWidth = 220f;
                le.minHeight = 90f;

                var btn = card.AddComponent<Button>();
                btn.onClick.AddListener(() => { _selectedIndex = idx; RefreshAll(); });

                var hlg = card.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(8, 8, 8, 8);
                hlg.spacing = 8f;
                hlg.childControlHeight = true;
                hlg.childControlWidth = true;
                hlg.childForceExpandWidth = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                var pGo = new GameObject("Portrait");
                pGo.transform.SetParent(card.transform, false);
                var pImg = pGo.AddComponent<Image>();
                pImg.sprite = portraitCatalog != null ? portraitCatalog.GetPortrait(d.PortraitId, d.ClassType) : null;
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;
                var pLe = pGo.AddComponent<LayoutElement>();
                pLe.preferredWidth = 54f;
                pLe.preferredHeight = 70f;
                pLe.flexibleWidth = 0f;

                var tGo = new GameObject("Info");
                tGo.transform.SetParent(card.transform, false);
                var txt = tGo.AddComponent<TextMeshProUGUI>();
                ObsidianTheme.ApplyCrispFont(txt);
                txt.fontSize = 12.5f;
                txt.fontStyle = FontStyles.Bold;
                txt.color = selected ? ColGold : ColText;
                txt.richText = true;
                txt.alignment = TextAlignmentOptions.MidlineLeft;
                string showName = string.IsNullOrWhiteSpace(d.Name) ? def.DisplayName : d.Name;
                txt.text = $"{showName}\n<size=10><color=#C8BEB0>{def.DisplayName}</color></size>\n<size=9><color=#B88B44>{d.PlayerLabel}</color></size>";
                txt.raycastTarget = false;
                tGo.AddComponent<LayoutElement>().flexibleWidth = 1f;

                var rmGo = new GameObject("Remove");
                rmGo.transform.SetParent(card.transform, false);
                var rmImg = rmGo.AddComponent<Image>();
                rmImg.color = new Color(0.45f, 0.12f, 0.14f, 0.90f);
                var rmLe = rmGo.AddComponent<LayoutElement>();
                rmLe.preferredWidth = 24f;
                rmLe.preferredHeight = 24f;
                rmLe.flexibleWidth = 0f;
                var rmBtn = rmGo.AddComponent<Button>();
                rmBtn.onClick.AddListener(() => RemoveCharacterSlot(idx));
                var rmTxtGo = new GameObject("X");
                rmTxtGo.transform.SetParent(rmGo.transform, false);
                var rmTxt = rmTxtGo.AddComponent<TextMeshProUGUI>();
                ObsidianTheme.ApplyCrispFont(rmTxt);
                rmTxt.text = "×";
                rmTxt.fontSize = 15f;
                rmTxt.fontStyle = FontStyles.Bold;
                rmTxt.color = ColText;
                rmTxt.alignment = TextAlignmentOptions.Center;
                rmTxt.raycastTarget = false;
                Stretch(rmTxt.rectTransform);
            }
        }

        private void RefreshEditor()
        {
            if (_drafts.Count == 0) return;
            var d = _drafts[_selectedIndex];
            var def = ClassDefinitionCatalog.Get(d.ClassType);

            _suppressNameCallback = true;
            if (nameInputField != null) nameInputField.text = d.Name;
            _suppressNameCallback = false;

            if (selectedPortraitImage != null)
            {
                selectedPortraitImage.sprite = portraitCatalog != null
                    ? portraitCatalog.GetPortrait(d.PortraitId, d.ClassType)
                    : null;
            }
            if (portraitLabel != null)
                portraitLabel.text = $"Portre: {d.PortraitId}";

            int hpPreview = def.BaseHp + (_drafts.Count == 1 ? ClassDefinitionCatalog.SoloBonusHp : 0);
            int dicePreview = _drafts.Count == 1 ? ForesightPool.SoloDicePerCharacter : ForesightPool.DicePerCharacter;

            if (inspectorTitleText != null)
                inspectorTitleText.text = $"{def.DisplayName.ToUpperInvariant()}  <size=13><color=#C89B3C>• {def.ShortTag}</color></size>";
            if (inspectorStatsText != null)
                inspectorStatsText.text = $"Başlangıç Canı: <b>{hpPreview} HP</b>   •   Öngörü Havuzu: <b>{dicePreview} × d6</b>   •   Temel Mod: <b>+{def.BaseModifier}</b>";
            if (inspectorDetailsText != null)
                inspectorDetailsText.text =
                    $"<b>Özel Zar Manipülasyonu:</b>\n{def.ManipulationSummary}\n\n" +
                    $"<b>Hikâye Uzmanlığı:</b>\n{def.StorySpecialty}\n\n" +
                    $"<b>İmza Kalıcı İz Sinerjisi:</b> <color=#E0A84C>{def.SignatureScarName}</color>";
        }

        private void RefreshClassGrid()
        {
            if (classGridRoot == null || _drafts.Count == 0) return;
            for (int i = classGridRoot.childCount - 1; i >= 0; i--)
                Destroy(classGridRoot.GetChild(i).gameObject);

            var activeType = _drafts[_selectedIndex].ClassType;
            foreach (var def in ClassDefinitionCatalog.All)
            {
                bool isSel = def.ClassType == activeType;
                var cls = def.ClassType;
                Color accent = ColorUtility.TryParseHtmlString(def.AccentHex, out Color ac) ? ac : ColGold;

                var go = new GameObject($"Class_{cls}");
                go.transform.SetParent(classGridRoot, false);
                var img = go.AddComponent<Image>();
                img.color = isSel ? Color.Lerp(ColElevated, accent, 0.28f) : ColSurface;
                var outl = go.AddComponent<Outline>();
                outl.effectDistance = new Vector2(isSel ? 2f : 1f, isSel ? -2f : -1f);
                outl.effectColor = isSel ? ColGold : new Color(0.78f, 0.61f, 0.24f, 0.22f);

                var btn = go.AddComponent<Button>();
                btn.onClick.AddListener(() => SelectClass(cls));

                var hlg = go.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(10, 10, 8, 8);
                hlg.spacing = 8f;
                hlg.childControlHeight = true;
                hlg.childControlWidth = true;
                hlg.childForceExpandWidth = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                if (uiSprites != null)
                {
                    var crest = uiSprites.GetClassCrest(def.Role);
                    if (crest != null)
                    {
                        var cGo = new GameObject("Crest");
                        cGo.transform.SetParent(go.transform, false);
                        var cImg = cGo.AddComponent<Image>();
                        cImg.sprite = crest;
                        cImg.preserveAspect = true;
                        cImg.raycastTarget = false;
                        var cLe = cGo.AddComponent<LayoutElement>();
                        cLe.preferredWidth = 34f;
                        cLe.preferredHeight = 34f;
                        cLe.flexibleWidth = 0f;
                    }
                }

                var tGo = new GameObject("Label");
                tGo.transform.SetParent(go.transform, false);
                var txt = tGo.AddComponent<TextMeshProUGUI>();
                ObsidianTheme.ApplyCrispFont(txt);
                txt.fontSize = 13f;
                txt.fontStyle = FontStyles.Bold;
                txt.color = isSel ? ColGold : ColText;
                txt.richText = true;
                txt.alignment = TextAlignmentOptions.MidlineLeft;
                txt.text = $"{def.DisplayName}\n<size=10><color=#C8BEB0>{def.ShortTag} • {def.BaseHp} HP</color></size>";
                txt.raycastTarget = false;
                tGo.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        private void RefreshSynergyBar()
        {
            if (synergySummaryText != null)
            {
                synergySummaryText.text = ClassDefinitionCatalog.BuildPartySynergySummary(_drafts.Select(d => d.ClassType));
            }
        }

        private void SetFeedback(string msg)
        {
            if (feedbackText != null) feedbackText.text = msg;
        }

        public void LaunchCampaign()
        {
            var state = new PartyState();
            var cmd = new CreateCustomPartyCommand
            {
                PlayMode = _mode,
                CampaignMode = true,
                Drafts = _drafts.Select(d => new CharacterDraft
                {
                    Name = d.Name,
                    ClassType = d.ClassType,
                    PortraitId = d.PortraitId,
                    PlayerLabel = d.PlayerLabel
                }).ToList()
            };

            var res = CommandProcessor.Execute(state, cmd, _rng);
            if (!res.Success)
            {
                SetFeedback(res.Message);
                return;
            }

            var session = CampaignSessionManager.EnsureExists();
            session.ActivePartyState = state;
            SceneManager.LoadScene(GameplaySceneName);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }
    }
}
