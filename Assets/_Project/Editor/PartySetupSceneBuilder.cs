using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Zindan.Core;
using Zindan.Stage;
using Zindan.UI;

namespace Zindan.Editor
{
    /// <summary>
    /// One-click Character Creator & Party Setup scene builder:
    /// - Tools/Zindan/Build Party Setup Scene
    /// - Tools/Zindan/Build Full Campaign Flow (Setup + Chapters)
    /// Builds Assets/_Project/Scenes/PartySetup.unity with dimmed Altın Kadeh Hanı backdrop,
    /// URP-safe TwoConstants ash particles, Turkish TMP font, and PortraitCatalog backed by
    /// Assets/_Project/Art/Portraits/Heroes/.
    /// </summary>
    public static class PartySetupSceneBuilder
    {
        public const string PartySetupScenePath = "Assets/_Project/Scenes/PartySetup.unity";
        public const string GameplayScenePath = "Assets/_Project/Scenes/GoldenSlice_KulGecesi.unity";

        private const string HeroesDir = "Assets/_Project/Art/Portraits/Heroes";
        private const string TavernBgPath = "Assets/_Project/Art/Environments/Tavern_BG.png";
        private const string ParticleMatPath = "Assets/_Project/Art/UI/ZindanParticleGlow.mat";
        private const string LitMatPath = "Assets/_Project/Art/Environments/ZindanSpriteLit2D.mat";
        private const string TurkishFontPath = "Assets/_Project/Resources/ZindanTurkishSDF.asset";

        [MenuItem("Tools/Zindan/Build Full Campaign Flow (Setup + Chapters)")]
        public static void BuildFullCampaignFlow()
        {
            GoldenSliceSceneBuilder.BuildGoldenSliceScene();
            BuildPartySetupScene();
            EnsureBuildSettingsOrder();
            Debug.Log("[Zindan] Full Campaign Flow ready: [0] PartySetup.unity -> [1] GoldenSlice_KulGecesi.unity");
        }

        [MenuItem("Tools/Zindan/Build Party Setup Scene")]
        public static void BuildPartySetupScene()
        {
            EnsureHeroPortraitPlaceholders();
            GrimoireUiSprites uiSprites = GrimoireUiAssetGenerator.GenerateAll();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TurkishFontPath)
                                 ?? Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            ObsidianTheme.SetPreferredFont(font);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Camera + AudioListener
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.backgroundColor = new Color(0.055f, 0.051f, 0.067f, 1f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            // 2. Dimmed Altın Kadeh Hanı atmospheric backdrop + URP Light2D + TwoConstants ash particles
            var bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TavernBgPath);
            var litMat = AssetDatabase.LoadAssetAtPath<Material>(LitMatPath);
            if (bgSprite != null)
            {
                var bgGo = new GameObject("Backdrop_TavernBG");
                var sr = bgGo.AddComponent<SpriteRenderer>();
                sr.sprite = bgSprite;
                sr.sortingOrder = -10;
                sr.color = new Color(0.45f, 0.40f, 0.38f, 1f);
                if (litMat != null) sr.sharedMaterial = litMat;
                float targetH = 5.4f * 2f * 1.1f;
                float targetW = targetH * (16f / 9f);
                float uniform = Mathf.Max(targetW / Mathf.Max(0.01f, bgSprite.bounds.size.x), targetH / Mathf.Max(0.01f, bgSprite.bounds.size.y));
                bgGo.transform.localScale = new Vector3(uniform, uniform, 1f);
            }

            var gLightGo = new GameObject("GlobalLight2D");
            var gLight = gLightGo.AddComponent<Light2D>();
            gLight.lightType = Light2D.LightType.Global;
            gLight.color = new Color(0.28f, 0.24f, 0.32f, 1f);
            gLight.intensity = 0.55f;

            var warmLightGo = new GameObject("HearthGlowLight2D");
            warmLightGo.transform.position = new Vector3(5.5f, -2.2f, 0f);
            var wLight = warmLightGo.AddComponent<Light2D>();
            wLight.lightType = Light2D.LightType.Point;
            wLight.color = new Color(1.0f, 0.55f, 0.20f, 1f);
            wLight.intensity = 1.0f;
            wLight.pointLightOuterRadius = 14f;
            var flicker = warmLightGo.AddComponent<FlickerLight2D>();
            flicker.Configure(new Color(1.0f, 0.55f, 0.20f), new Color(0.85f, 0.28f, 0.14f), 1.0f, 0.12f, 1.9f);

