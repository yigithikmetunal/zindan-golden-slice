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
    /// - Resolves or creates a persisted Turkish SDF TMP_FontAsset before building any UI.
    /// - Enforces crisp Bilinear / CompressedHQ / maxTextureSize>=2048 / mipmap=false TextureImporter settings
    ///   on all 5 real art PNGs (Tavern_BG, Tavern_Mid, Tavern_FG, NPC_Alaric, NPC_Soren).
    /// - Configures URP-safe soft radial glow particles with matching TwoConstants velocity curves on all 3 axes.
    /// - Builds and saves Assets/_Project/Scenes/GoldenSlice_KulGecesi.unity cleanly.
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

            // 0. Resolve & persist a valid Turkish SDF TMP_FontAsset BEFORE creating any UI
            TMP_FontAsset crispFont = ResolveOrCreateCrispTmpFont();
            ObsidianTheme.SetPreferredFont(crispFont);

            // 1. Configure crisp TextureImporter settings & load the 5 real art sprites
            Sprite bgSprite = ConfigureAndLoadRealSprite(TavernBgPath, isTransparent: false);
            Sprite mgSprite = ConfigureAndLoadRealSprite(TavernMidPath, isTransparent: true);
            Sprite fgSprite = ConfigureAndLoadRealSprite(TavernFgPath, isTransparent: true);
            Sprite alaricSprite = ConfigureAndLoadRealSprite(NpcAlaricPath, isTransparent: true);
            Sprite sorenSprite = ConfigureAndLoadRealSprite(NpcSorenPath, isTransparent: true);

            if (bgSprite == null || mgSprite == null || fgSprite == null || alaricSprite == null || sorenSprite == null)
            {
                Debug.LogError("[Zindan] Real art sprites missing under Assets/_Project/Art/Environments or Portraits! Please verify all 5 PNG files exist.");
                return;
            }

            Material litMat = CreateOrLoadLitMaterial();
            Texture2D particleGlowTex = GenerateSoftParticleGlowTexture(ParticleGlowTexPath);
            Material particleMat = CreateOrLoadParticleGlowMaterial(particleGlowTex);
            Sprite ringSprite = GenerateCrispRadialRingSprite(UiArtDir + "/ui_radial_ring.png");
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

            // 3. 2.5D Living Tavern Stage with Exact Sorting Orders (-10, 0, +5, +10) & ~10% Bleed
            var stageRoot = new GameObject("AltinKadehStage");
            var parallax = stageRoot.AddComponent<ParallaxStageController>();

            float targetWorldH = CameraOrthoSize * 2f * ParallaxBleedFactor;
            float targetWorldW = targetWorldH * ReferenceAspect;

            var bgLayer = CreateScaledEnvLayer(stageRoot.transform, "Tavern_BG", bgSprite, litMat, 0f, -10, targetWorldW, targetWorldH);
            var mgLayer = CreateScaledEnvLayer(stageRoot.transform, "Tavern_Mid", mgSprite, litMat, -0.1f, 0, targetWorldW, targetWorldH);
            var fgLayer = CreateScaledEnvLayer(stageRoot.transform, "Tavern_FG", fgSprite, litMat, -0.3f, 10, targetWorldW, targetWorldH);

            // Clutch dimmer sits between Mid (0) and NPC (+5)
            var dimmerGo = CreateRawSpriteLayer(stageRoot.transform, "ClutchBackdropDimmer", whiteSprite, null, -0.15f, 2, new Vector3(28f, 18f, 1f));
            var dimmerSr = dimmerGo.GetComponent<SpriteRenderer>();
            dimmerSr.color = new Color(0.03f, 0.02f, 0.04f, 0f);

            // NPC Character Layer (Order +5, Parallax 0.55) tucked down so waist hides behind bottom UI while face & parchment stay open
            var charLayer = new GameObject("NpcCharacterLayer");
            charLayer.transform.SetParent(stageRoot.transform, false);
            charLayer.transform.localPosition = new Vector3(0f, 0f, -0.2f);

            var npcGo = new GameObject("NpcPortrait");
            npcGo.transform.SetParent(charLayer.transform, false);
            npcGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            float npcScale = ComputeUniformHeightScale(sorenSprite, 7.8f);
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

            // 4. 2D URP Lighting Aligned to Real Tavern_BG Artwork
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
            npcLightGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var npcLight = npcLightGo.AddComponent<Light2D>();
            npcLight.lightType = Light2D.LightType.Point;
            npcLight.color = HexColor("#FFE0BC");
            npcLight.intensity = 0.80f;
            npcLight.pointLightOuterRadius = 7.5f;
            npcLight.pointLightInnerRadius = 1.8f;

            Wire(npcPresenter, "portraitRenderer", npcSr);
            Wire(npcPresenter, "sorenSprite", sorenSprite);
            Wire(npcPresenter, "alaricSprite", alaricSprite);
            Wire(npcPresenter, "npcFocusLight", npcLight);
            WireFloat(npcPresenter, "focusLightActiveIntensity", 0.80f);
            WireVector3(npcPresenter, "restingLocalPosition", new Vector3(0f, -0.45f, 0f));

            // 5. Two URP-Safe Particle Systems (Fireplace Embers + Subtle Tavern Dust)
            var embersGo = new GameObject("FireplaceEmbersPS");
            embersGo.transform.SetParent(stageRoot.transform, false);
            embersGo.transform.localPosition = new Vector3(6.5f, -2.4f, 0f);
            var emberPs = ConfigureGlowParticles(
                embersGo,
                particleMat,
                HexColor("#FF9E3D"),
                0.06f, 0.16f,
                2.2f, 4.0f,
                16f,
                new Vector3(3.2f, 2.2f, 1f),
                new Vector2(-0.22f, 0.14f),
                new Vector2(0.35f, 1.05f),
                8);

            var dustGo = new GameObject("TavernAshDustPS");
            dustGo.transform.SetParent(stageRoot.transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            ConfigureGlowParticles(
                dustGo,
                particleMat,
                new Color(0.95f, 0.92f, 0.88f, 0.24f),
                0.04f, 0.11f,
                4.5f, 7.5f,
                14f,
                new Vector3(18f, 10f, 1f),
                new Vector2(-0.15f, 0.15f),
                new Vector2(-0.12f, 0.08f),
                8);

            // 6. Audio Manager & Game Juice Controller
            var audioGo = new GameObject("GoldenSliceAudioManager");
            var audioMgr = audioGo.AddComponent<GoldenSliceAudioManager>();

            var juiceGo = new GameObject("GameJuiceController");
            var juiceCtrl = juiceGo.AddComponent<GameJuiceController>();

            // 7. EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            // 8. Obsidian & Crimson Command Desk Canvas (Screen Space - Overlay, 1920x1080, match=0.5)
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
            var vigGo = CreatePanel(canvasGo.transform, "CrimsonVignetteOverlay", new Color(0.72f, 0.14f, 0.16f, 0f));
            var vigImg = vigGo.GetComponent<Image>();
            vigImg.raycastTarget = false;
            Stretch(vigGo.GetComponent<RectTransform>());

            var beamGo = CreatePanel(canvasGo.transform, "AssistGoldenBeam", ObsidianTheme.AccentGold);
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

            // ---- TOP-LEFT HUD: Threat Clock [0/4] + Mode/FastRoll + Stances ----
            var topLeft = CreatePanel(canvasGo.transform, "TopLeftHud", ObsidianTheme.BgSurface, ObsidianTheme.BorderGold);
            var tlRect = topLeft.GetComponent<RectTransform>();
            tlRect.anchorMin = new Vector2(0f, 1f);
            tlRect.anchorMax = new Vector2(0f, 1f);
            tlRect.pivot = new Vector2(0f, 1f);
            tlRect.anchoredPosition = new Vector2(20f, -18f);
            tlRect.sizeDelta = new Vector2(380f, 198f);
            tlRect.localScale = Vector3.one;
            var tlVlg = topLeft.AddComponent<VerticalLayoutGroup>();
            tlVlg.padding = new RectOffset(14, 14, 12, 12);
            tlVlg.spacing = 8f;
            tlVlg.childControlHeight = true;
            tlVlg.childControlWidth = true;
            tlVlg.childForceExpandHeight = false;

            var clkRow = new GameObject("ClockRow");
            clkRow.transform.SetParent(topLeft.transform, false);
            var clkRowH = clkRow.AddComponent<HorizontalLayoutGroup>();
            clkRowH.spacing = 12f;
            clkRowH.childControlHeight = true;
            clkRowH.childControlWidth = true;
            clkRowH.childForceExpandWidth = false;
            clkRowH.childAlignment = TextAnchor.MiddleLeft;
            clkRow.AddComponent<LayoutElement>().minHeight = 56f;

            var clkBg = CreatePanel(clkRow.transform, "ClockRingBg", new Color(0.06f, 0.05f, 0.08f, 0.95f));
            clkBg.GetComponent<Image>().sprite = ringSprite;
            var clkBgLe = clkBg.AddComponent<LayoutElement>();
            clkBgLe.preferredWidth = 54f;
            clkBgLe.preferredHeight = 54f;
            clkBgLe.flexibleWidth = 0f;

            var clkFillGo = CreatePanel(clkBg.transform, "ClockRingFill", ObsidianTheme.AccentCrimson);
            var clkFill = clkFillGo.GetComponent<Image>();
            clkFill.sprite = ringSprite;
            clkFill.type = Image.Type.Filled;
            clkFill.fillMethod = Image.FillMethod.Radial360;
            clkFill.fillOrigin = (int)Image.Origin360.Top;
            clkFill.fillClockwise = true;
            clkFill.fillAmount = 0f;
            Stretch(clkFill.rectTransform);

            var clkText = CreateTmp(clkRow.transform, "ŞÜPHE VE BASKIN\n0 / 4", 15, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, crispFont);
            var clkTxtLe = clkText.gameObject.AddComponent<LayoutElement>();
            clkTxtLe.flexibleWidth = 1f;
            clkTxtLe.minWidth = 240f;

            var togRow = CreateHBox(topLeft.transform, "TogglesRow", 34f, 8f);
            var (modeBtn, modeLbl) = CreateButton(togRow.transform, "Mod: SOLO (1 Oyuncu)", ObsidianTheme.BgElevated, ObsidianTheme.AccentGold, 174f, 34f, crispFont);
            var (fastBtn, fastLbl) = CreateButton(togRow.transform, "Hızlı Zar: KAPALI", ObsidianTheme.BgElevated, ObsidianTheme.BorderGold, 154f, 34f, crispFont);

            var stanceRow = CreateHBox(topLeft.transform, "StancesRow", 30f, 6f);
            var (aggBtn, _) = CreateButton(stanceRow.transform, "Saldırgan", ObsidianTheme.BgElevated, ObsidianTheme.AccentCrimson, 108f, 30f, crispFont);
            var (balBtn, _) = CreateButton(stanceRow.transform, "Dengeli", ObsidianTheme.BgElevated, ObsidianTheme.AccentGold, 108f, 30f, crispFont);
            var (defBtn, _) = CreateButton(stanceRow.transform, "Savunmacı", ObsidianTheme.BgElevated, ObsidianTheme.StatusLocked, 108f, 30f, crispFont);
            var stanceStatusText = CreateTmp(topLeft.transform, "Duruş: DENGELİ", 12, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, crispFont);
            stanceStatusText.gameObject.AddComponent<LayoutElement>().minHeight = 18f;

            // ---- CENTER-BOTTOM STORY & VOTE PANEL (820x250 above party strip) ----
            var storyPanel = CreatePanel(canvasGo.transform, "StoryInteractionPanel", ObsidianTheme.BgSurface, ObsidianTheme.BorderGold);
            var spRect = storyPanel.GetComponent<RectTransform>();
            spRect.anchorMin = new Vector2(0.5f, 0f);
            spRect.anchorMax = new Vector2(0.5f, 0f);
            spRect.pivot = new Vector2(0.5f, 0f);
            spRect.anchoredPosition = new Vector2(0f, 146f);
            spRect.sizeDelta = new Vector2(820f, 250f);
            spRect.localScale = Vector3.one;
            var spVlg = storyPanel.AddComponent<VerticalLayoutGroup>();
            spVlg.padding = new RectOffset(20, 20, 12, 12);
            spVlg.spacing = 6f;
            spVlg.childControlHeight = true;
            spVlg.childControlWidth = true;
            spVlg.childForceExpandHeight = false;

            var speakerText = CreateTmp(storyPanel.transform, "SOREN — YARALI KAÇAK BÜYÜCÜ ÇIRAĞI", 13, ObsidianTheme.AccentGold, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, crispFont);
            speakerText.gameObject.AddComponent<LayoutElement>().minHeight = 20f;

            var titleText = CreateTmp(storyPanel.transform, "Perde 1 — Kül Gecesi", 20, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, crispFont);
            titleText.gameObject.AddComponent<LayoutElement>().minHeight = 26f;

            var bodyText = CreateTmp(storyPanel.transform, "", 14, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.gameObject.AddComponent<LayoutElement>().minHeight = 64f;

            var choicesRoot = new GameObject("ChoicesContainer");
            choicesRoot.transform.SetParent(storyPanel.transform, false);
            var chVlg = choicesRoot.AddComponent<VerticalLayoutGroup>();
            chVlg.spacing = 6f;
            chVlg.childControlHeight = true;
            chVlg.childControlWidth = true;
            chVlg.childForceExpandHeight = false;
            choicesRoot.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var statusLogText = CreateTmp(storyPanel.transform, "", 12, ObsidianTheme.TextMuted, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, crispFont);
            statusLogText.gameObject.AddComponent<LayoutElement>().minHeight = 20f;

            // ---- BOTTOM 4-HERO PARTY STRIP ----
            var stripPanel = CreatePanel(canvasGo.transform, "BottomPartyStrip", new Color(0.05f, 0.045f, 0.065f, 0.92f), ObsidianTheme.AccentGold);
            var stRect = stripPanel.GetComponent<RectTransform>();
            stRect.anchorMin = new Vector2(0f, 0f);
            stRect.anchorMax = new Vector2(1f, 0f);
            stRect.pivot = new Vector2(0.5f, 0f);
            stRect.anchoredPosition = new Vector2(0f, 10f);
            stRect.sizeDelta = new Vector2(-40f, 124f);
            stRect.localScale = Vector3.one;
            var stHlg = stripPanel.AddComponent<HorizontalLayoutGroup>();
            stHlg.padding = new RectOffset(10, 10, 8, 8);
            stHlg.spacing = 10f;
            stHlg.childControlHeight = true;
            stHlg.childControlWidth = true;

            var partyStripUI = stripPanel.AddComponent<PartyStripUI>();
            Wire(partyStripUI, "cardsRoot", stripPanel.transform);

            // ---- ALWAYS-ACTIVE MODALS HOST (ensures Awake() runs cleanly while modal roots start hidden!) ----
            var modalsHostGo = new GameObject("CanvasModalsHost");
            modalsHostGo.transform.SetParent(canvasGo.transform, false);
            Stretch(modalsHostGo.AddComponent<RectTransform>());

            // ---- CENTERED D20 + 4-SECOND ASSIST MODAL ----
            var assistModalBg = CreatePanel(modalsHostGo.transform, "AssistRollModalRoot", new Color(0.04f, 0.035f, 0.055f, 0.78f));
            Stretch(assistModalBg.GetComponent<RectTransform>());
            var assistCard = CreatePanel(assistModalBg.transform, "AssistCard", ObsidianTheme.BgElevated, ObsidianTheme.AccentGold);
            var acRect = assistCard.GetComponent<RectTransform>();
            acRect.anchorMin = new Vector2(0.5f, 0.5f);
            acRect.anchorMax = new Vector2(0.5f, 0.5f);
            acRect.sizeDelta = new Vector2(680f, 380f);
            acRect.localScale = Vector3.one;
            var acVlg = assistCard.AddComponent<VerticalLayoutGroup>();
            acVlg.padding = new RectOffset(22, 22, 18, 18);
            acVlg.spacing = 10f;
            acVlg.childControlHeight = true;
            acVlg.childControlWidth = true;
            acVlg.childForceExpandHeight = false;

            var aTitle = CreateTmp(assistCard.transform, "KRİTİK ZAR • 1d20", 16, ObsidianTheme.AccentGold, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var aDieVal = CreateTmp(assistCard.transform, "20", 60, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var aMath = CreateTmp(assistCard.transform, "", 15, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.Center, crispFont);
            var aVerdict = CreateTmp(assistCard.transform, "", 17, ObsidianTheme.StatusFull, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);

            var assistSection = new GameObject("AssistSection");
            assistSection.transform.SetParent(assistCard.transform, false);
            var asVlg = assistSection.AddComponent<VerticalLayoutGroup>();
            asVlg.spacing = 6f;
            asVlg.childControlHeight = true;
            asVlg.childControlWidth = true;

            var barBg = CreatePanel(assistSection.transform, "CountdownBarBg", ObsidianTheme.BgVoid);
            barBg.AddComponent<LayoutElement>().minHeight = 12f;
            var barFillGo = CreatePanel(barBg.transform, "CountdownFill", ObsidianTheme.AccentGold);
            var barFill = barFillGo.GetComponent<Image>();
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            Stretch(barFill.rectTransform);

            var cdLabel = CreateTmp(assistSection.transform, "ARKADAŞ YARDIMI — 4.0 sn", 14, ObsidianTheme.AccentGold, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var assistBtnRow = CreateHBox(assistSection.transform, "AssistButtonsRow", 42f, 8f);
            assistBtnRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;

            var (skipBtn, skipLbl) = CreateButton(assistCard.transform, "Devam Et", ObsidianTheme.BgSurface, ObsidianTheme.AccentGold, 240f, 38f, crispFont);

            var assistWindowUI = modalsHostGo.AddComponent<AssistWindowUI>();
            Wire(assistWindowUI, "modalRoot", assistModalBg);
            Wire(assistWindowUI, "cardOutline", assistCard.GetComponent<Outline>());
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
            assistModalBg.SetActive(false);

            // ---- MINI CAMPAIGN SUMMARY OVERLAY ----
            var sumRoot = CreatePanel(modalsHostGo.transform, "GoldenSliceSummaryRoot", new Color(0.04f, 0.035f, 0.055f, 0.94f));
            Stretch(sumRoot.GetComponent<RectTransform>());
            var sumCard = CreatePanel(sumRoot.transform, "SummaryCard", ObsidianTheme.BgSurface, ObsidianTheme.AccentGold);
            var scRect = sumCard.GetComponent<RectTransform>();
            scRect.anchorMin = new Vector2(0.5f, 0.5f);
            scRect.anchorMax = new Vector2(0.5f, 0.5f);
            scRect.sizeDelta = new Vector2(800f, 500f);
            scRect.localScale = Vector3.one;
            var scVlg = sumCard.AddComponent<VerticalLayoutGroup>();
            scVlg.padding = new RectOffset(28, 28, 24, 24);
            scVlg.spacing = 14f;
            scVlg.childControlHeight = true;
            scVlg.childControlWidth = true;
            scVlg.childForceExpandHeight = false;

            var sTitle = CreateTmp(sumCard.transform, "KÜL GECESİ SONA ERDİ", 22, ObsidianTheme.AccentGold, FontStyles.Bold, TextAlignmentOptions.Center, crispFont);
            var sEpilogue = CreateTmp(sumCard.transform, "", 15, ObsidianTheme.TextPrimary, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            var sStats = CreateTmp(sumCard.transform, "", 14, ObsidianTheme.TextMuted, FontStyles.Normal, TextAlignmentOptions.TopLeft, crispFont);
            var (replayBtn, _) = CreateButton(sumCard.transform, "Tekrar Oyna", ObsidianTheme.BgElevated, ObsidianTheme.AccentGold, 220f, 42f, crispFont);

            var summaryUI = modalsHostGo.AddComponent<GoldenSliceSummaryUI>();
            Wire(summaryUI, "summaryRoot", sumRoot);
            Wire(summaryUI, "endingTitleText", sTitle);
            Wire(summaryUI, "epilogueText", sEpilogue);
            Wire(summaryUI, "statsAndAssistsText", sStats);
            Wire(summaryUI, "replayButton", replayBtn);
            sumRoot.SetActive(false);

            // ---- SESSION CONTROLLER ----
            var ctrlGo = new GameObject("GoldenSliceController");
            var ctrl = ctrlGo.AddComponent<GoldenSliceController>();
            Wire(ctrl, "npcPresenter", npcPresenter);
            Wire(ctrl, "juiceController", juiceCtrl);
            Wire(ctrl, "audioManager", audioMgr);
            Wire(ctrl, "clockRadialFill", clkFill);
            Wire(ctrl, "clockValueText", clkText);
            Wire(ctrl, "modeToggleButton", modeBtn);
            Wire(ctrl, "modeToggleLabel", modeLbl);
            Wire(ctrl, "fastRollToggleButton", fastBtn);
            Wire(ctrl, "fastRollToggleLabel", fastLbl);
            Wire(ctrl, "stanceAggressiveBtn", aggBtn);
            Wire(ctrl, "stanceBalancedBtn", balBtn);
            Wire(ctrl, "stanceDefensiveBtn", defBtn);
            Wire(ctrl, "stanceStatusText", stanceStatusText);
            Wire(ctrl, "speakerHeaderText", speakerText);
            Wire(ctrl, "sceneTitleText", titleText);
            Wire(ctrl, "narrativeBodyText", bodyText);
            Wire(ctrl, "statusLogText", statusLogText);
            Wire(ctrl, "choicesContainer", choicesRoot.transform);
            Wire(ctrl, "partyStripUI", partyStripUI);
            Wire(ctrl, "assistWindowUI", assistWindowUI);
            Wire(ctrl, "summaryUI", summaryUI);

            string scenePath = ScenesDir + "/GoldenSlice_KulGecesi.unity";
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Zindan] Golden Slice scene built & saved ({saved}) with crisp Turkish TMP font, soft glow particles, and 5 art layers at {scenePath}!");
        }

        // ======================== PERSISTED TURKISH TMP FONT ========================

        private static TMP_FontAsset ResolveOrCreateCrispTmpFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TurkishFontAssetPath);
            if (existing != null && existing.material != null)
            {
                return existing;
            }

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
            GameObject go,
            Material particleMat,
            Color startColor,
            float sizeMin, float sizeMax,
            float lifeMin, float lifeMax,
            float rateOverTime,
            Vector3 boxScale,
            Vector2 velXRange,
            Vector2 velYRange,
            int sortingOrder)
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

            // Strict same-mode (TwoConstants) across ALL THREE axes to prevent "Particle Velocity curves must all be in the same mode"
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
                if (tex != null && (tex.width > 2048 || tex.height > 2048))
                    maxDim = 4096;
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
            if (ppc != null)
            {
                Object.DestroyImmediate(ppc);
            }
        }

        private static void CleanupStaleLowResPlaceholders()
        {
            string oldDir = "Assets/_Project/Art/Placeholders";
            if (AssetDatabase.IsValidFolder(oldDir))
            {
                AssetDatabase.DeleteAsset(oldDir);
            }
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

        private static Sprite GenerateCrispRadialRingSprite(string path)
        {
            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x / (float)(sz - 1)) * 2f - 1f;
                    float dy = (y / (float)(sz - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerA = Mathf.Clamp01((0.95f - r) * 35f);
                    float innerA = Mathf.Clamp01((r - 0.62f) * 35f);
                    float a = Mathf.Min(outerA, innerA);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return SaveUiHelperSprite(tex, path, 100f);
        }

        private static Sprite GenerateSolidSprite(string path, Color color)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var px = new Color[256];
            for (int i = 0; i < px.Length; i++) px[i] = color;
            tex.SetPixels(px);
            tex.Apply();
            return SaveUiHelperSprite(tex, path, 16f);
        }

        private static Sprite SaveUiHelperSprite(Texture2D tex, string assetPath, float ppu)
        {
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = ppu;
                imp.alphaIsTransparency = true;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        // ======================== LAYER SCALING & UI HELPERS ========================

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

        private static GameObject CreatePanel(Transform parent, string name, Color bg, Color? border = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.localScale = Vector3.one;
            var img = go.AddComponent<Image>();
            img.color = bg;
            if (border.HasValue)
            {
                var o = go.AddComponent<Outline>();
                o.effectDistance = new Vector2(1.4f, -1.4f);
                o.effectColor = border.Value;
            }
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
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            return go;
        }

        private static (Button, TextMeshProUGUI) CreateButton(
            Transform parent, string label, Color bg, Color border, float width, float height, TMP_FontAsset font)
        {
            var go = CreatePanel(parent, "Btn_" + label, bg, border);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minHeight = height;
            var btn = go.AddComponent<Button>();
            var txt = CreateTmp(go.transform, label, 13, ObsidianTheme.TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center, font);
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
            if (font != null && font.material != null)
            {
                t.font = font;
            }
            else
            {
                ObsidianTheme.ApplyCrispFont(t);
            }
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.text = content;
            t.raycastTarget = false;
            return t;
        }

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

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
            if (p != null)
            {
                p.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void WireFloat(Object target, string fieldName, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(fieldName);
            if (p != null)
            {
                p.floatValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void WireVector3(Object target, string fieldName, Vector3 value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(fieldName);
            if (p != null)
            {
                p.vector3Value = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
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
