# Bento Master — 2D Japanese Bento Packing Puzzle (Unity 6)

A cozy 2D Japanese bento box packing puzzle game for Android built with **Unity 6 (`6000.6.4f1`)** and **C# (URP 2D)**.

- **Gameplay Demo Video:** https://youtube.com/shorts/uDMM0SZkXUE
- **Portfolio Showcase:** https://tungvu373.github.io/#bento-master

## Features
- **35 Handcrafted Puzzle Levels (5 Chapters):** Grid-based polyomino packing with drag-and-drop, 90° rotation, 1–3 star rating evaluation, undo/redo, and smart hint assistance.
- **My Bento Studio:** Interactive customization space on the Home screen where players unlock and arrange 20 kawaii food & garnish stickers across 6 themed wooden/ceramic bento boxes.
- **Mobile Monetization SDKs:**
  - **Google Mobile Ads (`com.google.ads.mobile` v11.7.0) + UMP Consent:** Abstracted behind `IAdsService` (`MockAdsService` in Editor; `AdMobAdsService` on Android), including Rewarded Ads, player-friendly Interstitial frequency capping (`AdPolicyController`), audio muting during ads, and reconnect preloading.
  - **Unity IAP (`com.unity.purchasing` v5.1.2):** Google Play Billing `StoreController` behind `IIapService` with idempotent reward granting and Restore Purchases support.
- **Encrypted Local Persistence:** Atomic local JSON save/load with backup recovery and integrity verification.
- **Mobile Performance & Android Packaging:** SpriteAtlas batching, ASTC texture compression, Safe Area portrait UI, PrimeTween animations, custom `LauncherManifest.xml` (removing unused `FOREGROUND_SERVICE` and setting `allowBackup="false"`), and 64 automated NUnit tests (EditMode + PlayMode).

## Tech Stack
- **Engine:** Unity `6000.6.4f1` (URP 2D)
- **Language & Async:** C#, UniTask
- **UI & Animation:** Unity uGUI, PrimeTween, Safe Area Layout
- **SDKs:** Google Mobile Ads v11.7.0 (UMP Consent), Unity IAP v5.1.2
- **Testing:** Unity Test Framework (NUnit — 59 EditMode + 5 PlayMode tests)

## Project Structure
```text
Assets/
├── Bento/
│   ├── Content/       # Levels (35 JSON), Configs, Art, Audio, Prefabs, Fonts
│   ├── Core/          # Pure C# bitboard grid math, polyomino shapes & GameSession
│   ├── Editor/        # Level studio, batch generator, SpriteAtlas prebuild, APK builder
│   ├── Generation/    # Deterministic partition puzzle generator
│   ├── Persistence/   # Atomic encrypted save repository & schema migrations (v1 -> v5)
│   ├── Runtime/       # Bootstrap, Gameplay, UI, Rendering, Monetization (AdMob/IAP), Audio/VFX
│   ├── Scenes/        # Boot.unity, Menu.unity, Gameplay.unity
│   ├── Solver/        # Exact-cover / backtracking puzzle solvers & hint service
│   └── Tests/         # EditMode & PlayMode automated tests
└── Plugins/Android/   # LauncherManifest.xml & Gradle templates
```

## Opening & Running Locally
1. Install **Unity `6000.6.4f1`** with **Android Build Support** (OpenJDK, Android SDK & NDK).
2. Clone the repository with **Git LFS** enabled (`git lfs pull`).
3. Open the project in Unity Hub and load `Assets/Bento/Scenes/Boot.unity`.
4. Note: `AdUnitConfig.asset` and `GoogleMobileAdsSettings.asset` use official Google AdMob test IDs by default, and Android custom keystore signing is left unbound so you can configure your own keystore in *Project Settings → Player → Android → Publishing Settings*.
