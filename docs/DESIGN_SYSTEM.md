# Visual Design System

## 1. Visual Direction

Inspired by **Windows 11 Fluent Design**, **Linear**, **Arc Browser**, and **professional creative tools**, while maintaining a clean native Windows identity.

- **Dark-first, dual-theme native**: Deep neutral charcoal surfaces layered over Windows 11 **Mica**, with crisp light-mode parity.
- **Restraint over decoration**: No heavy neon glows, no multi-stop rainbow gradients, no stacked blur-over-blur glass cards, and no crowded "metric widget spam".
- **Precision hierarchy**: Crisp `1px` hairline borders (`StudioCardBorderBrush`) define surface boundaries more cleanly than heavy drop shadows.
- **Truthful UI**: Every visual capability uses consistent status badges distinguishing **Official API**, **Registry / Shell**, and **Simulated Preview**.

---

## 2. Color Tokens (`Themes/DesignTokens.xaml`)

### Dark Theme (Primary)

| Token Key | Hex / Value | Role |
|---|---|---|
| `StudioSurfacePrimaryBrush` | `#CC18191C` | Primary content cards over Mica |
| `StudioSurfaceElevatedBrush` | `#E6202227` | Nested controls, inspector panels, preview frame |
| `StudioSurfaceSubtleBrush` | `#14FFFFFF` | Subtle hover / secondary pill fill |
| `StudioCardBorderBrush` | `#1AFFFFFF` | 1px card outline |
| `StudioDividerBrush` | `#14FFFFFF` | Horizontal/vertical structural hairlines |
| `StudioTextPrimaryBrush` | `#F4F5F7` | Primary headings and labels |
| `StudioTextSecondaryBrush` | `#A3A8B3` | Descriptions and metadata |
| `StudioTextMutedBrush` | `#707683` | Captions, timestamps, minor hints |
| `StudioAccentBrush` | `#5E8BFF` | Focused interactive actions, active indicators |
| `StudioAccentSubtleBrush` | `#225E8BFF` | Selected state fill |

### Light Theme

| Token Key | Hex / Value | Role |
|---|---|---|
| `StudioSurfacePrimaryBrush` | `#D9FFFFFF` | Primary cards over Mica |
| `StudioSurfaceElevatedBrush` | `#F2F7F8FA` | Elevated inspector / nested surfaces |
| `StudioSurfaceSubtleBrush` | `#0C000000` | Subtle pill fill |
| `StudioCardBorderBrush` | `#14000000` | 1px hairline border |
| `StudioTextPrimaryBrush` | `#14161A` | Primary headings and labels |
| `StudioTextSecondaryBrush` | `#525866` | Descriptions and metadata |
| `StudioTextMutedBrush` | `#7C8494` | Captions and minor hints |
| `StudioAccentBrush` | `#3B6EF5` | Primary accent |

### Semantic Capability Tokens

| Capability Tier | Dark Background / Text | Light Background / Text | Meaning |
|---|---|---|---|
| **Official API** | `#2410B981` / `#6EE7B7` | `#1A10B981` / `#047857` | Backed by official WinRT/Win32/COM API |
| **Registry / Shell** | `#24F59E0B` / `#FCD34D` | `#1AD97706` / `#92400E` | User-scoped `HKCU` + shell broadcast, reversible |
| **Simulated** | `#2464748B` / `#CBD5E1` | `#1A64748B` / `#334155` | Visualized in preview only; requires optional integration |

---

## 3. Typography Scale

Uses Windows 11 native variable UI typography (`Segoe UI Variable` via WinUI `XamlAutoFontFamily`) paired with `Cascadia Mono, Consolas` for technical telemetry, hex values, and JSON inspection.

| Role | Size | Weight | Tracking / Line Height |
|---|---|---|---|
| **Page Title** | `24px` | `SemiBold` | Tight, single-line header |
| **Section Title** | `15px` | `SemiBold` | Group headings and card headers |
| **Body Strong** | `13.5px` | `SemiBold` | Setting titles, list primary labels |
| **Body** | `13.5px` | `Normal` | Descriptions (`StudioTextSecondaryBrush`) |
| **Caption / Meta** | `11.5px` | `Normal` / `Medium` | Status pills, sublabels |
| **Mono Value** | `12px` | `Normal` | Hex colors, OS build numbers, schema versions |

---

## 4. Spacing, Radii, and Layout Grid

- **Base Unit:** `4px` (`4, 8, 12, 16, 20, 24, 32`).
- **Page Content Padding:** `28px` horizontal, `20px` top, `32px` bottom; max readable width `1360px` on ultra-wide monitors.
- **Card Padding:** `18px–20px` internal padding; `16px` gap between adjacent cards.
- **Corner Radii:**
  - Outer containers & preview frame: `10px`
  - Standard surface cards: `8px`
  - Inputs, buttons, pills: `6px`
  - Badges / compact chips: `4px`
- **Title Bar:** `44px` height, transparent surface over Mica, adaptive right inset for system caption controls.
- **Collapsible Sidebar:** `232px` expanded, `48px` compact icon rail, automatic minimal overlay below `780px` width.
