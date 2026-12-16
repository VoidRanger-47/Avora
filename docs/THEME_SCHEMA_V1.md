# JSON Theme Format Specification (`v1.0.0`)

Themes are declarative, versioned JSON documents validated strictly on load. Theme packages **never** contain scripts or executable payloads.

## Schema Structure (`ThemeManifest`)

```json
{
  "schemaVersion": "1.0.0",
  "id": "obsidian-linear",
  "name": "Obsidian Linear",
  "description": "Low-glare charcoal desktop theme with crisp cobalt accents and sharp typography.",
  "author": "Built-in Starter",
  "version": "1.0.0",
  "category": "Minimal",
  "isBuiltIn": true,
  "preferredMode": "Dark",
  "colors": {
    "primary": "#1E222B",
    "secondary": "#2A303C",
    "accent": "#5E8BFF",
    "background": "#0F1115",
    "surface": "#181B22",
    "text": "#F4F5F7"
  },
  "windowAppearance": {
    "cornerRadius": 10,
    "borderThickness": 1,
    "borderColor": "#2E3440",
    "backdropStyle": "Mica",
    "transparency": {
      "windowOpacity": 0.92,
      "taskbarOpacity": 0.78,
      "blurIntensity": 0.65
    },
    "shadows": {
      "enabled": true,
      "elevation": 16,
      "opacity": 0.38
    }
  },
  "typography": {
    "fontFamily": "Segoe UI Variable Text",
    "monoFontFamily": "Cascadia Mono",
    "baseFontSize": 14,
    "headingScale": 1.35
  },
  "wallpaper": {
    "kind": "Gradient",
    "primaryColor": "#0D1017",
    "secondaryColor": "#1A2336",
    "accentGlowColor": "#273A63",
    "fitMode": "Fill",
    "assetPath": null
  },
  "iconPack": {
    "packId": "fluent-monoline",
    "name": "Fluent Monoline",
    "styleHint": "Minimal"
  },
  "cursorPack": {
    "packId": "windows-dark-precision",
    "name": "Precision Dark",
    "styleHint": "Dark"
  },
  "widgets": {
    "presetName": "Minimal Status",
    "showClockWidget": true,
    "showSystemWidget": true,
    "opacity": 0.86,
    "cornerRadius": 10
  },
  "animations": {
    "speedProfile": "Balanced",
    "reduceMotion": false
  },
  "compatibility": {
    "minAppVersion": "0.1.0",
    "minWindowsBuild": 19041
  }
}
```

## Versioning & Forward Compatibility Rules
1. `schemaVersion` follows SemVer (`MAJOR.MINOR.PATCH`).
2. Future readers ignore unknown additive properties gracefully while enforcing `MAJOR` compatibility checks.
3. Invalid hex color values or out-of-range numeric sliders (`opacity` outside `[0.2, 1.0]`, `cornerRadius` outside `[0, 24]`) fail validation cleanly with user-visible diagnostic messages rather than crashing the engine.
