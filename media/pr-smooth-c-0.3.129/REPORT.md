# PR #215 tip `3c0ee3a` (0.3.129) - Preview-arm dark-only Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `3c0ee3a4fbefcbbac176d4c0afa3d8306b1ef55f`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%**
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)
**Data:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc` / SFW `C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc`
**Build:** `C:\Users\iadag\wkspaces\Palace-215-3c0ee3a` tip `3c0ee3a` Release x64
**Capture:** HWND PrintWindow / live captions / unique MD5s / R6 Phase A persist + Phase B zero Smooth toggles
**Theme:** Palace CmbTheme only. OS Apps/Sys theme unchanged. Dark-only.
**preview-arm:** Phase A sets TglSmoothPresenter ON then kill. Phase B relaunch READ Smooth ON. Frame 07 renamed stem `first-open-arm` (FIRST gallery open, STAY ON CHECKER). Frame 08 recaptured with Fit + Info OPEN + histogram. Keepers 01/02/03a/03b/04/05/06 untouched.
**First-open HUD:** 19%
**Frames remade R6:** 07 (`first-open-arm`), 08 (`flat-still-smooth-hud` Info OPEN).
**Keepers untouched:** 01, 02, 03a, 03b, 04, 05, 06 (prior R5 surgical / earlier tips).
**Deleted:** old `07-smooth-on-rapid-page-*` (stem rename).
**Product default:** ViewerSettings.DefaultSmoothPresenter=false unchanged.

## Plan checklist (OPEN if no evidence)

| Check | Result |
|---|---|
| apply-gallery-scaling-fit-dark | PASS Fit (keeper 01 from R5 surgical; not remade R6) |
| gallery-smooth-on-fit-dark | PASS frame 01 (keeper; not remade R6) |
| hud-info-dark | PASS Info CLOSED vs OPEN (keeper 01/02 from R5; not remade R6) |
| histogram-gamut-smooth-dark | PASS frame 02 Info OPEN histogram (keeper; not remade R6) |
| one-to-one-dark | PASS HUD%=100% (keeper 03a) |
| grid-12x-dark | PASS grid-12x (keeper 03b from R5; not remade R6) |
| grid-8x-dark | OPEN superseded - grid fade=0 at 8x; use grid-12x-dark |
| legacy-still-off-dark | PASS frame 04 HUD=absent (legacy) keeper |
| gif-smooth-on-legacy-dark | PASS frame 05 HUD=absent (legacy) keeper |
| video-smooth-on-legacy-dark | PASS frame 06 HUD=absent (legacy) keeper |
| gif-to-still-smooth-hud-dark | PASS HUD%=297% sample RGB=67,135,204 near flat 67,135,203 InfoOPEN=True (tip 3c0ee3a) |
| tile-form-flat-sample | PASS 08 center RGB=67,135,204 near 67,135,203 |
| dark-hud-fill-dark | PASS dark HUD (dark-only pack) |
| gallery-hud-dark-by-design | PASS GalleryWindow Smooth Zoom HUD dark-by-design (Isiac 2026-11-30). Light Gallery frames dropped by decision - not OPEN. |
| light-gallery-frames | N/A - dropped by Isiac 2026-11-30 (dark frames enough); not OPEN |
| rapid-paging-dark | PASS FIRST-OPEN STAY-ON-CHECKER HUD%=19% firstOpen=19% panel=True zero-smooth-toggles tip=3c0ee3a stem=first-open-arm |
| mid-arm-preview-dark | PASS mid-arm t=2.06s RGB=195,194,189 markArmed=False |
| armed-dark | PASS ARMED HUD%=19% tip=3c0ee3a |
| product-default-off | PASS DefaultSmoothPresenter=false in tip source |

## Pixel samples (preview-arm)

| Frame | Center RGB | vs flat 67,135,203 |
|---|---|---|
| 08 | 67,135,204 | delta 0,0,1 |

## Frames

| File | Bytes | MD5 | Note |
|---|---:|---|---|
| `01-smooth-on-fit-info-closed-dark-150.png` | 135509 | `8dced826093ced6980e506257356b477` | keeper |
| `02-smooth-on-fit-info-open-dark-150.png` | 217910 | `b1358022778e78db2beb2ff8456f7951` | keeper |
| `03a-smooth-on-1to1-100-dark-150.png` | 205279 | `ebea8f24721a923f31cafbc0b05f1807` | keeper |
| `03b-smooth-on-12x-grid-dark-150.png` | 284321 | `d4760c64867f79737b1c080a6a0cc94d` | keeper |
| `04-smooth-off-legacy-still-dark-150.png` | 111782 | `b03f2ff12b8d597f64dd730e1f4ac11b` | keeper |
| `05-smooth-on-gif-legacy-dark-150.png` | 343065 | `57791e3987fe2715f3c22b3d501247fa` | keeper |
| `06-smooth-on-video-legacy-dark-150.png` | 441713 | `2ef0ef085b49153fdf04d7c5bc61855d` | keeper |
| `07-first-open-arm-dark-150.png` | 224602 | `37df99c92e10640a9f3ee547dec580d2` | R6 remade |
| `08-flat-still-smooth-hud-dark-150.png` | 140127 | `49f05a90d572b3b2569e9a51feb2dfcd` | R6 remade |
| `09-mid-arm-preview-dark-150.png` | 2192201 | `1fa5ae872b54466d965af3a3bcd59e22` | keeper |
| `10-armed-dark-150.png` | 137133 | `435a15b6387b85832d18840784499ad8` | keeper |

## Absolute pack paths

- `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-c-0.3.129`
- `C:\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-c-0.3.129`
- Media branch: `media/pr-smooth-c-0.3.129`
- Logs R6: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6`
- smooth_life scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6\smooth-life-scrapes.txt`

## Captions

### 01-smooth-on-fit-info-closed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[off] version=0.3.129 tip=efa867c313f6f5a9cc1e4d9e3f593c53a0d42135 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON R5 SURGICAL tip efa867c; Fit; Info CLOSED; still on checker; zero Smooth toggles.
```

