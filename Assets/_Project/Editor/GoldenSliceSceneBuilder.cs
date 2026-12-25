using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Zindan.Audio;
using Zindan.Stage;
using Zindan.UI;

namespace Zindan.Editor
{
    /// <summary>
    /// One-click Golden Slice scene builder:
    /// Tools/Zindan/Build Golden Slice Scene
    /// Builds the 2.5D Altın Kadeh Hanı stage with real PNG art, URP 2D lights, soft-glow particles,
    /// persisted Turkish TMP font, and the spacious Tabletop Grimoire UI layout leaving >70% of the stage open.
    /// </summary>
    public static class GoldenSliceSceneBuilder
    {
        private const string EnvDir = "Assets/_Project/Art/Environments";
        private const string PortraitsDir = "Assets/_Project/Art/Portraits";
        private const string UiArtDir = "Assets/_Project/Art/UI";
        private const string ResourcesDir = "Assets/_Project/Resources";
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string ScenesDir = "Assets/_Project/Scenes";

        private const string LitMatPath = EnvDir + "/ZindanSpriteLit2D.mat";
        private const string UnlitMatPath = EnvDir + "/ZindanSpriteUnlit2D.mat";
        private const string ScenarioJsonAssetPath = "Assets/_Project/Data/story_golden_slice.json";
        private const string Chapter5JsonAssetPath = "Assets/_Project/Data/story_chapter5_kizil_zindan.json";
        private const string ParticleMatPath = UiArtDir + "/ZindanParticleGlow.mat";
        private const string ParticleGlowTexPath = UiArtDir + "/pfx_soft_glow.png";
        private const string TurkishFontAssetPath = ResourcesDir + "/ZindanTurkishSDF.asset";
        private const string LiberationTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";

        private const string TavernBgPath = EnvDir + "/Tavern_BG.png";
        private const string TavernMidPath = EnvDir + "/Tavern_Mid.png";
        private const string TavernFgPath = EnvDir + "/Tavern_FG.png";
        private const string NpcAlaricPath = PortraitsDir + "/NPC_Alaric.png";
        private const string NpcSorenPath = PortraitsDir + "/NPC_Soren.png";

        private const float CameraOrthoSize = 5.4f;
        private const float ReferenceAspect = 16f / 9f;
        private const float ParallaxBleedFactor = 1.10f;

