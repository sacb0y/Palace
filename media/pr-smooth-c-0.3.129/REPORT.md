# PR #215 tip `6fb4485` (0.3.129) - Wimbly R3 dark-only Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `6fb4485129ddf2ab268cfc0cafbc2c99fa010979`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%**
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)
**Data:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc` / SFW `C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc`
**Build:** `C:\Users\iadag\wkspaces\Palace-215-6fb4485` tip `6fb4485` Release x64
**Capture:** HWND PrintWindow / live captions / unique MD5s
**Theme:** Palace CmbTheme only. **Gallery Smooth HUD:** dark-by-design (all themes; Isiac 2026-11-30). Light Gallery frames omitted. Light #F3F3F3F0 only for hosts that follow Palace light theme. OS Apps=0 Sys=0 unchanged.
**Product default:** ViewerSettings.DefaultSmoothPresenter=false unchanged.

## Plan checklist (OPEN if no evidence)

| Check | Result |
|---|---|
| apply-gallery-scaling-fit-dark | PASS Fit HUD%=19% |
| gallery-smooth-on-fit-dark | PASS frame 01 |
| hud-info-dark | OPEN Info panel UIA absent (HUD band dy vacuous without confirmed Info open) |
| histogram-gamut-smooth-dark | OPEN Info panel ExpDetails* UIA absent; 01/02 MD5 distinct but panel unconfirmed |
| one-to-one-dark | PASS HUD%=100% |
| grid-8x-dark | PASS z%=800 grid ON |
| legacy-still-off-dark | PASS frame 04 HUD=absent (legacy) |
| gif-smooth-on-legacy-dark | PASS frame 05 HUD=absent (legacy) |
| video-smooth-on-legacy-dark | PASS frame 06 HUD=absent (legacy) |
| dark-hud-fill-dark | PASS dark HUD samples=7124 |
| gallery-hud-dark-by-design | PASS GalleryWindow Smooth Zoom HUD dark-by-design (Isiac 2026-11-30); light #F3F3F3F0 only for hosts that follow Palace light theme (not Gallery Smooth HUD) |
| rapid-paging-dark | OPEN frame 07 HUD=unread (capture may be mid-transition) |
| product-default-off | PASS DefaultSmoothPresenter=false in tip source |

## Frames (8 PNGs)

| File | Bytes | MD5 |
|---|---:|---|
| `01-smooth-on-fit-info-closed-dark-150.png` | 225583 | `a53919dd1e8113e93e1f0f573c332e60` |
| `02-smooth-on-fit-info-open-dark-150.png` | 227214 | `773f4f54156ce98373e3236c0ca87b91` |
| `03a-smooth-on-1to1-100-dark-150.png` | 205279 | `ebea8f24721a923f31cafbc0b05f1807` |
| `03b-smooth-on-8x-grid-dark-150.png` | 514277 | `0c77bbd38e62a5e76c9426196ac6b4b1` |
| `04-smooth-off-legacy-still-dark-150.png` | 156757 | `b544266c8ab18e91f7ebd397c8d92cab` |
| `05-smooth-on-gif-legacy-dark-150.png` | 343065 | `57791e3987fe2715f3c22b3d501247fa` |
| `06-smooth-on-video-legacy-dark-150.png` | 441713 | `2ef0ef085b49153fdf04d7c5bc61855d` |
| `07-smooth-on-rapid-page-dark-150.png` | 63821 | `906cea7560e4e8e2e3c0819271d17ce6` |

## Absolute pack paths

- `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-c-0.3.129`
- `C:\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-c-0.3.129`
- Media branch: `media/pr-smooth-c-0.3.129`

## Captions

### 01-smooth-on-fit-info-closed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON Fit; Info CLOSED; ApplyGalleryScaling readout.
```

### 02-smooth-on-fit-info-open-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON same Fit zoom; Info OPEN; histogram/gamut if present; HUD no-jump.
```

### 03a-smooth-on-1to1-100-dark-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON 1:1 at ~100%.
```

### 03b-smooth-on-8x-grid-dark-150.png
```
STATUS=[gallery] HUD%=[800%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON >=8x with grid ON.
```

### 04-smooth-off-legacy-still-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF Smooth OFF legacy still stage.
```

### 05-smooth-on-gif-legacy-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON GIF with Smooth ON stays legacy stage.
```

### 06-smooth-on-video-legacy-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Video with Smooth ON stays legacy stage.
```

### 07-smooth-on-rapid-page-dark-150.png
```
STATUS=[gallery] HUD%=[unread] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Rapid Next/Prev after Smooth still; mid-page cancel path smoke.
```




