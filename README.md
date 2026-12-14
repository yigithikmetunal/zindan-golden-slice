# ZİNDAN — Kül Gecesi: Altın Kadeh Hanı (Golden Slice)

**ZİNDAN** FRP oyununun Unity 2D (URP) için sıfırdan tasarlanmış, harici sanat veya ses dosyası beklemeden tek tıkla kurulup oynanabilen **15 dakikalık Altın Sahnesi (Vertical Slice)**.

- **Modlar:** Tek Kişilik (**Solo**) ve 4 Arkadaş Aynı Ekran (**Hotseat**).
- **Mimari:** Gelecekteki Online Co-op güncellemesine hazır, tüm oyuncu hamlelerini JSON-serileştirilebilir `IGameCommand` nesneleri üzerinden yürüten saf C# çekirdek (`Zindan.Core`, `noEngineReferences: true`).
- **4 Perdelik Gerilim:** Perde 1 (*İlk İpucu — Spotlight*), Perde 2 (*Yüzbaşı Alaric — 4 Kişilik Grup Oylaması & 2–2 Eşitlik İrade Çatışması*), Perde 3 (*Kırılma Anı — Büyü-Avcısı Zar Kilidi/Zehri & 4 Saniyelik Canlı Assist Penceresi*), Perde 4 (*3 Farklı Son & Mini Kronik*).
- **2.5D Yaşayan Ortam & Game Juice:** 3 katmanlı parallax Altın Kadeh Hanı, 2D URP şömine/fırtına ışıkları, Soren & Alaric yüz yüze sunumu, kritik zoom-in, Assist altın ışık çizgisi, `0.15s` Kalıcı İz hitstop ve `AudioClip.Create` tabanlı prosedürel ses motoru.

## Klasör Yapısı

```text
zindan-golden-slice/
├── Assets/
│   ├── _Project/
│   │   ├── Data/
│   │   │   └── story_golden_slice.json
│   │   ├── Editor/
│   │   │   ├── Zindan.Editor.asmdef
│   │   │   └── GoldenSliceSceneBuilder.cs       # Tools/Zindan/Build Golden Slice Scene
│   │   └── Scripts/
│   │       ├── Core/                            # Saf C# + Newtonsoft.Json (noEngineReferences: true)
│   │       │   ├── Zindan.Core.asmdef
│   │       │   ├── IRandomProvider.cs
│   │       │   ├── PartyModels.cs
│   │       │   ├── D20Engine.cs
│   │       │   ├── ForesightPool.cs
│   │       │   ├── ClockManager.cs
│   │       │   ├── ScarManager.cs
│   │       │   ├── PartyVotingSystem.cs
│   │       │   ├── GameCommands.cs
│   │       │   └── CommandProcessor.cs
│   │       ├── Stage/                           # 2.5D Parallax, 2D URP Işık, NPC & Game Juice
│   │       │   ├── Zindan.Stage.asmdef
│   │       │   ├── ParallaxStageController.cs
│   │       │   ├── FlickerLight2D.cs
│   │       │   ├── NpcStagePresenter.cs
│   │       │   └── GameJuiceController.cs
│   │       ├── Audio/                           # AudioMixer + Prosedürel Ses Fabrikası
│   │       │   ├── Zindan.Audio.asmdef
│   │       │   ├── ProceduralSfxFactory.cs
│   │       │   └── GoldenSliceAudioManager.cs
│   │       └── UI/                              # Obsidyen & Kızıl Komuta Masası
│   │           ├── Zindan.UI.asmdef
│   │           ├── ObsidianTheme.cs
│   │           ├── PartyStripUI.cs
│   │           ├── AssistWindowUI.cs
│   │           ├── GoldenSliceSummaryUI.cs
│   │           └── GoldenSliceController.cs
│   └── Tests/
│       └── EditMode/
│           ├── Zindan.Tests.asmdef
│           └── GoldenSliceTests.cs              # 24 deterministik NUnit EditMode testi
├── Packages/
│   └── manifest.json
├── .gitignore
└── README.md
```

## Çalıştırma (3 Adım)

1. Unity 6 / Unity 2D (URP) ile projeyi açın (veya `Assets/_Project/` + `Assets/Tests/` klasörlerini mevcut 2D URP projenize aktarın).
2. Üst menüden **`Tools → Zindan → Build Golden Slice Scene`** komutuna tıklayın (`Assets/_Project/Scenes/GoldenSlice_KulGecesi.unity` otomatik oluşturulur).
3. **Play** tuşuna basın: sol üstten **Solo / Hotseat** ve **Hızlı Zar** modlarını değiştirebilir, `Window → General → Test Runner → EditMode → Run All` ile 24/24 NUnit testini doğrulayabilirsiniz.
