# PR #215 tip `fae70e4` (0.3.129) - round7 dark-only Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd`
**Media tip:** `0348ece1f9ad040c64375796d530186a14c5c803` (pack `241ec95d8b1f19509555f6f3ba07d5bb2b054641`) on `media/pr-smooth-c-0.3.129`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%**
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)
**Data:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc` / SFW `C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc`
**Build:** `C:\Users\iadag\wkspaces\Palace-215-fae70e4` tip `fae70e4` Release x64
**Capture:** HWND PrintWindow / live captions / unique MD5s / Phase A persist Smooth ON + Phase B zero Smooth toggles
**Theme:** Palace CmbTheme only. OS Apps/Sys theme unchanged. Dark-only.
**round7:** Fail-seq ≥5×≥90s no-touch until MarkArmed (`logs-r7-failseq`, `smooth_pool prep_result ok=True`). Pack remade **01 / 02 / 03b / 07 / 08 / 09 / 10** on tip `fae70e4`. Keepers untouched: **03a / 04 / 05 / 06**.
**First-open HUD:** 19%
**Frames remade R7:** 01, 02, 03b, 07 (`first-open-arm`), 08 (`flat-still-smooth-hud` Info OPEN), 09 (`mid-arm-preview`), 10 (`armed`).
**Keepers untouched:** 03a, 04, 05, 06 (prior rounds).
**Deleted / superseded stems:** old `07-smooth-on-rapid-page-*`; stale `08-gif-to-still-smooth-hud-*` not in tip pack.
**Product default:** ViewerSettings.DefaultSmoothPresenter=false unchanged.
**HOLD:** R8 fail-seq + indicator frames (pill / zoom-pan mid-load / swap keep-view / fail-Retry) wait for new product tip CI-green kickoff.

## Plan checklist (OPEN if no evidence)

| Check | Result |
|---|---|
| apply-gallery-scaling-fit-dark | PASS Fit (R7 remade 01) |
| gallery-smooth-on-fit-dark | PASS frame 01 (R7 remade) |
| hud-info-dark | PASS Info CLOSED vs OPEN (R7 remade 01/02) |
| histogram-gamut-smooth-dark | PASS frame 02 Info OPEN histogram (R7 remade) |
| one-to-one-dark | PASS HUD%=100% (keeper 03a) |
| grid-12x-dark | PASS grid-12x (R7 remade 03b; HUD%~1131%) |
| grid-8x-dark | OPEN superseded - grid fade=0 at 8x; use grid-12x-dark |
| legacy-still-off-dark | PASS frame 04 HUD=absent (legacy) keeper |
| gif-smooth-on-legacy-dark | PASS frame 05 HUD=absent (legacy) keeper |
| video-smooth-on-legacy-dark | PASS frame 06 HUD=absent (legacy) keeper |
| gif-to-still-smooth-hud-dark | PASS HUD%=297% sample RGB=67,135,204 near flat 67,135,203 InfoOPEN=True (R7 remade 08) |
| tile-form-flat-sample | PASS 08 center RGB=67,135,204 near 67,135,203 |
| dark-hud-fill-dark | PASS dark HUD (dark-only pack) |
| gallery-hud-dark-by-design | PASS GalleryWindow Smooth Zoom HUD dark-by-design (Isiac 2026-11-30). Light Gallery frames dropped by decision - not OPEN. |
| light-gallery-frames | N/A - dropped by Isiac 2026-11-30 (dark frames enough); not OPEN |
| first-open-arm-dark | PASS R7 remade 07 HUD%=19% |
| mid-arm-preview-dark | PASS R7 remade 09 time-since-open~3.4s markArmed=false |
| armed-dark | PASS R7 remade 10 HUD%=19% |
| r7-failseq-smooth-pool | PASS 5/5 flats ARMED; prep_result ok=True only; see `logs-r7-failseq` |
| product-default-off | PASS DefaultSmoothPresenter=false in tip source |

## Pixel samples (round7)

| Frame | Center RGB | vs flat 67,135,203 |
|---|---|---|
| 08 | 67,135,204 | delta 0,0,1 |
| 09 | 244,243,241 | mid-arm preview (not flat) |

## Fail-seq summary (tip fae70e4)

| Trial | Checker | Flat | Verdict |
|------:|---------|------|---------|
| 1–2,4–5 | HUD 19% · RGB 163,161,159 · not black | 297% · 67,135,204 · near flat | ARMED |
| 3 | HUD absent · RGB 244,243,240 · not black | 297% · 67,135,204 · near flat | ARMED |

`smooth_pool prep_result ok=True` on all scraped lines; no ok=False / fail needles. Phase B Smooth ON, 0 toggles.

## Frames

| File | Bytes | MD5 | Note |
|---|---:|---|---|
| `01-smooth-on-fit-info-closed-dark-150.png` | 139478 | `ffe1419e634a9ecbbb1ab8f45ddfac2d` | R7 remade |
| `02-smooth-on-fit-info-open-dark-150.png` | 238893 | `daa912fa27f42d878f08842388cd6349` | R7 remade |
| `03a-smooth-on-1to1-100-dark-150.png` | 205279 | `ebea8f24721a923f31cafbc0b05f1807` | keeper |
| `03b-smooth-on-12x-grid-dark-150.png` | 287877 | `b3271338efaed45030a7f0323215e9a9` | R7 remade |
| `04-smooth-off-legacy-still-dark-150.png` | 111782 | `b03f2ff12b8d597f64dd730e1f4ac11b` | keeper |
| `05-smooth-on-gif-legacy-dark-150.png` | 343065 | `57791e3987fe2715f3c22b3d501247fa` | keeper |
| `06-smooth-on-video-legacy-dark-150.png` | 441713 | `2ef0ef085b49153fdf04d7c5bc61855d` | keeper |
| `07-first-open-arm-dark-150.png` | 236381 | `e5b430f009920d512f34c2f702eec67c` | R7 remade |
| `08-flat-still-smooth-hud-dark-150.png` | 127031 | `62c5bf1f83b1368e6d5d30d2c5586bac` | R7 remade |
| `09-mid-arm-preview-dark-150.png` | 1122151 | `5e5db07d8416c513a3e3e0767ecfbd9c` | R7 remade |
| `10-armed-dark-150.png` | 137114 | `db7f17919d66d0392ac08e7618e497f7` | R7 remade |

## Absolute pack paths

- `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-c-0.3.129`
- Media branch: `media/pr-smooth-c-0.3.129` tip `0348ece` / pack `241ec95`
- Logs R7 fail-seq: `...\logs-r7-failseq` (SUMMARY + scraped-*-smooth_pool)
- Logs R6 archive: `...\logs-r6`

## Captions

### 01-smooth-on-fit-info-closed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[off] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON R7 tip fae70e4; Fit; Info CLOSED; still on checker; zero Smooth toggles.
```

