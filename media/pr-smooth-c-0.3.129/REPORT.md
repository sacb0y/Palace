# PR #215 tip `564f84a` (0.3.129) - round8 dark-only Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `564f84aa15efe904040f324de49c44bf67fa315e`
**Media tip:** `1c9a5036e5bb46b113d9919a8151eed2d7d6921d` on `media/pr-smooth-c-0.3.129`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%**
**Identity:** PalaceOrganizeTest-5E1F only
**Build:** `Palace-215-564f84a` tip `564f84a` Release x64
**Capture:** HWND PrintWindow / Phase A Smooth ON; Phase B zero Smooth toggles for 09/10; Phase C Smooth OFF for 04
**Theme:** Dark-only. OS theme unchanged.
**round8:** Fail-seq ≥5×≥90s checker+flat **separate** (`logs-r8-failseq`). Pack remade **04 / 09 / 10**. Keepers: 01/02/03a/03b/05/06/07/08.
**Frames remade R8:** 04 (`smooth-off-legacy-still`), 09 (`mid-arm-preview`), 10 (`armed`).
**Fail-seq:** 5/5 flats ARMED HUD 297% RGB 67,135,204.
**Decode exits if stall:** `canceled`, `stale_after_decode`; watchdog `reload=1 stallMs=20013`.
**First-open HUD:** 19%
**History kept:** `logs-r6/`, `logs-r7-failseq/` (prior rounds).

## Frames remade

| File | Bytes | MD5 | Note |
|---|---:|---|---|
| `04-smooth-off-legacy-still-dark-150.png` | 86068 | `0bbd443491cffaf745512c50e445bb86` | R8 Smooth OFF legacy; center RGB 67,135,203 |
| `09-mid-arm-preview-dark-150.png` | 1032186 | `6cfb09a9f7d6aef7df473cd680be0c9f` | R8 mid-arm t=12.44s; mean RGB ~162,161,160 |
| `10-armed-dark-150.png` | 136425 | `d14749d485cc3d71ce914a7079f5bc04` | R8 armed HUD 19%; mean RGB ~163,161,159 |

## Captions

### 04-smooth-off-legacy-still-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[off] version=0.3.129 tip=564f84aa15efe904040f324de49c44bf67fa315e HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=OFF R8 tip 564f84a; Smooth OFF legacy still on flat-67-135-203; HUD absent.
```

### 09-mid-arm-preview-dark-150.png
```
STATUS=[gallery] HUD=absent (legacy) InfoBtn=[on] version=0.3.129 tip=564f84aa15efe904040f324de49c44bf67fa315e HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 564f84a MID-ARM preview under Smooth while Arming; checker-10000x6400; time-since-open=12.44s; RGB=162,161,160; markArmedSeen=False; midOk=True; zero Smooth toggles Phase B.
```

### 10-armed-dark-150.png
```
STATUS=[gallery] HUD%=[19%] InfoBtn=[off] version=0.3.129 tip=564f84aa15efe904040f324de49c44bf67fa315e HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 564f84a ARMED Smooth viewport; checker-10000x6400; HUD%=19%; after MarkArmed/present-before-show; zero Smooth toggles Phase B.
```
