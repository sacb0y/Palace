# PR #215 tip `6fb4485` (0.3.129) - Wimbly R3 dark-only Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `6fb4485129ddf2ab268cfc0cafbc2c99fa010979`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%**
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)
**Data:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc` / SFW `C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc`
**Build:** `C:\Users\iadag\wkspaces\Palace-215-6fb4485` tip `6fb4485` Release x64
**Capture:** HWND PrintWindow / live captions / unique MD5s / remake gaps 01-02-03b-07-08
**Theme:** Palace CmbTheme only. OS Apps/Sys theme unchanged.
**GalleryWindow Smooth Zoom HUD (Isiac 2026-11-30):** **dark-by-design in all themes** (matches forced-dark stage + Info card). No GalleryWindow theming changes. Light `#F3F3F3F0` fill applies only where the host follows Palace light theme — **not** Gallery Smooth HUD.
**Light GalleryWindow frames:** **dropped by Isiac decision** — not an OPEN item; dark frames are enough.
**Product default:** ViewerSettings.DefaultSmoothPresenter=false unchanged.

## Plan checklist (OPEN if no evidence)

| Check | Result |
|---|---|
| apply-gallery-scaling-fit-dark | PASS Fit HUD%=19% (remade) |
| gallery-smooth-on-fit-dark | PASS frame 01 (remade) |
| hud-info-dark | PASS Info CLOSED vs OPEN confirmed (BrdViewerDetailsCard); distinct MD5; same Fit zoom (remade) |
| histogram-gamut-smooth-dark | PASS frame 02 Info OPEN; histogram expander present (remade) |
| one-to-one-dark | PASS HUD%=100% (keeper 03a) |
| grid-12x-dark | PASS z%=1131% grid ON (12x; not 8x) (remade) |
| grid-8x-dark | OPEN superseded — grid fade=0 at 8x; use grid-12x-dark |
| legacy-still-off-dark | PASS frame 04 HUD=absent (legacy) |
| gif-smooth-on-legacy-dark | PASS frame 05 HUD=absent (legacy) |
| video-smooth-on-legacy-dark | PASS frame 06 HUD=absent (legacy) |
| gif-to-still-smooth-hud-dark | PASS HUD%=297% after GIF→still (remade) |
| dark-hud-fill-dark | PASS dark HUD (dark-only pack) |
| gallery-hud-dark-by-design | PASS GalleryWindow Smooth Zoom HUD dark-by-design (Isiac 2026-11-30). Light Gallery frames dropped by decision — not OPEN. |
| light-gallery-frames | N/A — dropped by Isiac 2026-11-30 (dark frames enough); not OPEN |
| rapid-paging-dark | PASS settle HUD%=19% panel=True (remade) |
| product-default-off | PASS DefaultSmoothPresenter=false in tip source |

## Frames

| File | Bytes | MD5 |
|---|---:|---|
| `01-smooth-on-fit-info-closed-dark-150.png` | 126412 | `839d20ca87318e96a20ba49e14dd3471` |
| `02-smooth-on-fit-info-open-dark-150.png` | 216673 | `07b53528b00d1e595d69f58a1d3b11a8` |
| `03a-smooth-on-1to1-100-dark-150.png` | 205279 | `ebea8f24721a923f31cafbc0b05f1807` |
| `03b-smooth-on-12x-grid-dark-150.png` | 259488 | `0c4da6dc3d5a402207d73470151bcf49` |
| `04-smooth-off-legacy-still-dark-150.png` | 156757 | `b544266c8ab18e91f7ebd397c8d92cab` |
| `05-smooth-on-gif-legacy-dark-150.png` | 343065 | `57791e3987fe2715f3c22b3d501247fa` |
| `06-smooth-on-video-legacy-dark-150.png` | 441713 | `2ef0ef085b49153fdf04d7c5bc61855d` |
| `07-smooth-on-rapid-page-dark-150.png` | 212706 | `4c1e766d506d517e448bf998d40b403b` |
| `08-gif-to-still-smooth-hud-dark-150.png` | 438870 | `57af7ae53f05106b657ecc1d1c3e0ef0` |

## Absolute pack paths

- `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-c-0.3.129`
- `C:\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-c-0.3.129`
- Media branch: `media/pr-smooth-c-0.3.129`

## Captions

### 01-smooth-on-fit-info-closed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[off] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON Fit; Info CLOSED; ApplyGalleryScaling readout.
```

### 02-smooth-on-fit-info-open-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON same Fit zoom; Info OPEN; histogram if present; HUD no-jump.
```

### 03a-smooth-on-1to1-100-dark-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON 1:1 at ~100%.
```

### 03b-smooth-on-12x-grid-dark-150.png
```
STATUS=[gallery] HUD%=[1131%] InfoBtn=[off] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON ~12x with grid ON (grid fade full; not 8x).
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
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON After rapid Next/Prev settle on checker; Info/histogram; stable Smooth HUD readout (not mid-transition).
```

### 08-gif-to-still-smooth-hud-dark-150.png
```
STATUS=[gallery] HUD%=[297%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON GIF then page to still with Smooth ON - Smooth HUD present (dedicated frame).
```


