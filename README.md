# ZİNDAN — Kül Gecesi (5 Bölümlük Sefer)

**ZİNDAN**, Unity 6 (2D URP) üzerinde geliştirilmiş; **1–5 kişilik Karakter Yaratma ve Parti Kurma (`PartySetup`)** ekranıyla başlayan, **Solo (1–5)** veya aynı ekran **Hotseat (2–5)** oynanabilen, dallanan **5 bölümlük** karanlık fantezi FRP oyunudur.

## Öne Çıkan Özellikler

- **1–5 Kişilik Parti Kurma & 6 Sınıf (`PartySetup`):** Savaşçı, Büyücü, Gözcü/Okçu, Simyacı, **Ozan** (`SootheClock` & ikna bonusu) ve **Gölge Hırsızı** (`7 - değer` ters çevirme & `SplitDie`). Solo `3×d6` Öngörü + `+6 HP` ve `0.65x` Boss ölçekleme; 5 kişilik partide `1.20x` ölçekleme ve zar başına `1` dış Assist limiti. Dinamik rol eşleyici sayesinde Kael/Mira/Doran/Vex olmadan da tüm 5 bölüm oynanabilir.

- **5 Bölümlük Dallanan Sefer:** *Altın Kadeh Hanı → Fısıldayan Orman → Demirçekiç Madenleri → Zümrüt Yeraltı Şehri → Kızıl Zindan*. Bölüm 1'de Soren'in kaderine verilen karar (*Kirli Pazarlık* vs kurtarma), Bölüm 2'nin başlangıcını ve Bölüm 5'teki son yüzleşmeyi doğrudan değiştirir.
- **Küresel Dünya Saati (`Ejderha'nın Uyanışı [0/8]`):** Bölgesel Tehdit Saati taşmaları ve kritik kararlarla ilerleyen kıyamet saati; `2/8` Kül Yağmuru, `4/8` ek kilit/zehir baskısı, `6/8` kızıl gökyüzü ve kapalı güvenli kaçış seçenekleri, `8/8` zorunlu **Kül Çağı** finali.
- **Bölümler Arası Kamp Molası:** Her bölüm arasında 5 duraklı rota haritası, toplanan kanıt/müttefik rozetleri, önceki bölüm sonucuna duyarlı 4 karakter sohbeti (banter) ve maksimum 2 kamp aksiyonu hakkı (*Yaraları Sar*, *Onar & Kilit Aç*, *İpuçlarını Birleştir*, *Nöbet ve Hazırlık*).
- **Çok Turlu Boss Karşılaşmaları:**
  - **Hain Sör Cassian** (Bölüm 4, 2–3 turluk köprü düellosu — açılış taktiği ve *Ejderha Çeliği* etkileşimiyle).
  - **Külkanat Vaelgor** (Bölüm 5, 3 fazlı büyük final — *Sıradaki Niyet* telegraphing, `≥2` ihanet kanıtıyla açılan *Sessiz Mühür* ve *Kırık Tacın Hesabı* alternatif finalleri, Faz 3 Kael fedakârlık hamlesi).
- **Klasik d20 + Öngörü Havuzu + 4 Kahraman İz Sinerjileri:**
  - 3 turda bir yenilenen `2×d6` Öngörü Zarları, **Kilitli / Zehirli** karşı hamleler, kritik zarlarda **4 saniyelik canlı Assist penceresi**.
  - **Kael** (*Derin Yanık*), **Mira** (*Rün Yankısı*), **Doran** (*Paranoya*) ve **Vex** (*Asit İzi*) imza Kalıcı İz sinerjileri.
- **Online-Hazır Saf C# Çekirdek:** Tüm oyun mantığı `Zindan.Core` (`noEngineReferences: true`) altında `IGameCommand` ve `CommandProcessor` ile JSON-serileştirilebilir şekilde çalışır.
- **2.5D Yaşayan Sahne ve Prosedürel Ses:** 3 katmanlı parallax ortamlar, 2D URP dinamik ışıklar, bölge geçişleri, saldırı hissi paketleri ve `AudioClip.Create` tabanlı prosedürel ortam/savaş sesleri.

