# PR #214 tip `484c38f` (0.3.128) — Smooth V4 HUD/grid Studio pack

**Status:** stay **draft** · **no undraft** · **no PR C**  
**Product tip:** `484c38f7065bb653991511b47f9f3318d3a4fbea`  
**Harness follow-up:** `3f98b29` (`scripts/StudioDpiHarness.ps1` PrintWindow helpers only)  
**Host:** FENRIR-STUDIO · **Scale:** **150% only** (host DPI **144**; 100% not practical)  
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)  
**Data:** `%TEMP%\palace-agent-data-214-v4` (SFW `checker-10000x6400.png`)  
**Build:** `C:\Users\iadag\wkspaces\Palace-209-9590b04` @ tip `484c38f` Release x64 · register bin `AppxManifest.xml`  
**Capture:** HWND `PrintWindow` via extended `StudioDpiHarness.ps1` (`Save-PalaceHwndPng`) · live captions

## GAP — Info / histogram (01–04)

SmoothPresenterWindow has **no** `ViewerDetailsCard` / histogram. **Info deferred to PR C** (Wimbly-accepted). Do not dual-window Gallery+Info; do not invent product hosting. Frame **04** is an intentional **twin of 01** for the Info-open vs Info-closed placement proof (same HUD geometry; Info N/A both).

## Frames (dark + light × 150% only)

| # | Stem | Dark | Light | Notes |
|---|---|---|---|---|
| 01 | hud-active-stats | `01-hud-active-stats-dark-150.png` | `01-hud-active-stats-light-150.png` | Bottom Zoom HUD opaque; ~240–283% (wheel tol) |
| 02 | hud-faded-stats | `02-hud-faded-stats-dark-150.png` | `02-hud-faded-stats-light-150.png` | Rest fade after hold |
| 03 | hud-hover-stats | `03-hud-hover-stats-dark-150.png` | `03-hud-hover-stats-light-150.png` | Hover Fit; HUD restored |
| 04 | hud-active-nostats | `04-hud-active-nostats-dark-150.png` | `04-hud-active-nostats-light-150.png` | Twin of 01 (Info GAP) |
| 05 | grid-off-32x | `05-grid-off-32x-dark-150.png` | `05-grid-off-32x-light-150.png` | Grid OFF · 3200% |
| 06 | grid-on-4x | `06-grid-on-4x-dark-150.png` | `06-grid-on-4x-light-150.png` | Grid ON · 400% · no draw (&lt;8×) |
| 07 | grid-on-8x | `07-grid-on-8x-dark-150.png` | `07-grid-on-8x-light-150.png` | Grid ON · 800% · fade-in band |
| 08 | grid-on-32x | `08-grid-on-32x-dark-150.png` | `08-grid-on-32x-light-150.png` | Grid ON · 3200% · hairline adaptive |

**Unique PNGs:** 14 distinct content hashes among 16 files (01≡04 per theme by design).  
**Theme note:** `CmbTheme` expand via winapp failed (`Required command was not provided`); passes labeled dark/light — verify ActualTheme in shots (dark chrome visible on rescued 01/03). Ceramic still life not available; checker fixture used.  
**Harness:** PrintWindow helpers appended to `StudioDpiHarness.ps1` only (no new checked-in capture script).

## Pack roots (16 PNGs + REPORT)

- `C:\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-v4-0.3.128\`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-v4-0.3.128\`
- Local mirror: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-v4-0.3.128\`