### 02-smooth-on-fit-info-open-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=efa867c313f6f5a9cc1e4d9e3f593c53a0d42135 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON R5 SURGICAL tip efa867c; Fit; Info OPEN; histogram; still on checker; must differ MD5 from 01 and 07.
```

### 03a-smooth-on-1to1-100-dark-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[on] version=0.3.129 tip=6fb4485129ddf2ab268cfc0cafbc2c99fa010979 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON 1:1 at ~100%.
```

### 03b-smooth-on-12x-grid-dark-150.png
```
STATUS=[gallery] HUD%=[1131%] InfoBtn=[off] version=0.3.129 tip=efa867c313f6f5a9cc1e4d9e3f593c53a0d42135 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON R5 SURGICAL tip efa867c; Smooth ON ~12x grid ON; ScrStill wheel; still on checker; zero Smooth toggles.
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
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=3c0ee3a4fbefcbbac176d4c0afa3d8306b1ef55f HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 3c0ee3a FIRST-OPEN arm; STAY ON CHECKER; no Next/Prev; Fit+Info OPEN+hist; zero Smooth toggles Phase B; after mid-arm+armed on same tip.
```

### 08-flat-still-smooth-hud-dark-150.png
```
STATUS=[gallery] HUD%=[297%] InfoBtn=[on] version=0.3.129 tip=3c0ee3a4fbefcbbac176d4c0afa3d8306b1ef55f HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 3c0ee3a; direct open flat-67-135-203; Fit; Info OPEN+hist; sample center vs 67,135,203; zero Smooth toggles Phase B.
```

### 09-mid-arm-preview-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=3c0ee3a4fbefcbbac176d4c0afa3d8306b1ef55f HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 3c0ee3a MID-ARM preview under Smooth while Arming; checker-10000x6400; time-since-open=2.06s; RGB=195,194,189; markArmedSeen=False; midOk=True; zero Smooth toggles Phase B.
```

### 10-armed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[off] version=0.3.129 tip=3c0ee3a4fbefcbbac176d4c0afa3d8306b1ef55f HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 3c0ee3a ARMED Smooth viewport; checker-10000x6400; HUD%=19%; after MarkArmed/present-before-show; zero Smooth toggles Phase B.
```