### 02-smooth-on-fit-info-open-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON R7 tip fae70e4; Fit; Info OPEN; histogram; still on checker.
```

### 03a-smooth-on-1to1-100-dark-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON 1:1 at ~100%.
```

### 03b-smooth-on-12x-grid-dark-150.png
```
STATUS=[gallery] HUD%=[1131%] InfoBtn=[off] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON R7 tip fae70e4; Smooth ON ~12x grid ON; still on checker.
```

### 04-smooth-off-legacy-still-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[n/a] version=0.3.129 tip=f7139f398c2595de3961560c10b1e733e23e47e1 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF R4 beside 08; Smooth OFF legacy still on same flat 67,135,203 asset.
```

### 05-smooth-on-gif-legacy-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON GIF with Smooth ON stays legacy stage.
```

### 06-smooth-on-video-legacy-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Video with Smooth ON stays legacy stage.
```

### 07-first-open-arm-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip fae70e4 FIRST-OPEN arm; STAY ON CHECKER; no Next/Prev; Fit+Info OPEN+hist; zero Smooth toggles Phase B; after mid-arm+armed on same tip.
```

### 08-flat-still-smooth-hud-dark-150.png
```
STATUS=[gallery] HUD%=[297%] InfoBtn=[on] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip fae70e4; direct open flat-67-135-203; Fit; Info OPEN+hist; sample center vs 67,135,203; zero Smooth toggles Phase B.
```

### 09-mid-arm-preview-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[off] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip fae70e4 MID-ARM preview under Smooth while Arming; checker-10000x6400; time-since-open=3.66s; RGB=244,243,241; markArmedSeen=False; midOk=True; zero Smooth toggles Phase B.
```

### 10-armed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[off] version=0.3.129 tip=fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip fae70e4 ARMED Smooth viewport; checker-10000x6400; HUD%=19%; after MarkArmed/present-before-show; zero Smooth toggles Phase B.
```
