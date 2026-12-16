# Theme Format & Component Composition Guide (`v1.0.0`)

This guide documents the declarative `ThemeManifest` specification implemented in `Core.Contracts/Models/ThemeManifest.cs`, validated by `ThemeEngineService` and `LocalMarketplaceService`, and composed by `ThemeComponentComposer`. For the concise reference schema snippet, see also [THEME_SCHEMA_V1.md](THEME_SCHEMA_V1.md).

---

## 1. Declarative Guarantees

1. Themes are pure `System.Text.Json` DTOs stored in SQLite (`workspace.db` -> `themes` table) and local marketplace JSON (`%LocalAppData%\WinPersonalizationPlaceholder\marketplace\imported-packages.json`).
2. Theme packages never contain executable code, scripts, or reflection type names (`$type`, `assembly`, `script`, `command`, `eval`, etc. are rejected on import).
3. Built-in starter themes (`obsidian-linear`, `nordic-slate`, `studio-nocturne`, `daylight-paper`) are marked `isBuiltIn: true` and protected from deletion (`DELETE FROM themes WHERE id = $id AND is_built_in = 0`).

---

## 2. Schema Sections & Validation Constraints

| Section | Fields | Validation & Range Rules |
|---|---|---|
| **Root** | `schemaVersion`, `id`, `name`, `description`, `author`, `version`, `category`, `isBuiltIn`, `preferredMode` | `schemaVersion` must start with `1.`; `name` required (`<= 80` chars); `id` matches `^[a-zA-Z0-9._-]{2,64}$`; `version` follows SemVer; `preferredMode` is `Dark` or `Light`. |
| **`colors`** | `primary`, `secondary`, `accent`, `background`, `surface`, `text` | Every field must match `#RGB`, `#RRGGBB`, or `#AARRGGBB`. |
| **`windowAppearance`** | `cornerRadius` (`0–24`), `borderThickness`, `borderColor`, `backdropStyle` (`Mica`, `MicaAlt`, `Acrylic`, `Solid`), `transparency` (`windowOpacity` `0.2–1.0`, `taskbarOpacity`, `blurIntensity`), `shadows` (`enabled`, `elevation`, `opacity`) | `borderColor` must be a valid hex color; `cornerRadius` in `[0, 24]`; `windowOpacity` in `[0.2, 1.0]`. |
| **`typography`** | `fontFamily`, `monoFontFamily`, `baseFontSize` (`10–24`), `headingScale` | `baseFontSize` in `[10, 24]`. Applies to app shell and widgets (`Simulated` for third-party Windows apps). |
| **`wallpaper`** | `kind` (`Gradient`, `Solid`, `StaticImage`, `AnimatedShader`, `Video`), `primaryColor`, `secondaryColor`, `accentGlowColor`, `fitMode`, `assetPath` | `primaryColor` & `secondaryColor` must be valid hex; `assetPath` cannot contain `..` or script schemes, and when provided with an extension must use `.png`, `.jpg`, `.jpeg`, `.webp`, `.bmp`, `.mp4`, or `.webm`. |
| **`iconPack` / `cursorPack`** | `packId`, `name`, `styleHint` | Declarative pack metadata. |
| **`widgets`** | `presetName`, `showClockWidget`, `showSystemWidget`, `opacity`, `cornerRadius` | Controls preview and paired widget styling. |
| **`animations`** | `speedProfile` (`Snappy`, `Balanced`, `Relaxed`, `Reduced`), `reduceMotion` | Honored alongside accessibility settings. |
| **`compatibility`** | `minAppVersion`, `minWindowsBuild` | Default `minAppVersion`: `"0.1.0"`, `minWindowsBuild`: `19041`. |

---

## 3. Component Interoperability (`ThemeComponentComposer`)

Themes can be mixed independently using `ThemeComponentFlags`:

- `Colors` (also updates `PreferredMode`)
- `Typography`
- `WindowAppearance`
- `Wallpaper`
- `Icons`
- `Cursors`
- `Widgets`
- `Animations`

`ThemeComponentComposer.EvaluateDependencies(candidate)` computes relative luminance on `Colors.Surface` and `Colors.Text` to warn when foreground and background share light/dark polarity, and warns when low `WindowOpacity` (`< 0.65`) is paired with `BackdropStyle.Solid`.

---

## 4. Importing into Local Marketplace

1. Open **Marketplace** in the app shell (or call `LocalMarketplaceService.ImportLocalThemeJsonAsync(json)`).
2. Paste a `v1.0.0` `ThemeManifest` JSON payload (`<= 128 KB`).
3. Click **Validate & Import**. Valid manifests are saved with `isBuiltIn = false` into local marketplace storage and SQLite `themes`, making them immediately available in **Marketplace**, **My Themes**, **Theme Studio**, and **Component Composer**.