        [MenuItem("Tools/Zindan/Build Golden Slice Scene")]
        public static void BuildGoldenSliceScene()
        {
            EnsureDirs();
            EnforceUrpCrispRenderScale();
            CleanupStaleLowResPlaceholders();

            // 0. Generate crisp Tabletop Grimoire UI sprites + Chapters 2-4 art (if missing) + Turkish SDF font
            ForestArtGenerator.EnsureForestArtExists();
            MinesArtGenerator.EnsureMinesArtExists();
            UndercityArtGenerator.EnsureUndercityArtExists();
            CrimsonDungeonArtGenerator.EnsureDungeonArtExists();
            GrimoireUiSprites grimoireSprites = GrimoireUiAssetGenerator.GenerateAll();
            TMP_FontAsset crispFont = ResolveOrCreateCrispTmpFont();
            ObsidianTheme.SetPreferredFont(crispFont);

            // 1. Configure crisp TextureImporter settings & load Chapter 1 + Chapter 2 art sprites
            Sprite bgSprite = ConfigureAndLoadRealSprite(TavernBgPath, isTransparent: false);
            Sprite mgSprite = ConfigureAndLoadRealSprite(TavernMidPath, isTransparent: true);
            Sprite fgSprite = ConfigureAndLoadRealSprite(TavernFgPath, isTransparent: true);
            Sprite alaricSprite = ConfigureAndLoadRealSprite(NpcAlaricPath, isTransparent: true);
            Sprite sorenSprite = ConfigureAndLoadRealSprite(NpcSorenPath, isTransparent: true);

            Sprite forestBgSprite = ConfigureAndLoadRealSprite(ForestArtGenerator.ForestBgPath, isTransparent: false);
            Sprite forestMidSprite = ConfigureAndLoadRealSprite(ForestArtGenerator.ForestMidPath, isTransparent: true);
            Sprite forestFgSprite = ConfigureAndLoadRealSprite(ForestArtGenerator.ForestFgPath, isTransparent: true);
            Sprite vaelenSprite = ConfigureAndLoadRealSprite(ForestArtGenerator.NpcVaelenPath, isTransparent: true);

            Sprite minesBgSprite = ConfigureAndLoadRealSprite(MinesArtGenerator.MinesBgPath, isTransparent: false);
            Sprite minesMidSprite = ConfigureAndLoadRealSprite(MinesArtGenerator.MinesMidPath, isTransparent: true);
            Sprite minesFgSprite = ConfigureAndLoadRealSprite(MinesArtGenerator.MinesFgPath, isTransparent: true);
            Sprite brokkSprite = ConfigureAndLoadRealSprite(MinesArtGenerator.NpcBrokkPath, isTransparent: true);

            Sprite undercityBgSprite = ConfigureAndLoadRealSprite(UndercityArtGenerator.UndercityBgPath, isTransparent: false);
            Sprite undercityMidSprite = ConfigureAndLoadRealSprite(UndercityArtGenerator.UndercityMidPath, isTransparent: true);
            Sprite undercityFgSprite = ConfigureAndLoadRealSprite(UndercityArtGenerator.UndercityFgPath, isTransparent: true);
            Sprite cassianSprite = ConfigureAndLoadRealSprite(UndercityArtGenerator.NpcCassianPath, isTransparent: true);

            Sprite dungeonBgSprite = ConfigureAndLoadRealSprite(CrimsonDungeonArtGenerator.DungeonBgPath, isTransparent: false);
            Sprite dungeonMidSprite = ConfigureAndLoadRealSprite(CrimsonDungeonArtGenerator.DungeonMidPath, isTransparent: true);
            Sprite dungeonFgSprite = ConfigureAndLoadRealSprite(CrimsonDungeonArtGenerator.DungeonFgPath, isTransparent: true);
            Sprite vaelgorSprite = ConfigureAndLoadRealSprite(CrimsonDungeonArtGenerator.NpcVaelgorPath, isTransparent: true);

            if (bgSprite == null || mgSprite == null || fgSprite == null || alaricSprite == null || sorenSprite == null)
            {
                Debug.LogError("[Zindan] Real art sprites missing under Assets/_Project/Art/Environments or Portraits! Please verify all 5 PNG files exist.");
                return;
            }

            Material litMat = CreateOrLoadLitMaterial();
            Material unlitMat = CreateOrLoadUnlitMaterial();
            Texture2D particleGlowTex = GenerateSoftParticleGlowTexture(ParticleGlowTexPath);
            Material particleMat = CreateOrLoadParticleGlowMaterial(particleGlowTex);
            Sprite whiteSprite = GenerateSolidSprite(UiArtDir + "/ui_solid.png", Color.white);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 2. Main Camera (No PixelPerfectCamera!) + AudioListener
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = CameraOrthoSize;
            cam.backgroundColor = ObsidianTheme.BgVoid;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();
            RemovePixelPerfectCameraIfPresent(camGo);

            // 3. 2.5D Living Tavern Stage (-10, 0, +5, +10) with ~10% Bleed
            var stageRoot = new GameObject("AltinKadehStage");
            var parallax = stageRoot.AddComponent<ParallaxStageController>();

            float targetWorldH = CameraOrthoSize * 2f * ParallaxBleedFactor;
            float targetWorldW = targetWorldH * ReferenceAspect;

            var bgLayer = CreateScaledEnvLayer(stageRoot.transform, "Tavern_BG", bgSprite, litMat, 0f, -10, targetWorldW, targetWorldH);
            var mgLayer = CreateScaledEnvLayer(stageRoot.transform, "Tavern_Mid", mgSprite, litMat, -0.1f, 0, targetWorldW, targetWorldH);
            var fgLayer = CreateScaledEnvLayer(stageRoot.transform, "Tavern_FG", fgSprite, litMat, -0.3f, 10, targetWorldW, targetWorldH);

            var dimmerGo = CreateRawSpriteLayer(stageRoot.transform, "ClutchBackdropDimmer", whiteSprite, null, -0.15f, 2, new Vector3(28f, 18f, 1f));
            var dimmerSr = dimmerGo.GetComponent<SpriteRenderer>();
            dimmerSr.color = new Color(0.03f, 0.02f, 0.04f, 0f);

            // NPC positioned in spacious left-center framing (-2.1, -0.35), completely clear of right Grimoire Page
            var charLayer = new GameObject("NpcCharacterLayer");
            charLayer.transform.SetParent(stageRoot.transform, false);
            charLayer.transform.localPosition = new Vector3(0f, 0f, -0.2f);

            var npcGo = new GameObject("NpcPortrait");
            npcGo.transform.SetParent(charLayer.transform, false);
            Vector3 npcPos = new Vector3(-2.1f, -0.35f, 0f);
            npcGo.transform.localPosition = npcPos;
            float npcScale = ComputeUniformHeightScale(sorenSprite, 8.0f);
            npcGo.transform.localScale = new Vector3(npcScale, npcScale, 1f);
            var npcSr = npcGo.AddComponent<SpriteRenderer>();
            npcSr.sprite = sorenSprite;
            npcSr.sharedMaterial = litMat;
            npcSr.sortingOrder = 5;

            var npcPresenter = charLayer.AddComponent<NpcStagePresenter>();

            Wire(parallax, "backgroundLayer", bgLayer.transform);
            Wire(parallax, "midgroundLayer", mgLayer.transform);
            Wire(parallax, "foregroundLayer", fgLayer.transform);
            Wire(parallax, "characterLayer", charLayer.transform);
            WireFloat(parallax, "bgWeight", 0.1f);
            WireFloat(parallax, "mgWeight", 0.4f);
            WireFloat(parallax, "charWeight", 0.55f);
            WireFloat(parallax, "fgWeight", 1.2f);

            // 4. 2D URP Lighting Aligned to Tavern_BG & NPC Position
            var lightsRoot = new GameObject("Lighting2D");
            lightsRoot.transform.SetParent(stageRoot.transform, false);

            var globalLightGo = new GameObject("GlobalLight2D");
            globalLightGo.transform.SetParent(lightsRoot.transform, false);
            var globalLight = globalLightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = HexColor("#1A2030");
            globalLight.intensity = 0.35f;

            var fireplaceGo = new GameObject("FireplacePointLight2D");
            fireplaceGo.transform.SetParent(lightsRoot.transform, false);
            fireplaceGo.transform.localPosition = new Vector3(6.8f, -2.5f, 0f);
            var fireplaceLight = fireplaceGo.AddComponent<Light2D>();
            fireplaceLight.lightType = Light2D.LightType.Point;
            fireplaceLight.color = HexColor("#FF8C28");
            fireplaceLight.intensity = 1.35f;
            fireplaceLight.pointLightOuterRadius = 13.5f;
            fireplaceLight.pointLightInnerRadius = 2.6f;
            var fpFlicker = fireplaceGo.AddComponent<FlickerLight2D>();
            fpFlicker.Configure(HexColor("#FF8C28"), HexColor("#FF5E1A"), 1.35f, 0.12f, 2.6f);

            var windowGo = new GameObject("WindowStormLight2D");
            windowGo.transform.SetParent(lightsRoot.transform, false);
            windowGo.transform.localPosition = new Vector3(-7.7f, 0.8f, 0f);
            var windowLight = windowGo.AddComponent<Light2D>();
            windowLight.lightType = Light2D.LightType.Point;
            windowLight.color = HexColor("#6B8CAE");
            windowLight.intensity = 0.45f;
            windowLight.pointLightOuterRadius = 11.5f;
            windowLight.pointLightInnerRadius = 2.0f;
            var winFlicker = windowGo.AddComponent<FlickerLight2D>();
            winFlicker.Configure(HexColor("#6B8CAE"), HexColor("#4E6D8F"), 0.45f, 0.08f, 1.3f);

            var npcLightGo = new GameObject("NpcFocusFillLight2D");
            npcLightGo.transform.SetParent(lightsRoot.transform, false);
            npcLightGo.transform.localPosition = new Vector3(-2.1f, 1.3f, 0f);
            var npcLight = npcLightGo.AddComponent<Light2D>();
            npcLight.lightType = Light2D.LightType.Point;
            npcLight.color = HexColor("#FFE0BC");
            npcLight.intensity = 0.85f;
            npcLight.pointLightOuterRadius = 8.0f;
            npcLight.pointLightInnerRadius = 2.0f;

            Wire(npcPresenter, "portraitRenderer", npcSr);
            Wire(npcPresenter, "sorenSprite", sorenSprite);
            Wire(npcPresenter, "alaricSprite", alaricSprite);
            Wire(npcPresenter, "vaelenSprite", vaelenSprite);
            Wire(npcPresenter, "brokkSprite", brokkSprite);
            Wire(npcPresenter, "cassianSprite", cassianSprite);
            Wire(npcPresenter, "vaelgorSprite", vaelgorSprite);
            Wire(npcPresenter, "npcFocusLight", npcLight);
            Wire(npcPresenter, "unlitFlashTemplateMaterial", unlitMat);
            WireFloat(npcPresenter, "focusLightActiveIntensity", 0.85f);
            WireVector3(npcPresenter, "restingLocalPosition", npcPos);

            // 5. Two URP-Safe Particle Systems (Fireplace Embers + Subtle Ash Dust)
            var embersGo = new GameObject("FireplaceEmbersPS");
            embersGo.transform.SetParent(stageRoot.transform, false);
            embersGo.transform.localPosition = new Vector3(6.5f, -2.4f, 0f);
            var emberPs = ConfigureGlowParticles(
                embersGo, particleMat, HexColor("#FF9E3D"),
                0.06f, 0.16f, 2.2f, 4.0f, 16f,
                new Vector3(3.2f, 2.2f, 1f),
                new Vector2(-0.22f, 0.14f), new Vector2(0.35f, 1.05f), 8);

            var dustGo = new GameObject("TavernAshDustPS");
            dustGo.transform.SetParent(stageRoot.transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var dustPs = ConfigureGlowParticles(
                dustGo, particleMat, new Color(0.95f, 0.92f, 0.88f, 0.24f),
                0.04f, 0.11f, 4.5f, 7.5f, 14f,
                new Vector3(18f, 10f, 1f),
                new Vector2(-0.15f, 0.15f), new Vector2(-0.12f, 0.08f), 8);

            // 6. Audio Manager & Game Juice Controller
            var audioGo = new GameObject("GoldenSliceAudioManager");
            var audioMgr = audioGo.AddComponent<GoldenSliceAudioManager>();

            var juiceGo = new GameObject("GameJuiceController");
            var juiceCtrl = juiceGo.AddComponent<GameJuiceController>();

            // 7. EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            // 8. Spacious Tabletop Grimoire Canvas (1920x1080, Scale With Screen Size, match=0.5)
            var canvasGo = new GameObject("GoldenSliceCanvas");
            canvasGo.transform.localScale = Vector3.one;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Screen-space crimson vignette & Assist golden beam
            var vigGo = CreateSolidPanel(canvasGo.transform, "CrimsonVignetteOverlay", new Color(0.72f, 0.14f, 0.16f, 0f));
            var vigImg = vigGo.GetComponent<Image>();
            vigImg.raycastTarget = false;
            Stretch(vigGo.GetComponent<RectTransform>());

            var beamGo = CreateSolidPanel(canvasGo.transform, "AssistGoldenBeam", ObsidianTheme.AccentGold);
            var beamRect = beamGo.GetComponent<RectTransform>();
            beamRect.sizeDelta = new Vector2(120f, 10f);
            var beamImg = beamGo.GetComponent<Image>();
            beamImg.raycastTarget = false;
            beamGo.SetActive(false);

            Wire(juiceCtrl, "stageCamera", cam);
            Wire(juiceCtrl, "backdropDimmer", dimmerSr);
            Wire(juiceCtrl, "ashEmberParticles", emberPs);
            Wire(juiceCtrl, "audioManager", audioMgr);
            Wire(juiceCtrl, "crimsonVignetteOverlay", vigImg);
            Wire(juiceCtrl, "assistBeamRect", beamRect);
            Wire(juiceCtrl, "assistBeamImage", beamImg);

            // ---- A. TOP-LEFT COMPACT ENGRAVED THREAT CLOCK (240 x 82) ----
            var clockPanel = CreateSlicedPanel(canvasGo.transform, "TopLeftClockPanel", grimoireSprites.compactCard, ObsidianTheme.ParchmentTint);
            var tlRect = clockPanel.GetComponent<RectTransform>();
            tlRect.anchorMin = new Vector2(0f, 1f);
            tlRect.anchorMax = new Vector2(0f, 1f);
            tlRect.pivot = new Vector2(0f, 1f);
            tlRect.anchoredPosition = new Vector2(22f, -18f);
            tlRect.sizeDelta = new Vector2(246f, 82f);
            var tlHlg = clockPanel.AddComponent<HorizontalLayoutGroup>();
            tlHlg.padding = new RectOffset(12, 14, 9, 9);
            tlHlg.spacing = 11f;
            tlHlg.childControlHeight = true;
            tlHlg.childControlWidth = true;
            tlHlg.childForceExpandWidth = false;
            tlHlg.childAlignment = TextAnchor.MiddleLeft;

            var dialGo = new GameObject("ClockDialBg");
            dialGo.transform.SetParent(clockPanel.transform, false);
            var dialImg = dialGo.AddComponent<Image>();
            dialImg.sprite = grimoireSprites.clockDial;
            dialImg.preserveAspect = true;
            dialImg.raycastTarget = false;
            var dLe = dialGo.AddComponent<LayoutElement>();
            dLe.preferredWidth = 62f;
            dLe.preferredHeight = 62f;
            dLe.flexibleWidth = 0f;

            var fillGo = new GameObject("ClockRadialFill");
            fillGo.transform.SetParent(dialGo.transform, false);
            var clkFill = fillGo.AddComponent<Image>();
            clkFill.sprite = grimoireSprites.clockFill;
            clkFill.color = ObsidianTheme.AccentCrimson;
            clkFill.type = Image.Type.Filled;
            clkFill.fillMethod = Image.FillMethod.Radial360;
            clkFill.fillOrigin = (int)Image.Origin360.Top;
            clkFill.fillClockwise = true;
            clkFill.fillAmount = 0f;
            clkFill.raycastTarget = false;
            Stretch(clkFill.rectTransform);

            var clkText = CreateTmp(clockPanel.transform, "ŞÜPHE VE BASKIN\n<size=18><color=#6E1419>0 / 4</color></size>", 11.5f, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, crispFont);
            clkText.richText = true;
            clkText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // World Clock Badge directly below top-left clock
            var wcPanel = CreateSlicedPanel(canvasGo.transform, "WorldClockBadge", grimoireSprites.slimPill, ObsidianTheme.ParchmentTint);
            var wcRect = wcPanel.GetComponent<RectTransform>();
            wcRect.anchorMin = new Vector2(0f, 1f);
            wcRect.anchorMax = new Vector2(0f, 1f);
            wcRect.pivot = new Vector2(0f, 1f);
            wcRect.anchoredPosition = new Vector2(22f, -108f);
            wcRect.sizeDelta = new Vector2(300f, 34f);
            var wcText = CreateTmp(wcPanel.transform, "BÖLÜM 1/5  •  UYANIŞ 0/8 (Sakin)", 11.5f, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            Stretch(wcText.rectTransform);

            // ---- B. TOP-RIGHT SLIM UTILITY RIBBON (562 x 44) ----
            var topRight = new GameObject("TopRightUtilityBar");
            topRight.transform.SetParent(canvasGo.transform, false);
            var trRect = topRight.AddComponent<RectTransform>();
            trRect.anchorMin = new Vector2(1f, 1f);
            trRect.anchorMax = new Vector2(1f, 1f);
            trRect.pivot = new Vector2(1f, 1f);
            trRect.anchoredPosition = new Vector2(-24f, -18f);
            trRect.sizeDelta = new Vector2(562f, 44f);
            trRect.localScale = Vector3.one;
            var trHlg = topRight.AddComponent<HorizontalLayoutGroup>();
            trHlg.spacing = 8f;
            trHlg.childControlHeight = true;
            trHlg.childControlWidth = false;
            trHlg.childForceExpandWidth = false;
            trHlg.childAlignment = TextAnchor.MiddleRight;

            var (modeBtn, modeLbl) = CreatePillButton(topRight.transform, "Mod: SOLO", grimoireSprites.slimPill, 134f, 40f, crispFont);
            var (fastBtn, fastLbl) = CreatePillButton(topRight.transform, "Hızlı Zar: KAPALI", grimoireSprites.slimPill, 162f, 40f, crispFont);
            var (stanceCycleBtn, stanceCycleLbl) = CreatePillButton(topRight.transform, "Duruş: DENGELİ", grimoireSprites.slimPill, 162f, 40f, crispFont);
            var (quitBtn, _) = CreatePillButton(topRight.transform, "Çıkış", grimoireSprites.slimPill, 78f, 40f, crispFont);

            // ---- C. RIGHT-SIDE CHARRED GRIMOIRE STORY & VOTE PAGE (475 x 680) ----
            var storyPanel = CreateSlicedPanel(canvasGo.transform, "GrimoireStoryPage", grimoireSprites.parchmentPanel, ObsidianTheme.ParchmentTint);
            var spRect = storyPanel.GetComponent<RectTransform>();
            spRect.anchorMin = new Vector2(1f, 0.5f);
            spRect.anchorMax = new Vector2(1f, 0.5f);
            spRect.pivot = new Vector2(1f, 0.5f);
            spRect.anchoredPosition = new Vector2(-24f, -10f);
            spRect.sizeDelta = new Vector2(475f, 680f);
            var spVlg = storyPanel.AddComponent<VerticalLayoutGroup>();
            spVlg.padding = new RectOffset(34, 34, 30, 28);
            spVlg.spacing = 10f;
            spVlg.childControlHeight = true;
            spVlg.childControlWidth = true;
            spVlg.childForceExpandHeight = false;

            // Header with sculpted Crimson Wax Seal + Speaker tag
            var hdrRow = new GameObject("SpeakerHeaderRow");
            hdrRow.transform.SetParent(storyPanel.transform, false);
            var hdrH = hdrRow.AddComponent<HorizontalLayoutGroup>();
            hdrH.spacing = 10f;
            hdrH.childControlHeight = true;
            hdrH.childControlWidth = true;
            hdrH.childForceExpandWidth = false;
            hdrH.childAlignment = TextAnchor.MiddleLeft;
            hdrRow.AddComponent<LayoutElement>().minHeight = 42f;

            var sealGo = new GameObject("SpeakerWaxSeal");
            sealGo.transform.SetParent(hdrRow.transform, false);
            var sealImg = sealGo.AddComponent<Image>();
            sealImg.sprite = grimoireSprites.waxSeal;
            sealImg.preserveAspect = true;
            sealImg.raycastTarget = false;
            var sLe = sealGo.AddComponent<LayoutElement>();
            sLe.preferredWidth = 38f;
            sLe.preferredHeight = 38f;
            sLe.flexibleWidth = 0f;

            var speakerText = CreateTmp(hdrRow.transform, "SOREN\n<size=11><color=#3B2B1E>Yaralı Kaçak Büyücü Çırağı</color></size>", 14.5f, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, crispFont);
            speakerText.richText = true;
            speakerText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // Dark Antique Bronze Divider Hairline
            var divGo = CreateSolidPanel(storyPanel.transform, "GoldDivider", new Color(0.36f, 0.24f, 0.12f, 0.55f));
            divGo.GetComponent<Image>().raycastTarget = false;
            divGo.AddComponent<LayoutElement>().minHeight = 2f;

            var titleText = CreateTmp(storyPanel.transform, "Perde 1 — Kül Gecesi", 19, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, crispFont);
            titleText.textWrappingMode = TextWrappingModes.Normal;
            titleText.gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            var bodyText = CreateTmp(storyPanel.transform, "", 15, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.richText = true;
            bodyText.lineSpacing = 4f;
            bodyText.gameObject.AddComponent<LayoutElement>().minHeight = 148f;

            // Choices Container
            var choicesRoot = new GameObject("ChoicesContainer");
            choicesRoot.transform.SetParent(storyPanel.transform, false);
            var chVlg = choicesRoot.AddComponent<VerticalLayoutGroup>();
            chVlg.spacing = 8f;
            chVlg.childControlHeight = true;
            chVlg.childControlWidth = true;
            chVlg.childForceExpandHeight = false;
            choicesRoot.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var footDiv = CreateSolidPanel(storyPanel.transform, "FooterDivider", new Color(0.36f, 0.24f, 0.12f, 0.35f));
            footDiv.GetComponent<Image>().raycastTarget = false;
            footDiv.AddComponent<LayoutElement>().minHeight = 1f;

            var statusLogText = CreateTmp(storyPanel.transform, "", 11.5f, ObsidianTheme.TextMuted, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, crispFont);
            statusLogText.textWrappingMode = TextWrappingModes.Normal;
            statusLogText.gameObject.AddComponent<LayoutElement>().minHeight = 32f;

            // ---- D. BOTTOM-LEFT COMPACT 4-HERO DOCK (980 x 106) ----
            var stripPanel = new GameObject("BottomPartyStrip");
            stripPanel.transform.SetParent(canvasGo.transform, false);
            var stRect = stripPanel.AddComponent<RectTransform>();
            stRect.anchorMin = new Vector2(0f, 0f);
            stRect.anchorMax = new Vector2(0f, 0f);
            stRect.pivot = new Vector2(0f, 0f);
            stRect.anchoredPosition = new Vector2(22f, 14f);
            stRect.sizeDelta = new Vector2(980f, 106f);
            stRect.localScale = Vector3.one;
            var stHlg = stripPanel.AddComponent<HorizontalLayoutGroup>();
            stHlg.spacing = 10f;
            stHlg.childControlHeight = true;
            stHlg.childControlWidth = true;

            var partyStripUI = stripPanel.AddComponent<PartyStripUI>();
            Wire(partyStripUI, "cardsRoot", stripPanel.transform);
            Wire(partyStripUI, "uiSprites", grimoireSprites);

            // ---- E. ALWAYS-ACTIVE MODALS HOST ----
            var modalsHostGo = new GameObject("CanvasModalsHost");
            modalsHostGo.transform.SetParent(canvasGo.transform, false);
            Stretch(modalsHostGo.AddComponent<RectTransform>());

            // ---- CENTERED D20 MEDALLION + 4-SECOND ASSIST FOLIO ----
            var assistModalBg = CreateSolidPanel(modalsHostGo.transform, "AssistRollModalRoot", new Color(0.03f, 0.025f, 0.03f, 0.78f));
            Stretch(assistModalBg.GetComponent<RectTransform>());
            var assistCard = CreateSlicedPanel(assistModalBg.transform, "AssistCard", grimoireSprites.parchmentPanel, ObsidianTheme.ParchmentTint);
            var acRect = assistCard.GetComponent<RectTransform>();
            acRect.anchorMin = new Vector2(0.5f, 0.5f);
            acRect.anchorMax = new Vector2(0.5f, 0.5f);
            acRect.sizeDelta = new Vector2(680f, 410f);
            var acOutline = assistCard.AddComponent<Outline>();
            acOutline.effectDistance = new Vector2(1.5f, -1.5f);
            acOutline.effectColor = new Color(0.831f, 0.659f, 0.325f, 0.30f);

            var acVlg = assistCard.AddComponent<VerticalLayoutGroup>();
            acVlg.padding = new RectOffset(36, 36, 28, 26);
            acVlg.spacing = 8f;
            acVlg.childControlHeight = true;
            acVlg.childControlWidth = true;
            acVlg.childForceExpandHeight = false;
            acVlg.childAlignment = TextAnchor.MiddleCenter;

            var aTitle = CreateTmp(assistCard.transform, "KRİTİK ZAR • 1d20", 15, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);

            // Faceted d20 Medallion holding the roll numeral
            var medContainer = new GameObject("D20MedallionContainer");
            medContainer.transform.SetParent(assistCard.transform, false);
            var mcLe = medContainer.AddComponent<LayoutElement>();
            mcLe.preferredHeight = 116f;
            mcLe.minHeight = 116f;

            var medGo = new GameObject("D20Medallion");
            medGo.transform.SetParent(medContainer.transform, false);
            var medImg = medGo.AddComponent<Image>();
            medImg.sprite = grimoireSprites.d20Medallion;
            medImg.preserveAspect = true;
            medImg.raycastTarget = false;
            medImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            medImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            medImg.rectTransform.sizeDelta = new Vector2(114f, 114f);

            var aDieVal = CreateTmp(medContainer.transform, "20", 48, ObsidianTheme.TextOnDark, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            Stretch(aDieVal.rectTransform);

            var aMath = CreateTmp(assistCard.transform, "", 14, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.Center, crispFont);
            var aVerdict = CreateTmp(assistCard.transform, "", 16, ObsidianTheme.StatusFull, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);

            var assistSection = new GameObject("AssistSection");
            assistSection.transform.SetParent(assistCard.transform, false);
            var asVlg = assistSection.AddComponent<VerticalLayoutGroup>();
            asVlg.spacing = 6f;
            asVlg.childControlHeight = true;
            asVlg.childControlWidth = true;

            var barBg = CreateSolidPanel(assistSection.transform, "CountdownBarBg", new Color(0.06f, 0.04f, 0.04f, 0.94f));
            barBg.AddComponent<LayoutElement>().minHeight = 12f;
            var barFillGo = CreateSolidPanel(barBg.transform, "CountdownFill", ObsidianTheme.AccentGold);
            var barFill = barFillGo.GetComponent<Image>();
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            Stretch(barFill.rectTransform);

            var cdLabel = CreateTmp(assistSection.transform, "ARKADAŞ YARDIMI — 4.0 sn", 13, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var assistBtnRow = CreateHBox(assistSection.transform, "AssistButtonsRow", 44f, 8f);
            assistBtnRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;

            var skipWrap = CreateHBox(assistCard.transform, "SkipRow", 40f, 0f);
            skipWrap.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var (skipBtn, skipLbl) = CreateBannerButton(skipWrap.transform, "Devam Et", grimoireSprites.buttonBanner, 230f, 40f, crispFont);

            var assistWindowUI = modalsHostGo.AddComponent<AssistWindowUI>();
            Wire(assistWindowUI, "modalRoot", assistModalBg);
            Wire(assistWindowUI, "cardOutline", acOutline);
            Wire(assistWindowUI, "medallionImage", medImg);
            Wire(assistWindowUI, "titleText", aTitle);
            Wire(assistWindowUI, "dieValueText", aDieVal);
            Wire(assistWindowUI, "mathBreakdownText", aMath);
            Wire(assistWindowUI, "verdictText", aVerdict);
            Wire(assistWindowUI, "assistSectionRoot", assistSection);
            Wire(assistWindowUI, "countdownBarFill", barFill);
            Wire(assistWindowUI, "countdownLabel", cdLabel);
            Wire(assistWindowUI, "assistButtonsRoot", assistBtnRow.transform);
            Wire(assistWindowUI, "skipOrContinueButton", skipBtn);
            Wire(assistWindowUI, "skipOrContinueLabel", skipLbl);
            Wire(assistWindowUI, "uiSprites", grimoireSprites);
            assistModalBg.SetActive(false);

            // ---- MINI CAMPAIGN SUMMARY CHRONICLE ----
            var sumRoot = CreateSolidPanel(modalsHostGo.transform, "GoldenSliceSummaryRoot", new Color(0.03f, 0.025f, 0.03f, 0.92f));
            Stretch(sumRoot.GetComponent<RectTransform>());
            var sumCard = CreateSlicedPanel(sumRoot.transform, "SummaryCard", grimoireSprites.parchmentPanel, ObsidianTheme.ParchmentTint);
            var scRect = sumCard.GetComponent<RectTransform>();
            scRect.anchorMin = new Vector2(0.5f, 0.5f);
            scRect.anchorMax = new Vector2(0.5f, 0.5f);
            scRect.sizeDelta = new Vector2(780f, 520f);
            var scVlg = sumCard.AddComponent<VerticalLayoutGroup>();
            scVlg.padding = new RectOffset(44, 44, 34, 34);
            scVlg.spacing = 12f;
            scVlg.childControlHeight = true;
            scVlg.childControlWidth = true;
            scVlg.childForceExpandHeight = false;

            var sSealRow = CreateHBox(sumCard.transform, "SummarySealRow", 54f, 0f);
            sSealRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var sSealGo = new GameObject("WaxSealTop");
            sSealGo.transform.SetParent(sSealRow.transform, false);
            var sSealImg = sSealGo.AddComponent<Image>();
            sSealImg.sprite = grimoireSprites.waxSeal;
            sSealImg.preserveAspect = true;
            sSealImg.raycastTarget = false;
            var ssLe = sSealGo.AddComponent<LayoutElement>();
            ssLe.preferredWidth = 52f;
            ssLe.preferredHeight = 52f;

            var sTitle = CreateTmp(sumCard.transform, "KÜL GECESİ SONA ERDİ", 21, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var sDiv = CreateSolidPanel(sumCard.transform, "SumDivider", new Color(0.36f, 0.24f, 0.12f, 0.55f));
            sDiv.AddComponent<LayoutElement>().minHeight = 2f;
            var sEpilogue = CreateTmp(sumCard.transform, "", 14.5f, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            sEpilogue.textWrappingMode = TextWrappingModes.Normal;
            var sStats = CreateTmp(sumCard.transform, "", 13, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            sStats.textWrappingMode = TextWrappingModes.Normal;

            var replayWrap = CreateHBox(sumCard.transform, "ReplayRow", 44f, 0f);
            replayWrap.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var (replayBtn, _) = CreateBannerButton(replayWrap.transform, "Tekrar Oyna", grimoireSprites.buttonBanner, 230f, 44f, crispFont);

            var summaryUI = modalsHostGo.AddComponent<GoldenSliceSummaryUI>();
            Wire(summaryUI, "summaryRoot", sumRoot);
            Wire(summaryUI, "endingTitleText", sTitle);
            Wire(summaryUI, "epilogueText", sEpilogue);
            Wire(summaryUI, "statsAndAssistsText", sStats);
            Wire(summaryUI, "replayButton", replayBtn);
            sumRoot.SetActive(false);

            // ---- TOP-CENTER BOSS HUD (HP / Shield / Phase / Telegraph Intent) ----
            var bossHudRoot = CreateSlicedPanel(canvasGo.transform, "BossHudPanel", grimoireSprites.compactCard, ObsidianTheme.ParchmentTint);
            var bhRect = bossHudRoot.GetComponent<RectTransform>();
            bhRect.anchorMin = new Vector2(0.5f, 1f);
            bhRect.anchorMax = new Vector2(0.5f, 1f);
            bhRect.pivot = new Vector2(0.5f, 1f);
            bhRect.anchoredPosition = new Vector2(-40f, -18f);
            bhRect.sizeDelta = new Vector2(540f, 118f);
            var bhVlg = bossHudRoot.AddComponent<VerticalLayoutGroup>();
            bhVlg.padding = new RectOffset(18, 18, 10, 10);
            bhVlg.spacing = 4f;
            bhVlg.childControlHeight = true;
            bhVlg.childControlWidth = true;
            bhVlg.childForceExpandHeight = false;

            var bNameTxt = CreateTmp(bossHudRoot.transform, "BOSS", 16, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            bNameTxt.richText = true;
            var bPhaseTxt = CreateTmp(bossHudRoot.transform, "Faz 1", 11.5f, ObsidianTheme.TextMuted, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var bBarBg = CreateSolidPanel(bossHudRoot.transform, "BossHpBarBg", new Color(0.06f, 0.04f, 0.04f, 0.94f));
            bBarBg.AddComponent<LayoutElement>().minHeight = 20f;
            var bFillGo = CreateSolidPanel(bBarBg.transform, "Fill", ObsidianTheme.AccentCrimson);
            var bFillImg = bFillGo.GetComponent<Image>();
            bFillImg.type = Image.Type.Filled;
            bFillImg.fillMethod = Image.FillMethod.Horizontal;
            Stretch(bFillImg.rectTransform);
            var bHpTxt = CreateTmp(bBarBg.transform, "60 / 60 HP", 11.5f, ObsidianTheme.TextOnDark, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            Stretch(bHpTxt.rectTransform);
            var bIntentTxt = CreateTmp(bossHudRoot.transform, "", 11.5f, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.Center, crispFont);
            bIntentTxt.richText = true;

            var bossHudUI = modalsHostGo.AddComponent<BossHudUI>();
            Wire(bossHudUI, "rootPanel", bossHudRoot);
            Wire(bossHudUI, "bossNameText", bNameTxt);
            Wire(bossHudUI, "phaseAndProgressText", bPhaseTxt);
            Wire(bossHudUI, "hpFillImage", bFillImg);
            Wire(bossHudUI, "hpLabelText", bHpTxt);
            Wire(bossHudUI, "intentText", bIntentTxt);
            bossHudRoot.SetActive(false);

            // ---- INTER-CHAPTER CAMP INTERLUDE OVERLAY ----
            var campRoot = CreateSolidPanel(modalsHostGo.transform, "CampInterludeRoot", new Color(0.03f, 0.025f, 0.03f, 0.90f));
            Stretch(campRoot.GetComponent<RectTransform>());
            var campCard = CreateSlicedPanel(campRoot.transform, "CampCard", grimoireSprites.parchmentPanel, ObsidianTheme.ParchmentTint);
            var ccRect = campCard.GetComponent<RectTransform>();
            ccRect.anchorMin = new Vector2(0.5f, 0.5f);
            ccRect.anchorMax = new Vector2(0.5f, 0.5f);
            ccRect.sizeDelta = new Vector2(920f, 560f);
            var ccVlg = campCard.AddComponent<VerticalLayoutGroup>();
            ccVlg.padding = new RectOffset(38, 38, 30, 28);
            ccVlg.spacing = 10f;
            ccVlg.childControlHeight = true;
            ccVlg.childControlWidth = true;
            ccVlg.childForceExpandHeight = false;

            var cHdr = CreateTmp(campCard.transform, "KAMP MOLASI", 19, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            cHdr.richText = true;
            var cRoute = CreateTmp(campCard.transform, "", 12.5f, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.Center, crispFont);
            cRoute.richText = true;
            cRoute.textWrappingMode = TextWrappingModes.Normal;
            var cBadges = CreateTmp(campCard.transform, "", 12, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.Center, crispFont);
            cBadges.richText = true;
            cBadges.textWrappingMode = TextWrappingModes.Normal;
            var cBanter = CreateTmp(campCard.transform, "", 13.5f, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            cBanter.richText = true;
            cBanter.textWrappingMode = TextWrappingModes.Normal;
            cBanter.gameObject.AddComponent<LayoutElement>().minHeight = 132f;
            var cCount = CreateTmp(campCard.transform, "Kalan Kamp Aksiyonu: 2 / 2", 13, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            cCount.richText = true;

            var cActRow = CreateHBox(campCard.transform, "CampActionsRow", 44f, 10f);
            cActRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var (cHealBtn, _) = CreateBannerButton(cActRow.transform, "Yaraları Sar (+6)", grimoireSprites.buttonBanner, 195f, 44f, crispFont);
            var (cRepairBtn, _) = CreateBannerButton(cActRow.transform, "Onar & Kilit Aç", grimoireSprites.buttonBanner, 195f, 44f, crispFont);
            var (cCluesBtn, _) = CreateBannerButton(cActRow.transform, "İpuçları (+2)", grimoireSprites.buttonBanner, 195f, 44f, crispFont);
            var (cWatchBtn, _) = CreateBannerButton(cActRow.transform, "Nöbet (+1 Odak)", grimoireSprites.buttonBanner, 195f, 44f, crispFont);

            var cGoRow = CreateHBox(campCard.transform, "CampProceedRow", 46f, 0f);
            cGoRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var (cProceedBtn, _) = CreateBannerButton(cGoRow.transform, "Yola Çık (Sonraki Bölüm)", grimoireSprites.buttonBanner, 280f, 46f, crispFont);

            var campUI = modalsHostGo.AddComponent<CampInterludeUI>();
            Wire(campUI, "rootPanel", campRoot);
            Wire(campUI, "headerText", cHdr);
            Wire(campUI, "routeMapText", cRoute);
            Wire(campUI, "badgesText", cBadges);
            Wire(campUI, "banterText", cBanter);
            Wire(campUI, "actionCounterText", cCount);
            Wire(campUI, "healActionBtn", cHealBtn);
            Wire(campUI, "repairActionBtn", cRepairBtn);
            Wire(campUI, "cluesActionBtn", cCluesBtn);
            Wire(campUI, "watchActionBtn", cWatchBtn);
            Wire(campUI, "proceedButton", cProceedBtn);
            campRoot.SetActive(false);

            // ---- FULL 5-CHAPTER CAMPAIGN CHRONICLE ----
            var chronRoot = CreateSolidPanel(modalsHostGo.transform, "CampaignChronicleRoot", new Color(0.03f, 0.025f, 0.03f, 0.94f));
            Stretch(chronRoot.GetComponent<RectTransform>());
            var chronCard = CreateSlicedPanel(chronRoot.transform, "ChronicleCard", grimoireSprites.parchmentPanel, ObsidianTheme.ParchmentTint);
            var chronRect = chronCard.GetComponent<RectTransform>();
            chronRect.anchorMin = new Vector2(0.5f, 0.5f);
            chronRect.anchorMax = new Vector2(0.5f, 0.5f);
            chronRect.sizeDelta = new Vector2(860f, 580f);
            var chronVlg = chronCard.AddComponent<VerticalLayoutGroup>();
            chronVlg.padding = new RectOffset(44, 44, 34, 30);
            chronVlg.spacing = 10f;
            chronVlg.childControlHeight = true;
            chronVlg.childControlWidth = true;
            chronVlg.childForceExpandHeight = false;

            var chTitle = CreateTmp(chronCard.transform, "SEFER KRONİĞİ", 21, ObsidianTheme.HeadingAccent, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var chDyn = CreateTmp(chronCard.transform, "", 15, ObsidianTheme.StatusFull, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var chEpi = CreateTmp(chronCard.transform, "", 14.5f, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            chEpi.richText = true;
            chEpi.textWrappingMode = TextWrappingModes.Normal;
            var chDet = CreateTmp(chronCard.transform, "", 13, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            chDet.richText = true;
            chDet.textWrappingMode = TextWrappingModes.Normal;
            chDet.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var chBtnRow = CreateHBox(chronCard.transform, "ChronicleBtnRow", 46f, 0f);
            chBtnRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var (chRestartBtn, _) = CreateBannerButton(chBtnRow.transform, "Yeni Sefer Başlat", grimoireSprites.buttonBanner, 250f, 46f, crispFont);

            var chronicleUI = modalsHostGo.AddComponent<CampaignChronicleUI>();
            Wire(chronicleUI, "rootPanel", chronRoot);
            Wire(chronicleUI, "endingTitleText", chTitle);
            Wire(chronicleUI, "dynamicTitleText", chDyn);
            Wire(chronicleUI, "epilogueText", chEpi);
            Wire(chronicleUI, "chronicleDetailsText", chDet);
            Wire(chronicleUI, "restartCampaignButton", chRestartBtn);
            chronRoot.SetActive(false);

            // ---- FULL-SCREEN ATTACK VFX & FLOATING CALLOUT LAYERS ----
            var vfxLayerGo = new GameObject("AttackVfxOverlayLayer");
            vfxLayerGo.transform.SetParent(canvasGo.transform, false);
            Stretch(vfxLayerGo.AddComponent<RectTransform>());
            var attackVfxOverlay = vfxLayerGo.AddComponent<AttackVfxOverlay>();

            var calloutLayerGo = new GameObject("FloatingCalloutLayer");
            calloutLayerGo.transform.SetParent(canvasGo.transform, false);
            Stretch(calloutLayerGo.AddComponent<RectTransform>());
            var floatingCalloutUI = calloutLayerGo.AddComponent<FloatingCalloutUI>();

            // ---- FULL-SCREEN REGION CROSSFADE OVERLAY ----
            var regionFadeGo = CreateSolidPanel(canvasGo.transform, "RegionFadeOverlay", new Color(0.03f, 0.03f, 0.04f, 0f));
            var regionFadeImg = regionFadeGo.GetComponent<Image>();
            regionFadeImg.raycastTarget = false;
            Stretch(regionFadeGo.GetComponent<RectTransform>());

            // ---- STAGE REGION CROSSFADE CONTROLLER (Tavern <-> Forest) ----
            var regionCtrl = stageRoot.AddComponent<StageRegionController>();
            Wire(regionCtrl, "bgRenderer", bgLayer.GetComponent<SpriteRenderer>());
            Wire(regionCtrl, "midRenderer", mgLayer.GetComponent<SpriteRenderer>());
            Wire(regionCtrl, "fgRenderer", fgLayer.GetComponent<SpriteRenderer>());
            Wire(regionCtrl, "tavernBg", bgSprite);
            Wire(regionCtrl, "tavernMid", mgSprite);
            Wire(regionCtrl, "tavernFg", fgSprite);
            Wire(regionCtrl, "forestBg", forestBgSprite);
            Wire(regionCtrl, "forestMid", forestMidSprite);
            Wire(regionCtrl, "forestFg", forestFgSprite);
            Wire(regionCtrl, "minesBg", minesBgSprite);
            Wire(regionCtrl, "minesMid", minesMidSprite);
            Wire(regionCtrl, "minesFg", minesFgSprite);
            Wire(regionCtrl, "undercityBg", undercityBgSprite);
            Wire(regionCtrl, "undercityMid", undercityMidSprite);
            Wire(regionCtrl, "undercityFg", undercityFgSprite);
            Wire(regionCtrl, "dungeonBg", dungeonBgSprite);
            Wire(regionCtrl, "dungeonMid", dungeonMidSprite);
            Wire(regionCtrl, "dungeonFg", dungeonFgSprite);
            Wire(regionCtrl, "globalLight", globalLight);
            Wire(regionCtrl, "primaryAccentLight", fireplaceLight);
            Wire(regionCtrl, "primaryAccentFlicker", fpFlicker);
            Wire(regionCtrl, "secondaryAccentLight", windowLight);
            Wire(regionCtrl, "secondaryAccentFlicker", winFlicker);
            Wire(regionCtrl, "npcFocusLight", npcLight);
            Wire(regionCtrl, "primaryParticles", emberPs);
            Wire(regionCtrl, "dustParticles", dustPs);
            Wire(regionCtrl, "regionFadeOverlay", regionFadeImg);
            Wire(regionCtrl, "audioManager", audioMgr);
            WireFloat(regionCtrl, "cameraOrthoSize", CameraOrthoSize);
            WireFloat(regionCtrl, "referenceAspect", ReferenceAspect);
            WireFloat(regionCtrl, "parallaxBleedFactor", ParallaxBleedFactor);

            // ---- SESSION CONTROLLER ----
            var scenarioAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(ScenarioJsonAssetPath);
            var chapter5Asset = AssetDatabase.LoadAssetAtPath<TextAsset>(Chapter5JsonAssetPath);
            var ctrlGo = new GameObject("GoldenSliceController");
            var ctrl = ctrlGo.AddComponent<GoldenSliceController>();
            Wire(ctrl, "scenarioJsonAsset", scenarioAsset);
            Wire(ctrl, "chapter5JsonAsset", chapter5Asset);
            Wire(ctrl, "npcPresenter", npcPresenter);
            Wire(ctrl, "regionController", regionCtrl);
            Wire(ctrl, "juiceController", juiceCtrl);
            Wire(ctrl, "audioManager", audioMgr);
            Wire(ctrl, "uiSprites", grimoireSprites);
            Wire(ctrl, "attackVfxOverlay", attackVfxOverlay);
            Wire(ctrl, "floatingCalloutUI", floatingCalloutUI);
            Wire(ctrl, "clockRadialFill", clkFill);
            Wire(ctrl, "clockValueText", clkText);
            Wire(ctrl, "worldClockText", wcText);
            Wire(ctrl, "modeToggleButton", modeBtn);
            Wire(ctrl, "modeToggleLabel", modeLbl);
            Wire(ctrl, "fastRollToggleButton", fastBtn);
            Wire(ctrl, "fastRollToggleLabel", fastLbl);
            Wire(ctrl, "stanceCycleButton", stanceCycleBtn);
            Wire(ctrl, "stanceCycleLabel", stanceCycleLbl);
            Wire(ctrl, "quitButton", quitBtn);
            Wire(ctrl, "speakerHeaderText", speakerText);
            Wire(ctrl, "sceneTitleText", titleText);
            Wire(ctrl, "narrativeBodyText", bodyText);
            Wire(ctrl, "statusLogText", statusLogText);
            Wire(ctrl, "choicesContainer", choicesRoot.transform);
            Wire(ctrl, "partyStripUI", partyStripUI);
            Wire(ctrl, "assistWindowUI", assistWindowUI);
            Wire(ctrl, "summaryUI", summaryUI);
            Wire(ctrl, "bossHudUI", bossHudUI);
            Wire(ctrl, "campInterludeUI", campUI);
            Wire(ctrl, "campaignChronicleUI", chronicleUI);

            string scenePath = ScenesDir + "/GoldenSlice_KulGecesi.unity";
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            if (File.Exists(PartySetupSceneBuilder.PartySetupScenePath))
            {
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(PartySetupSceneBuilder.PartySetupScenePath, true),
                    new EditorBuildSettingsScene(scenePath, true)
                };
            }
            else
            {
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Zindan] Tabletop Grimoire UI & Golden Slice scene saved ({saved}) at {scenePath}!");
        }

        // ======================== PERSISTED TURKISH TMP FONT ========================

        private static TMP_FontAsset ResolveOrCreateCrispTmpFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TurkishFontAssetPath);
            if (existing != null && existing.material != null) return existing;

            if (File.Exists(LiberationTtfPath))
            {
                var sourceTtf = AssetDatabase.LoadAssetAtPath<Font>(LiberationTtfPath);
                if (sourceTtf != null)
                {
                    var created = TMP_FontAsset.CreateFontAsset(sourceTtf);
                    if (created != null && created.material != null)
                    {
                        created.name = "ZindanTurkishSDF";
                        AssetDatabase.CreateAsset(created, TurkishFontAssetPath);

                        if (created.material != null && !AssetDatabase.Contains(created.material))
                        {
                            created.material.name = "ZindanTurkishSDF_Material";
                            AssetDatabase.AddObjectToAsset(created.material, created);
                        }
                        if (created.atlasTexture != null && !AssetDatabase.Contains(created.atlasTexture))
                        {
                            created.atlasTexture.name = "ZindanTurkishSDF_Atlas";
                            AssetDatabase.AddObjectToAsset(created.atlasTexture, created);
                        }

                        EditorUtility.SetDirty(created);
                        AssetDatabase.SaveAssets();
                        return created;
                    }
                }
            }

            try
            {
                if (TMP_Settings.defaultFontAsset != null && TMP_Settings.defaultFontAsset.material != null)
                    return TMP_Settings.defaultFontAsset;
            }
            catch
            {
                // Ignore if TMP Settings unavailable
            }

            return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        // ======================== URP PARTICLES & SOFT GLOW ========================

        private static Texture2D GenerateSoftParticleGlowTexture(string assetPath)
        {
            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x / (float)(sz - 1)) * 2f - 1f;
                    float dy = (y / (float)(sz - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrLoadParticleGlowMaterial(Texture2D glowTex)
        {
            Shader shader =
                Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ??
                Shader.Find("Sprites/Default");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(ParticleMatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, ParticleMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (glowTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", glowTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", glowTex);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static ParticleSystem ConfigureGlowParticles(
            GameObject go, Material particleMat, Color startColor,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax,
            float rateOverTime, Vector3 boxScale, Vector2 velXRange, Vector2 velYRange, int sortingOrder)
        {
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = startColor;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.08f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var em = ps.emission;
            em.rateOverTime = rateOverTime;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(velXRange.x, velXRange.y);
            vel.y = new ParticleSystem.MinMaxCurve(velYRange.x, velYRange.y);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sharedMaterial = particleMat;
                r.sortingOrder = sortingOrder;
            }
            return ps;
        }

        // ======================== CRISP TEXTURE IMPORTER & URP CHECKS ========================

        private static Sprite ConfigureAndLoadRealSprite(string assetPath, bool isTransparent)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[Zindan] Art file not found: {assetPath}");
                return null;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = isTransparent;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.npotScale = TextureImporterNPOTScale.None;

                int maxDim = 2048;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (tex != null && (tex.width > 2048 || tex.height > 2048)) maxDim = 4096;
                importer.maxTextureSize = maxDim;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void EnforceUrpCrispRenderScale()
        {
            var defaultUrp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (defaultUrp == null)
            {
                string rendererPath = SettingsDir + "/ZindanRenderer2D.asset";
                string urpPath = SettingsDir + "/ZindanURP2DAsset.asset";

                var renderer2D = AssetDatabase.LoadAssetAtPath<Renderer2DData>(rendererPath);
                if (renderer2D == null)
                {
                    renderer2D = ScriptableObject.CreateInstance<Renderer2DData>();
                    AssetDatabase.CreateAsset(renderer2D, rendererPath);
                }

                defaultUrp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
                if (defaultUrp == null)
                {
                    defaultUrp = UniversalRenderPipelineAsset.Create(renderer2D);
                    AssetDatabase.CreateAsset(defaultUrp, urpPath);
                }

                defaultUrp.renderScale = 1.0f;
                EditorUtility.SetDirty(defaultUrp);
                GraphicsSettings.defaultRenderPipeline = defaultUrp;
                QualitySettings.renderPipeline = defaultUrp;
                AssetDatabase.SaveAssets();
            }
            else if (!Mathf.Approximately(defaultUrp.renderScale, 1.0f))
            {
                defaultUrp.renderScale = 1.0f;
                EditorUtility.SetDirty(defaultUrp);
            }

            var qualityUrp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (qualityUrp != null && !Mathf.Approximately(qualityUrp.renderScale, 1.0f))
            {
                qualityUrp.renderScale = 1.0f;
                EditorUtility.SetDirty(qualityUrp);
            }
        }

        private static void RemovePixelPerfectCameraIfPresent(GameObject camGo)
        {
            var ppc = camGo.GetComponent<PixelPerfectCamera>();
            if (ppc != null) Object.DestroyImmediate(ppc);
        }

        private static void CleanupStaleLowResPlaceholders()
        {
            string oldDir = "Assets/_Project/Art/Placeholders";
            if (AssetDatabase.IsValidFolder(oldDir)) AssetDatabase.DeleteAsset(oldDir);
        }

        private static Material CreateOrLoadLitMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LitMatPath);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default") ?? Shader.Find("Sprites/Default");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, LitMatPath);
            return mat;
        }

        private static Material CreateOrLoadUnlitMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitMatPath);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, UnlitMatPath);
            return mat;
        }

        private static Sprite GenerateSolidSprite(string path, Color color)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var px = new Color[256];
            for (int i = 0; i < px.Length; i++) px[i] = color;
            tex.SetPixels(px);
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 16f;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ======================== LAYER & GRIMOIRE UI HELPERS ========================

        private static GameObject CreateScaledEnvLayer(
            Transform parent, string name, Sprite sp, Material mat, float z, int sortingOrder, float targetW, float targetH)
        {
            Vector2 boundsSize = sp.bounds.size;
            float sx = boundsSize.x > 0.001f ? targetW / boundsSize.x : 1f;
            float sy = boundsSize.y > 0.001f ? targetH / boundsSize.y : 1f;
            float uniform = Mathf.Max(sx, sy);
            return CreateRawSpriteLayer(parent, name, sp, mat, z, sortingOrder, new Vector3(uniform, uniform, 1f));
        }

        private static float ComputeUniformHeightScale(Sprite sp, float targetHeightUnits)
        {
            if (sp == null || sp.bounds.size.y <= 0.001f) return 1f;
            return targetHeightUnits / sp.bounds.size.y;
        }

        private static GameObject CreateRawSpriteLayer(
            Transform parent, string name, Sprite sp, Material mat, float z, int sortingOrder, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = sortingOrder;
            if (mat != null) sr.sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateSolidPanel(Transform parent, string name, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>().localScale = Vector3.one;
            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        private static GameObject CreateSlicedPanel(Transform parent, string name, Sprite sprite, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>().localScale = Vector3.one;
            var img = go.AddComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }
            img.color = tint;
            return go;
        }

        private static GameObject CreateHBox(Transform parent, string name, float height, float spacing)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlHeight = true;
            h.childControlWidth = false;
            h.childForceExpandWidth = false;
            go.AddComponent<LayoutElement>().minHeight = height;
            return go;
        }

        private static (Button, TextMeshProUGUI) CreatePillButton(
            Transform parent, string label, Sprite pillSprite, float width, float height, TMP_FontAsset font)
        {
            var go = CreateSlicedPanel(parent, "Pill_" + label, pillSprite, ObsidianTheme.ParchmentTint);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minHeight = height;
            var btn = go.AddComponent<Button>();
            go.AddComponent<GrimoireButtonFX>().CaptureCurrentAsBase();
            var txt = CreateTmp(go.transform, label, 12, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, font);
            Stretch(txt.rectTransform);
            return (btn, txt);
        }

        private static (Button, TextMeshProUGUI) CreateBannerButton(
            Transform parent, string label, Sprite bannerSprite, float width, float height, TMP_FontAsset font)
        {
            var go = CreateSlicedPanel(parent, "Btn_" + label, bannerSprite, ObsidianTheme.ParchmentTint);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minHeight = height;
            var btn = go.AddComponent<Button>();
            go.AddComponent<GrimoireButtonFX>().CaptureCurrentAsBase();
            var txt = CreateTmp(go.transform, label, 13.5f, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, font);
            Stretch(txt.rectTransform);
            return (btn, txt);
        }

        private static TextMeshProUGUI CreateTmp(
            Transform parent, string content, float size, Color col, FontStyles style, TextAlignmentOptions align, TMP_FontAsset font)
        {
            var go = new GameObject("TMP_Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.rectTransform.localScale = Vector3.one;
            if (font != null && font.material != null) t.font = font;
            else ObsidianTheme.ApplyCrispFont(t);
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.text = content;
            t.raycastTarget = false;
            return t;
        }

        private static Color HexColor(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        private static void Wire(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(fieldName);
            if (p != null) { p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void WireFloat(Object target, string fieldName, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(fieldName);
            if (p != null) { p.floatValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void WireVector3(Object target, string fieldName, Vector3 value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(fieldName);
            if (p != null) { p.vector3Value = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void EnsureDirs()
        {
            if (!Directory.Exists(EnvDir)) Directory.CreateDirectory(EnvDir);
            if (!Directory.Exists(PortraitsDir)) Directory.CreateDirectory(PortraitsDir);
            if (!Directory.Exists(UiArtDir)) Directory.CreateDirectory(UiArtDir);
            if (!Directory.Exists(ResourcesDir)) Directory.CreateDirectory(ResourcesDir);
            if (!Directory.Exists(SettingsDir)) Directory.CreateDirectory(SettingsDir);
            if (!Directory.Exists(ScenesDir)) Directory.CreateDirectory(ScenesDir);
        }
    }
}