            var psMat = AssetDatabase.LoadAssetAtPath<Material>(ParticleMatPath);
            if (psMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
                psMat = new Material(sh);
            }
            var psGo = new GameObject("RisingAshParticles");
            psGo.transform.position = new Vector3(0f, -4.5f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = new Color(1.0f, 0.62f, 0.28f, 0.48f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.0f, 0.08f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var em = ps.emission;
            em.rateOverTime = 14f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 1.5f, 1f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            vel.y = new ParticleSystem.MinMaxCurve(0.32f, 0.85f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null) { psr.sharedMaterial = psMat; psr.sortingOrder = -2; }

            // 3. EventSystem & Session Manager
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            var sessionGo = new GameObject("CampaignSessionManager");
            sessionGo.AddComponent<CampaignSessionManager>();

            var catalogGo = new GameObject("PortraitCatalog");
            var catalog = catalogGo.AddComponent<PortraitCatalog>();
            catalog.SetEntries(LoadHeroPortraitEntries());

            // 4. Canvas (1920x1080, Scale With Screen Size, match=0.5)
            var canvasGo = new GameObject("PartySetupCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Color colVoid = new Color(0.055f, 0.051f, 0.067f, 0.62f);
            Color colSurface = new Color(0.098f, 0.090f, 0.125f, 0.94f);
            Color colGold = new Color(0.784f, 0.608f, 0.235f, 1f);
            Color colCrimson = new Color(0.722f, 0.161f, 0.184f, 1f);
            Color colText = new Color(0.925f, 0.898f, 0.840f, 1f);
            Color colMuted = new Color(0.68f, 0.64f, 0.58f, 1f);

            var shade = MakePanel(canvasGo.transform, "BackdropVignette", colVoid);
            shade.GetComponent<Image>().raycastTarget = false;
            Stretch(shade.GetComponent<RectTransform>());

            var root = new GameObject("LayoutRoot");
            root.transform.SetParent(canvasGo.transform, false);
            Stretch(root.AddComponent<RectTransform>());
            var rVlg = root.AddComponent<VerticalLayoutGroup>();
            rVlg.padding = new RectOffset(44, 44, 26, 26);
            rVlg.spacing = 14f;
            rVlg.childControlHeight = true;
            rVlg.childControlWidth = true;
            rVlg.childForceExpandHeight = false;

            // ---- TOP BAR ----
            var topBar = MakePanel(root.transform, "TopBar", colSurface);
            AddOutline(topBar, colGold, 0.35f);
            topBar.AddComponent<LayoutElement>().minHeight = 68f;
            var tbHlg = topBar.AddComponent<HorizontalLayoutGroup>();
            tbHlg.padding = new RectOffset(22, 22, 10, 10);
            tbHlg.spacing = 12f;
            tbHlg.childControlHeight = true;
            tbHlg.childControlWidth = false;
            tbHlg.childForceExpandWidth = false;
            tbHlg.childAlignment = TextAnchor.MiddleLeft;

            var title = MakeTmp(topBar.transform, "ZİNDAN: KÜL GECESİ  <size=14><color=#C89B3C>• PARTİ KURULUMU</color></size>", 24, colText, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, font);
            title.richText = true;
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var (soloBtn, soloLbl) = MakeButton(topBar.transform, "Tek Kişilik (Solo)", colGold, ObsidianTheme.TextPrimary, 195f, 44f, font);
            var (hotseatBtn, hotseatLbl) = MakeButton(topBar.transform, "Aynı Masa (Hotseat)", colSurface, colText, 210f, 44f, font);
            var (classicBtn, _) = MakeButton(topBar.transform, "Klasik 4'lü Ekip", colSurface, colGold, 180f, 44f, font);
            var (randBtn, _) = MakeButton(topBar.transform, "Rastgele Ekip", colSurface, colText, 165f, 44f, font);

            // ---- 1-5 PARTY SLOT STRIP ----
            var slotBar = MakePanel(root.transform, "PartySlotBar", colSurface);
            AddOutline(slotBar, colGold, 0.28f);
            slotBar.AddComponent<LayoutElement>().minHeight = 112f;
            var sbHlg = slotBar.AddComponent<HorizontalLayoutGroup>();
            sbHlg.padding = new RectOffset(18, 18, 10, 10);
            sbHlg.spacing = 12f;
            sbHlg.childControlHeight = true;
            sbHlg.childControlWidth = false;
            sbHlg.childForceExpandWidth = false;
            sbHlg.childAlignment = TextAnchor.MiddleLeft;

            var slotsRoot = new GameObject("SlotsContainer");
            slotsRoot.transform.SetParent(slotBar.transform, false);
            var slHlg = slotsRoot.AddComponent<HorizontalLayoutGroup>();
            slHlg.spacing = 10f;
            slHlg.childControlHeight = true;
            slHlg.childControlWidth = false;
            slHlg.childForceExpandWidth = false;
            slotsRoot.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var rightSlotCtrl = new GameObject("SlotControls");
            rightSlotCtrl.transform.SetParent(slotBar.transform, false);
            var rscVlg = rightSlotCtrl.AddComponent<VerticalLayoutGroup>();
            rscVlg.spacing = 6f;
            rscVlg.childControlHeight = true;
            rscVlg.childControlWidth = true;
            rightSlotCtrl.AddComponent<LayoutElement>().preferredWidth = 190f;
            var countLbl = MakeTmp(rightSlotCtrl.transform, "PARTİ: 4 / 5", 13, colGold, FontStyles.Bold, TextAlignmentOptions.Center, font);
            var (addBtn, _) = MakeButton(rightSlotCtrl.transform, "+ Karakter Ekle", colCrimson, colText, 186f, 42f, font);

            // ---- CENTER CHARACTER EDITOR DESK ----
            var editorRow = new GameObject("CharacterEditorDesk");
            editorRow.transform.SetParent(root.transform, false);
            editorRow.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var erHlg = editorRow.AddComponent<HorizontalLayoutGroup>();
            erHlg.spacing = 16f;
            erHlg.childControlHeight = true;
            erHlg.childControlWidth = true;
            erHlg.childForceExpandWidth = false;

            // Left: Portrait Preview & Switcher
            var leftCard = MakePanel(editorRow.transform, "PortraitCard", colSurface);
            AddOutline(leftCard, colGold, 0.30f);
            leftCard.AddComponent<LayoutElement>().preferredWidth = 340f;
            var lcVlg = leftCard.AddComponent<VerticalLayoutGroup>();
            lcVlg.padding = new RectOffset(22, 22, 22, 22);
            lcVlg.spacing = 12f;
            lcVlg.childControlHeight = true;
            lcVlg.childControlWidth = true;
            lcVlg.childForceExpandHeight = false;

            var portGo = new GameObject("SelectedPortrait");
            portGo.transform.SetParent(leftCard.transform, false);
            var portImg = portGo.AddComponent<Image>();
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;
            portGo.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var portLbl = MakeTmp(leftCard.transform, "Portre: warrior_01", 12, colMuted, FontStyles.Normal, TextAlignmentOptions.Center, font);
            var pBtnRow = new GameObject("PortraitSwitchRow");
            pBtnRow.transform.SetParent(leftCard.transform, false);
            var pbHlg = pBtnRow.AddComponent<HorizontalLayoutGroup>();
            pbHlg.spacing = 10f;
            pbHlg.childAlignment = TextAnchor.MiddleCenter;
            pBtnRow.AddComponent<LayoutElement>().minHeight = 42f;
            var (prevPortBtn, _) = MakeButton(pBtnRow.transform, "◀ Önceki", colSurface, colGold, 130f, 40f, font);
            var (nextPortBtn, _) = MakeButton(pBtnRow.transform, "Sonraki ▶", colSurface, colGold, 130f, 40f, font);

            // Middle: Name Input + 2x3 6-Class Grid
            var midCard = MakePanel(editorRow.transform, "ClassSelectorCard", colSurface);
            AddOutline(midCard, colGold, 0.28f);
            midCard.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var mcVlg = midCard.AddComponent<VerticalLayoutGroup>();
            mcVlg.padding = new RectOffset(24, 24, 22, 22);
            mcVlg.spacing = 14f;
            mcVlg.childControlHeight = true;
            mcVlg.childControlWidth = true;
            mcVlg.childForceExpandHeight = false;

            var nameHeader = MakeTmp(midCard.transform, "KARAKTER ADI", 13, colGold, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, font);
            var nameRow = new GameObject("NameInputRow");
            nameRow.transform.SetParent(midCard.transform, false);
            var nrHlg = nameRow.AddComponent<HorizontalLayoutGroup>();
            nrHlg.spacing = 10f;
            nrHlg.childControlHeight = true;
            nrHlg.childControlWidth = true;
            nrHlg.childForceExpandWidth = false;
            nameRow.AddComponent<LayoutElement>().minHeight = 48f;

            var inputField = CreateCrispTmpInput(nameRow.transform, font, colText, colMuted);
            inputField.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var (randNameBtn, _) = MakeButton(nameRow.transform, "Zar (Rastgele İsim)", colGold, ObsidianTheme.TextPrimary, 195f, 46f, font);

            MakeTmp(midCard.transform, "SINIF SEÇİMİ (6 SINIF)", 13, colGold, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, font);

            var classGridGo = new GameObject("ClassGrid_2x3");
            classGridGo.transform.SetParent(midCard.transform, false);
            var grid = classGridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(360f, 112f);
            grid.spacing = new Vector2(14f, 14f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            classGridGo.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // Right: Class Inspector Panel
            var rightCard = MakePanel(editorRow.transform, "ClassInspectorCard", colSurface);
            AddOutline(rightCard, colGold, 0.30f);
            rightCard.AddComponent<LayoutElement>().preferredWidth = 420f;
            var rcVlg = rightCard.AddComponent<VerticalLayoutGroup>();
            rcVlg.padding = new RectOffset(24, 24, 24, 24);
            rcVlg.spacing = 12f;
            rcVlg.childControlHeight = true;
            rcVlg.childControlWidth = true;
            rcVlg.childForceExpandHeight = false;

            var inspTitle = MakeTmp(rightCard.transform, "SAVAŞÇI", 20, colText, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, font);
            inspTitle.richText = true;
            var inspStats = MakeTmp(rightCard.transform, "", 13.5f, colGold, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, font);
            inspStats.richText = true;
            var div = MakePanel(rightCard.transform, "Divider", new Color(0.784f, 0.608f, 0.235f, 0.35f));
            div.AddComponent<LayoutElement>().minHeight = 2f;
            var inspDetails = MakeTmp(rightCard.transform, "", 14.5f, colText, FontStyles.Normal, TextAlignmentOptions.TopLeft, font);
            inspDetails.richText = true;
            inspDetails.textWrappingMode = TextWrappingModes.Normal;
            inspDetails.lineSpacing = 4f;
            inspDetails.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // ---- BOTTOM SYNERGY & LAUNCH BAR ----
            var bottomBar = MakePanel(root.transform, "BottomLaunchBar", colSurface);
            AddOutline(bottomBar, colGold, 0.40f);
            bottomBar.AddComponent<LayoutElement>().minHeight = 82f;
            var bbHlg = bottomBar.AddComponent<HorizontalLayoutGroup>();
            bbHlg.padding = new RectOffset(24, 24, 12, 12);
            bbHlg.spacing = 18f;
            bbHlg.childControlHeight = true;
            bbHlg.childControlWidth = true;
            bbHlg.childForceExpandWidth = false;
            bbHlg.childAlignment = TextAnchor.MiddleLeft;

            var bLeft = new GameObject("SynergyLeft");
            bLeft.transform.SetParent(bottomBar.transform, false);
            bLeft.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var blVlg = bLeft.AddComponent<VerticalLayoutGroup>();
            blVlg.spacing = 4f;
            var synTxt = MakeTmp(bLeft.transform, "Ön Saf: Var  |  Gizem: Var  |  Keşif: Var  |  Şifa: Var", 14.5f, colGold, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, font);
            var fbTxt = MakeTmp(bLeft.transform, "", 12.5f, colMuted, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, font);

            var (launchBtn, _) = MakeButton(bottomBar.transform, "SEFERİ BAŞLAT (Kül Gecesi)", colCrimson, colText, 360f, 54f, font);
            AddOutline(launchBtn.gameObject, colGold, 0.90f);

            // Wire PartySetupUI
            var setupUi = canvasGo.AddComponent<PartySetupUI>();
            Wire(setupUi, "portraitCatalog", catalog);
            Wire(setupUi, "uiSprites", uiSprites);
            Wire(setupUi, "soloModeBtn", soloBtn);
            Wire(setupUi, "hotseatModeBtn", hotseatBtn);
            Wire(setupUi, "soloModeLabel", soloLbl);
            Wire(setupUi, "hotseatModeLabel", hotseatLbl);
            Wire(setupUi, "classicPresetBtn", classicBtn);
            Wire(setupUi, "randomFillBtn", randBtn);
            Wire(setupUi, "slotStripRoot", slotsRoot.transform);
            Wire(setupUi, "addCharacterBtn", addBtn);
            Wire(setupUi, "partyCountLabel", countLbl);
            Wire(setupUi, "nameInputField", inputField);
            Wire(setupUi, "randomNameBtn", randNameBtn);
            Wire(setupUi, "selectedPortraitImage", portImg);
            Wire(setupUi, "portraitLabel", portLbl);
            Wire(setupUi, "prevPortraitBtn", prevPortBtn);
            Wire(setupUi, "nextPortraitBtn", nextPortBtn);
            Wire(setupUi, "classGridRoot", classGridGo.transform);
            Wire(setupUi, "inspectorTitleText", inspTitle);
            Wire(setupUi, "inspectorStatsText", inspStats);
            Wire(setupUi, "inspectorDetailsText", inspDetails);
            Wire(setupUi, "synergySummaryText", synTxt);
            Wire(setupUi, "feedbackText", fbTxt);
            Wire(setupUi, "launchCampaignBtn", launchBtn);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, PartySetupScenePath);
            EnsureBuildSettingsOrder();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Zindan] PartySetup scene saved ({saved}) at {PartySetupScenePath}!");
        }

        public static void EnsureBuildSettingsOrder()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(PartySetupScenePath))
                scenes.Add(new EditorBuildSettingsScene(PartySetupScenePath, true));
            if (File.Exists(GameplayScenePath))
                scenes.Add(new EditorBuildSettingsScene(GameplayScenePath, true));
            if (scenes.Count > 0)
                EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureHeroPortraitPlaceholders()
        {
            if (!Directory.Exists(HeroesDir)) Directory.CreateDirectory(HeroesDir);
            bool changed = false;

            foreach (var def in ClassDefinitionCatalog.All)
            {
                Color accent = ColorUtility.TryParseHtmlString(def.AccentHex, out Color ac) ? ac : new Color(0.78f, 0.61f, 0.24f);
                for (int v = 0; v < def.PortraitIds.Count; v++)
                {
                    string fileName = $"Hero_{def.ClassType}_{v + 1:00}.png";
                    string fullPath = Path.Combine(HeroesDir, fileName).Replace("\\", "/");
                    if (!File.Exists(fullPath))
                    {
                        WriteProceduralHeroPortrait(fullPath, def.ClassType, accent, v == 1);
                        changed = true;
                    }
                }
            }

            if (changed) AssetDatabase.Refresh();
        }

