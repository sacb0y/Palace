# PR #214 tip `680e73a` (0.3.128) — Smooth V4 HUD/grid Studio RECAPTURE

**Status:** stay **draft** · **no undraft** · **no PR C** · **no merge**  
**Product tip:** `680e73af845aed921e49cb5351065c5461da549f`  
**CI:** green on tip (version-check + build-test)  
**Version:** **0.3.128** (unchanged)  
**Host:** FENRIR-STUDIO · **Scale:** **150%** (host DPI **144**; 100% not available without DPI change — not changed)  
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)  
**Data:** `%TEMP%\palace-agent-data-214-v4` (SFW `checker-10000x6400.png`)  
**Build:** `C:\Users\iadag\wkspaces\Palace-209-9590b04` @ tip `680e73a` Release x64 · register bin `AppxManifest.xml`  
**Capture:** HWND `PrintWindow` via `scripts/StudioDpiHarness.ps1` (`Save-PalaceHwndPng`) · live captions with **0.3.128** + tip SHA  
**Theme:** Palace **CmbTheme / LocalSettings only** (never OS `AppsUseLightTheme`). Smooth honors Settings Theme via tip wire-up `ApplyAppThemeFromSettings`.  
**OS theme:** left at user original `AppsUseLightTheme=0` / `SystemUsesLightTheme=0` throughout (never flipped this pack).

## Fixes vs prior pack

| Issue | Result |
|---|---|
| Real light theme | Light status chrome avgLuma **251** (RGB 251,251,251); dark avgLuma **43**. `ActualTheme=Light` / `Dark` in captions. |
| Light 01 ≠ 02 HUD | pillDiff avgAbsRGB **16.2** (light); **21.6** (dark). Distinct MD5s. |
| 07 8–10× fade band | Captured at **z=9.51 = 951%**; DrawnGridOpacity ≈ **~75%** (saturate((9.51−8)/2)≈0.755); still inside the **8–10× fade band** (wheel discrete steps did not settle at 8.80). |
| 03 Fit tooltip | Hovered `BtnZoomHudFit` (dwell 1400ms); HWND PrintWindow may not composite WinUI tooltip popup — HUD restored at 100% on hover. |
| 04 dropped | No `04-*` files shipped. |
| Scale | **150%** only (DPI 144). |

## Frames shipped (dark + light × 150%) — 14 PNGs

| # | Stem | Dark | Light |
|---|---|---|---|
| 01 | hud-active-stats | `01-hud-active-stats-dark-150.png` | `01-hud-active-stats-light-150.png` |
| 02 | hud-faded-stats | `02-hud-faded-stats-dark-150.png` | `02-hud-faded-stats-light-150.png` |
| 03 | hud-hover-stats | `03-hud-hover-stats-dark-150.png` | `03-hud-hover-stats-light-150.png` |
| 05 | grid-off-32x | `05-grid-off-32x-dark-150.png` | `05-grid-off-32x-light-150.png` |
| 06 | grid-on-4x | `06-grid-on-4x-dark-150.png` | `06-grid-on-4x-light-150.png` |
| 07 | grid-on-8x | `07-grid-on-8x-dark-150.png` | `07-grid-on-8x-light-150.png` |
| 08 | grid-on-32x | `08-grid-on-32x-dark-150.png` | `08-grid-on-32x-light-150.png` |

**Info / histogram:** deferred to PR C (Smooth has no `ViewerDetailsCard`).

## Absolute PNG paths (AgentStores pack)

- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\01-hud-active-stats-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\01-hud-active-stats-light-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\02-hud-faded-stats-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\02-hud-faded-stats-light-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\03-hud-hover-stats-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\03-hud-hover-stats-light-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\05-grid-off-32x-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\05-grid-off-32x-light-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\06-grid-on-4x-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\06-grid-on-4x-light-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\07-grid-on-8x-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\07-grid-on-8x-light-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\08-grid-on-32x-dark-150.png`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\08-grid-on-32x-light-150.png`

## Mirrors

- Local: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-v4-0.3.128\`
- Media branch: `media/pr-smooth-v4-0.3.128` → `media/pr-smooth-v4-0.3.128/`
