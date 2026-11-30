# PR #215 tip `1b23642` (0.3.129) - Smooth PR C GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `1b23642525d52c1cabc20add5b9117bf366de91d`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%** (host DPI, display scale not changed)
**Identity:** PalaceOrganizeTest-5E1F only (never C20A7629)
**Data:** temp `palace-agent-data-215-prc` + SFW `palace-sfw-215-prc`
**Build:** `C:\Users\iadag\wkspaces\Palace-215-1b23642` tip `1b23642` Release x64 / register bin AppxManifest.xml
**Native DLL:** reused V4 palace_smooth.dll (Native/smooth unchanged vs V4 tip 680e73a)
**Capture:** HWND PrintWindow via scripts/StudioDpiHarness.ps1; live captions; unique MD5s
**Theme:** Palace CmbTheme/LocalSettings only (never OS AppsUseLightTheme). OS left Apps=0 Sys=0.
**Product default:** ViewerSettings.DefaultSmoothPresenter=false unchanged; test LocalSettings ON only for Smooth frames.

## Parity checklist

| Check | Result |
|---|---|
| gallery-smooth-on-light | PASS frame 01 captured |
| legacy-still-off-light | PASS frame 04 captured |
| legacy-gif-light | PASS frame 05 captured |
| legacy-video-light | PASS frame 06 captured |
| gallery-smooth-on-dark | PASS frame 01 captured |
| hud-info-light | PASS dy=0.1 dx=10 fromBottomClosed=62.7 open=62.6 (light pass CAPTURE_EVENTS) |
| hud-info-dark | PASS dy=0.100000000000001 dx=10 fromBottomClosed=62.7 open=62.6 |
| legacy-gif-dark | PASS frame 05 captured |
| legacy-still-off-dark | PASS frame 04 captured |
| legacy-video-dark | PASS frame 06 captured |

## Frames (12 PNGs)

| File | Bytes | MD5 |
|---|---:|---|
| `01-smooth-on-fit-hud-dark-150.png` | 711690 | `dc3d736df23f714abb2b04dfc36823a5` |
| `01-smooth-on-fit-hud-light-150.png` | 719873 | `c03e890c56768ac3c4e8b4bbd8206975` |
| `02-smooth-on-info-hud-dark-150.png` | 711412 | `1d823dddcbbc3ba4319ad2b8f893f3cb` |
| `02-smooth-on-info-hud-light-150.png` | 719603 | `0369c969772f5d2e21b23e9b94069df8` |
| `03-smooth-on-zoom-grid-dark-150.png` | 931782 | `df143237889e541bf557bde67b9711c8` |
| `03-smooth-on-zoom-grid-light-150.png` | 940502 | `23d2f3dac3cae1071315d934e169cf35` |
| `04-smooth-off-legacy-still-dark-150.png` | 183616 | `95dd2a957e4291de5af997d6b863b053` |
| `04-smooth-off-legacy-still-light-150.png` | 218448 | `77ccfdeba50bd4ee13ab0bff715b455d` |
| `05-legacy-gif-dark-150.png` | 382689 | `38b07e85a405e52c837183d2fe42460d` |
| `05-legacy-gif-light-150.png` | 379788 | `d2c0252710ea0ec259bcf072f63b8430` |
| `06-legacy-video-dark-150.png` | 481674 | `788287b49d914f739473c2465d7c4697` |
| `06-legacy-video-light-150.png` | 433799 | `a13b22db1042b3cb766e984c45151b9a` |

## Absolute pack paths

- `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129`
- `C:\Users\iadag\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\files\media\pr-smooth-c-0.3.129`
- `C:\cursor\stores\bc-d62b1545-5b2a-41dd-ba13-2fb884394891\media\pr-smooth-c-0.3.129`
- Media branch: `media/pr-smooth-c-0.3.129`

## Captions