        private static List<PortraitEntry> LoadHeroPortraitEntries()
        {
            var list = new List<PortraitEntry>();
            foreach (var def in ClassDefinitionCatalog.All)
            {
                for (int v = 0; v < def.PortraitIds.Count; v++)
                {
                    string fileName = $"Hero_{def.ClassType}_{v + 1:00}.png";
                    string assetPath = $"{HeroesDir}/{fileName}";
                    if (File.Exists(assetPath))
                    {
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                        var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                        if (imp != null)
                        {
                            imp.textureType = TextureImporterType.Sprite;
                            imp.spriteImportMode = SpriteImportMode.Single;
                            imp.filterMode = FilterMode.Bilinear;
                            imp.mipmapEnabled = false;
                            imp.SaveAndReimport();
                        }
                        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                        if (sp != null)
                        {
                            list.Add(new PortraitEntry
                            {
                                portraitId = def.PortraitIds[v],
                                classType = def.ClassType,
                                sprite = sp
                            });
                        }
                    }
                }
            }
            return list;
        }

        private static void WriteProceduralHeroPortrait(string path, CharacterClassType cls, Color accent, bool alt)
        {
            const int w = 256, h = 320;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color bgTop = new Color(0.08f, 0.07f, 0.11f, 1f);
            Color bgBot = Color.Lerp(new Color(0.04f, 0.03f, 0.05f, 1f), accent, alt ? 0.28f : 0.19f);
            Color sil = new Color(0.07f, 0.06f, 0.09f, 1f);
            Color rim = Color.Lerp(accent, new Color(0.95f, 0.88f, 0.72f), 0.35f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float dx = (nx - 0.5f) * 2f;
                    float glow = Mathf.Exp(-(dx * dx + Mathf.Pow((ny - 0.62f) * 1.8f, 2f)) * 1.3f);
                    Color c = Color.Lerp(bgBot, bgTop, ny) + accent * (glow * 0.24f);

                    bool head = Vector2.Distance(new Vector2(dx, (ny - 0.62f) * 1.35f), Vector2.zero) < (alt ? 0.27f : 0.30f);
                    bool body = Mathf.Abs(dx) < (0.72f - Mathf.Max(0f, ny - 0.10f) * 1.0f) && ny < 0.48f;
                    bool hood = (cls == CharacterClassType.Rogue || cls == CharacterClassType.Mage || cls == CharacterClassType.Bard)
                                && Mathf.Abs(dx) < 0.42f && ny > 0.54f && ny < 0.88f
                                && Vector2.Distance(new Vector2(dx, (ny - 0.64f) * 1.15f), Vector2.zero) < 0.39f;

                    if (head || body || hood)
                    {
                        c = Color.Lerp(sil, rim, Mathf.Pow(Mathf.Clamp01(Mathf.Abs(dx) * 1.25f), 2.8f) * 0.72f);
                        if (Mathf.Abs(ny - 0.63f) < 0.015f && Mathf.Abs(dx) > 0.06f && Mathf.Abs(dx) < 0.16f)
                            c = Color.Lerp(accent, Color.white, 0.5f);
                    }

                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (edge < 5) c = new Color(0.784f, 0.608f, 0.235f, 0.90f);
                    tex.SetPixel(x, y, new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f));
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static TMP_InputField CreateCrispTmpInput(Transform parent, TMP_FontAsset font, Color textCol, Color placeholderCol)
        {
            var go = MakePanel(parent, "NameInputField", new Color(0.06f, 0.055f, 0.075f, 0.96f));
            AddOutline(go, new Color(0.784f, 0.608f, 0.235f, 0.55f), 1f);

            var viewport = new GameObject("Text Area");
            viewport.transform.SetParent(go.transform, false);
            var vpRect = viewport.AddComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(14f, 6f);
            vpRect.offsetMax = new Vector2(-14f, -6f);
            viewport.AddComponent<RectMask2D>();

            var ph = MakeTmp(viewport.transform, "Kahraman adını yaz...", 16, placeholderCol, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, font);
            Stretch(ph.rectTransform);
            var txt = MakeTmp(viewport.transform, "", 16, textCol, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, font);
            Stretch(txt.rectTransform);

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = vpRect;
            input.textComponent = txt;
            input.placeholder = ph;
            input.characterLimit = 22;
            return input;
        }

        private static GameObject MakePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>().localScale = Vector3.one;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static (Button, TextMeshProUGUI) MakeButton(
            Transform parent, string label, Color bg, Color fg, float width, float height, TMP_FontAsset font)
        {
            var go = MakePanel(parent, "Btn_" + label, bg);
            AddOutline(go, new Color(0.784f, 0.608f, 0.235f, 0.45f), 1f);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minHeight = height;
            var btn = go.AddComponent<Button>();
            var txt = MakeTmp(go.transform, label, 13.5f, fg, FontStyles.Bold, TextAlignmentOptions.Center, font);
            Stretch(txt.rectTransform);
            return (btn, txt);
        }

        private static TextMeshProUGUI MakeTmp(
            Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align, TMP_FontAsset font)
        {
            var go = new GameObject("TMP_Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.localScale = Vector3.one;
            if (font != null && font.material != null) t.font = font;
            else ObsidianTheme.ApplyCrispFont(t);
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        private static void AddOutline(GameObject go, Color col, float alpha = 1f)
        {
            var o = go.AddComponent<Outline>();
            o.effectDistance = new Vector2(1.2f, -1.2f);
            o.effectColor = new Color(col.r, col.g, col.b, alpha);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p != null) { p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
