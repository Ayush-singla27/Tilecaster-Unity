# Tilecaster: Mahjong Solitaire

Portrait Mahjong Solitaire for Android with four abilities (Bomb, Seeker, Wild, Sweep), 160 handcrafted levels in chapters, star targets, and rewarded ads only (Unity LevelPlay, non-personalized).

- Engine: Unity 6000.4.1f1, IL2CPP, ARM64, target API 36, min API 25
- Package: `com.bizarrestudio.tilecaster`
- Ads: Unity LevelPlay 9.6 with ironSource Ads and Unity Ads (rewarded only)

## Layout

- `Assets/Scripts/Core` – rules, level data (`Levels.cs`, generated), bot, validator and tests
- `Assets/Scripts/Game` – game controller, ads, progress
- `Assets/Scripts/UI`, `Assets/Scripts/View` – menus, HUD and tile views
- `ArtSource/levels` – level generator (`python3 genlevels.py final` writes `Levels.cs`)
- `ArtSource/render.py` – generates the art and icons

## Never commit

The upload keystore, its passwords, and any API secret. `.gitignore` blocks the usual key files.