## Klasör Yapısı

```text
zindan-golden-slice/
├── Assets/
│   ├── _Project/
│   │   ├── Art/
│   │   │   ├── Environments/            # Tavern, Forest, Mines, Undercity, Dungeon 2.5D katmanları
│   │   │   ├── Portraits/               # Soren, Alaric, Vaelen, Brokk, Cassian, Vaelgor ve Heroes/ (12 portre)
│   │   │   └── UI/                      # Parşömen, balmumu mühür, kemik zar ve 6 sınıf arması
│   │   ├── Data/
│   │   │   ├── story_golden_slice.json          # Bölüm 1–4 temel senaryo verisi
│   │   │   └── story_chapter5_kizil_zindan.json # Soren'siz dal, Bölüm 5 ve 4 büyük final
│   │   ├── Editor/
│   │   │   ├── PartySetupSceneBuilder.cs        # Tools/Zindan/Build Full Campaign Flow
│   │   │   ├── GoldenSliceSceneBuilder.cs       # Tools/Zindan/Build Golden Slice Scene
│   │   │   ├── GoldenSliceStandaloneBuilder.cs  # Tools/Zindan/Build Windows EXE Package
│   │   │   ├── ForestArtGenerator.cs
│   │   │   ├── MinesArtGenerator.cs
│   │   │   ├── UndercityArtGenerator.cs
│   │   │   └── CrimsonDungeonArtGenerator.cs
│   │   ├── Scenes/
│   │   │   ├── PartySetup.unity                 # [0] 1–5 Kişilik Parti Kurma Girişi
│   │   │   └── GoldenSlice_KulGecesi.unity      # [1] 5 Bölümlük Sefer Sahnesi
│   │   └── Scripts/
│   │       ├── Core/                    # Saf C# + Newtonsoft.Json (noEngineReferences: true)
│   │       │   ├── CampaignConsequenceEngine.cs
│   │       │   ├── CampInterludeSystem.cs
│   │       │   ├── CommandProcessor.cs
│   │       │   ├── D20Engine.cs
│   │       │   ├── ForesightPool.cs
│   │       │   ├── ClockManager.cs
│   │       │   ├── ScarManager.cs
│   │       │   ├── PartyVotingSystem.cs
│   │       │   ├── PartyModels.cs
│   │       │   ├── GameCommands.cs
│   │       │   ├── Combat/
│   │       │   │   ├── BossEncounterEngine.cs
│   │       │   │   └── DifficultyScaler.cs
│   │       │   └── Commands/
│   │       │       └── CampaignCommands.cs
│   │       ├── Stage/                   # 2.5D Parallax, 2D URP Işık, NPC ve Game Juice
│   │       ├── Audio/                   # AudioMixer + Prosedürel Ses Fabrikası
│   │       └── UI/                      # Grimoire Arayüz, Boss HUD, Kamp Molası, Sefer Kroniği
│   └── Tests/
│       └── EditMode/
│           ├── GoldenSliceTests.cs      # 42 deterministik temel mekanik ve B1–B4 testi
│           ├── CampaignUpgradeTests.cs  # 31 deterministik B5, Kamp ve Boss testi
│           └── PartyCreationTests.cs    # 24 deterministik 6 sınıf, 1–5 parti ve rol testi
├── Packages/
│   └── manifest.json
├── ProjectSettings/
├── .gitignore
└── README.md
```

## Çalıştırma ve Paketleme

1. Projeyi **Unity 6 (`6000.6.4f1`, 2D URP)** ile açın.
2. Üst menüden **`Tools → Zindan → Build Full Campaign Flow (Setup + Chapters)`** komutunu çalıştırıp `PartySetup.unity` sahnesinden **Play** tuşuna basın.
3. Testleri çalıştırmak için: `Window → General → Test Runner → EditMode → Run All` (**97 / 97 PASS**).
4. Unity yüklü olmayan bilgisayarlarda paylaşılabilir Windows sürümü üretmek için: **`Tools → Zindan → Build Windows EXE Package`**.