### 01-smooth-on-fit-hud-dark-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[On] DetailsTitle=[checker-10000x6400.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON GalleryWindow still Fit; HUD visible nostats; Info closed.
```

### 01-smooth-on-fit-hud-light-150.png
```
STATUS=[gallery] HUD%=[100%] InfoBtn=[On] DetailsTitle=[checker-10000x6400.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON GalleryWindow still Fit; HUD visible nostats; Info closed.
```

### 02-smooth-on-info-hud-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[On] DetailsTitle=[checker-10000x6400.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON + Info/histogram open; HUD bottom-center parity.
```

### 02-smooth-on-info-hud-light-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[On] DetailsTitle=[checker-10000x6400.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON + Info/histogram open; HUD bottom-center parity.
```

### 03-smooth-on-zoom-grid-dark-150.png
```
STATUS=[gallery] HUD%=[53%] InfoBtn=[On] DetailsTitle=[checker-10000x6400.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON Smooth ON 1:1/zoomed with grid if armed.
```

### 03-smooth-on-zoom-grid-light-150.png
```
STATUS=[gallery] HUD%=[53%] InfoBtn=[On] DetailsTitle=[checker-10000x6400.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=ON Smooth ON 1:1/zoomed with grid if armed.
```

### 04-smooth-off-legacy-still-dark-150.png
```
STATUS=[gallery] HUD%=[Γ¥î No element found matching 'TxtZoomHudPercent'. The UI may have changed ΓÇö re-run 'winapp ui inspect' or 'winapp ui search' to find current elements. Prefer targeting by AutomationId (set via AutomationProperties.AutomationId in XAML) ΓÇö these survive layout changes.] InfoBtn=[On] DetailsTitle=[still-207.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF Smooth OFF legacy still stage works.
```

### 04-smooth-off-legacy-still-light-150.png
```
STATUS=[gallery] HUD%=[Γ¥î No element found matching 'TxtZoomHudPercent'. The UI may have changed ΓÇö re-run 'winapp ui inspect' or 'winapp ui search' to find current elements. Prefer targeting by AutomationId (set via AutomationProperties.AutomationId in XAML) ΓÇö these survive layout changes.] InfoBtn=[On] DetailsTitle=[still-207.png] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=OFF Smooth OFF legacy still stage works.
```

### 05-legacy-gif-dark-150.png
```
STATUS=[gallery] HUD%=[Γ¥î No element found matching 'TxtZoomHudPercent'. The UI may have changed ΓÇö re-run 'winapp ui inspect' or 'winapp ui search' to find current elements. Prefer targeting by AutomationId (set via AutomationProperties.AutomationId in XAML) ΓÇö these survive layout changes.] InfoBtn=[On] DetailsTitle=[gif-207.gif] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF GIF on legacy stage (Smooth does not host GIF).
```

### 05-legacy-gif-light-150.png
```
STATUS=[gallery] HUD%=[Γ¥î No element found matching 'TxtZoomHudPercent'. The UI may have changed ΓÇö re-run 'winapp ui inspect' or 'winapp ui search' to find current elements. Prefer targeting by AutomationId (set via AutomationProperties.AutomationId in XAML) ΓÇö these survive layout changes.] InfoBtn=[On] DetailsTitle=[gif-207.gif] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=OFF GIF on legacy stage (Smooth does not host GIF).
```

### 06-legacy-video-dark-150.png
```
STATUS=[gallery] HUD%=[Γ¥î No element found matching 'TxtZoomHudPercent'. The UI may have changed ΓÇö re-run 'winapp ui inspect' or 'winapp ui search' to find current elements. Prefer targeting by AutomationId (set via AutomationProperties.AutomationId in XAML) ΓÇö these survive layout changes.] InfoBtn=[On] DetailsTitle=[video-207.mp4] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF Video on legacy stage (Smooth does not host video).
```

### 06-legacy-video-light-150.png
```
STATUS=[gallery] HUD%=[Γ¥î No element found matching 'TxtZoomHudPercent'. The UI may have changed ΓÇö re-run 'winapp ui inspect' or 'winapp ui search' to find current elements. Prefer targeting by AutomationId (set via AutomationProperties.AutomationId in XAML) ΓÇö these survive layout changes.] InfoBtn=[On] DetailsTitle=[video-207.mp4] version=0.3.129 tip=1b23642525d52c1cabc20add5b9117bf366de91d HWND-PrintWindow 5E1F theme=light ActualTheme=Light scale=150% smoothLocalSettings=OFF Video on legacy stage (Smooth does not host video).
```




**Note:** Light HUD↔Info parity measured during Light theme pass (dy≈0.1); dark re-run overwrote CAPTURE_EVENTS.txt so only dark parity line remains in that log.

