# PR #215 tip `832df5d` (0.3.129) - Wimbly redo Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `832df5db0eb75d9e40f5e97a8e19e7ab71394a90`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%**
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)
**Data:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc` / SFW `C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc`
**Build:** `C:\Users\iadag\wkspaces\Palace-215-832df5d` tip `832df5d` Release x64
**Capture:** HWND PrintWindow / live captions / unique MD5s
**Theme:** Palace CmbTheme only. OS Apps=0 Sys=0 unchanged.
**Product default:** ViewerSettings.DefaultSmoothPresenter=false unchanged.

## Plan checklist (OPEN if no evidence)

| Check | Result |
|---|---|
| apply-gallery-scaling-fit-dark | PASS Fit HUD%=19% |
| apply-gallery-scaling-fit-light | PASS Fit HUD%=19% |
| gallery-smooth-on-fit-dark | PASS frame 01 |
| gallery-smooth-on-fit-light | PASS frame 01 |
| hud-info-dark | OPEN dy=0 but Info panel UIA absent (HUD no-jump vacuous without confirmed Info open) |
| hud-info-light | OPEN dy=999 dx=999 closed.ok=False open.ok=False |
| histogram-gamut-smooth-dark | OPEN Info panel ExpDetails* not found (UIA); 01/02 MD5 distinct but panel unconfirmed |
| histogram-gamut-smooth-light | OPEN Info panel ExpDetails* not found (UIA); 01/02 MD5 distinct but panel unconfirmed |
| one-to-one-dark | PASS HUD%=100% |
| one-to-one-light | PASS HUD%=100% |
| grid-8x-dark | PASS z%=800 grid ON |
| grid-8x-light | PASS z%=800 grid ON |
| legacy-still-off-dark | PASS frame 04 HUD=absent (legacy) |
| legacy-still-off-light | PASS frame 04 HUD=absent (legacy) |
| gif-smooth-on-legacy-dark | PASS frame 05 HUD=absent (legacy) |
| gif-smooth-on-legacy-light | PASS frame 05 HUD=absent (legacy) |
| video-smooth-on-legacy-dark | PASS frame 06 HUD=absent (legacy) |
| video-smooth-on-legacy-light | PASS frame 06 HUD=absent (legacy) |
| light-hud-fill-light | OPEN light HUD samples LightN=0 DarkN=0 (want LightN>>DarkN ~#F0F3F3F3) |
| dark-hud-fill-dark | PASS dark HUD samples=7124 |
| rapid-paging-dark | PASS frame 07 Next/Prev |
| rapid-paging-light | PASS frame 07 Next/Prev |
| product-default-off | PASS DefaultSmoothPresenter=false in tip source |

## Frames (16 PNGs)

| File | Bytes | MD5 |
|---|---:|---|
| `01-smooth-on-fit-info-closed-dark-150.png` | 216375 | `3c995ff400ae0c4c5abf7e33e75d8575` |
| `01-smooth-on-fit-info-closed-light-150.png` | 228998 | `01bdd382916963e5f938fba48a0b1e18` |
| `02-smooth-on-fit-info-open-dark-150.png` | 217923 | `5f9a8f622f2b94b30986928f51f02fe2` |
| `02-smooth-on-fit-info-open-light-150.png` | 230225 | `fae5839b3daba54120397b6fa098a64d` |
| `03a-smooth-on-1to1-100-dark-150.png` | 196506 | `e64616fef9ed19400c7c77d676d6dcee` |
| `03a-smooth-on-1to1-100-light-150.png` | 209931 | `b1e9f5187fc9cbc9e2072366df87d6bb` |
| `03b-smooth-on-8x-grid-dark-150.png` | 505366 | `3faf657595329b208a3435dfcb0d7568` |
| `03b-smooth-on-8x-grid-light-150.png` | 518112 | `850264fa86baa5d4e65a8a708a1805ac` |
| `04-smooth-off-legacy-still-dark-150.png` | 156960 | `c084d34879154d6d5a38441b2290f4b4` |
| `04-smooth-off-legacy-still-light-150.png` | 155185 | `28be02516ecec3b7670f1fd6d9e931ef` |
| `05-smooth-on-gif-legacy-dark-150.png` | 356114 | `d7beb0c20b54304632b8a24dd04f86d0` |
| `05-smooth-on-gif-legacy-light-150.png` | 345145 | `5bc1f74c5f5810279312fd9b971fb1b9` |
| `06-smooth-on-video-legacy-dark-150.png` | 455729 | `1a38eba647019227935d5fe0d309ddda` |
| `06-smooth-on-video-legacy-light-150.png` | 431789 | `043f9901188ab9fc4669bd10a3de79b4` |
| `07-smooth-on-rapid-page-dark-150.png` | 710246 | `6c3bbad3331df89de0628f13867ce6b5` |
| `07-smooth-on-rapid-page-light-150.png` | 721356 | `bb0c5228e857f68938cb521a2970951d` |

## Absolute pack paths

- `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-c-0.3.129`
- `C:\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-c-0.3.129`
- Media branch: `media/pr-smooth-c-0.3.129`

## Captions

### 01-smooth-on-fit-info-closed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON Fit; Info CLOSED; ApplyGalleryScaling readout.
```

### 01-smooth-on-fit-info-closed-light-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON Fit; Info CLOSED; ApplyGalleryScaling readout.
```

### 02-smooth-on-fit-info-open-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON same Fit zoom; Info OPEN; histogram/gamut if present; HUD no-jump.
```

### 02-smooth-on-fit-info-open-light-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON same Fit zoom; Info OPEN; histogram/gamut if present; HUD no-jump.
```

### 03a-smooth-on-1to1-100-dark-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON 1:1 at ~100%.
```

### 03a-smooth-on-1to1-100-light-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON 1:1 at ~100%.
```

### 03b-smooth-on-8x-grid-dark-150.png
```
STATUS=[gallery] HUD%=[800%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON >=8x with grid ON.
```

### 03b-smooth-on-8x-grid-light-150.png
```
STATUS=[gallery] HUD%=[800%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON >=8x with grid ON.
```

### 04-smooth-off-legacy-still-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF Smooth OFF legacy still stage.
```

### 04-smooth-off-legacy-still-light-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=OFF Smooth OFF legacy still stage.
```

### 05-smooth-on-gif-legacy-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON GIF with Smooth ON stays legacy stage.
```

### 05-smooth-on-gif-legacy-light-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON GIF with Smooth ON stays legacy stage.
```

### 06-smooth-on-video-legacy-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Video with Smooth ON stays legacy stage.
```

### 06-smooth-on-video-legacy-light-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Video with Smooth ON stays legacy stage.
```

### 07-smooth-on-rapid-page-dark-150.png
```
STATUS=[gallery] HUD%=[800%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Rapid Next/Prev after Smooth still; mid-page cancel path smoke.
```

### 07-smooth-on-rapid-page-light-150.png
```
STATUS=[gallery] HUD%=[800%] InfoBtn=[on] version=0.3.129 tip=832df5db0eb75d9e40f5e97a8e19e7ab71394a90 HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Rapid Next/Prev after Smooth still; mid-page cancel path smoke.
```



