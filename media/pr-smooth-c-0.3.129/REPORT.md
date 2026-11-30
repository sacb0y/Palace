# PR #215 tip `0c8b946` (0.3.129) - round9 dark-only Smooth GalleryWindow Studio pack

**Status:** stay **draft** / **no undraft** / **no merge**
**Product tip:** `0c8b94612fc2c391ff524a93a99196e2ab7b23d5`
**Version:** **0.3.129**
**Host:** FENRIR-STUDIO / **Scale:** **150%** / America/New_York
**Identity:** PalaceOrganizeTest-5E1F only
**Capture:** HWND PrintWindow / live captions / `-w` on folder-select + open
**Theme:** dark-only (Palace CmbTheme)
**R9 remades:** 01, 02, 03a, 03b, 07, 08, 09 (MidArm caption, not legacy), 10
**Keepers:** 04, 05, 06
**First-open HUD:** 19%
**Phase B Smooth toggles:** 0

## R9 failseq (windowed)

Pass rule: zero watchdog reloads + zero current-epoch canceled (stale cancel OK).

| Trial | Pass | Exit reasons | CEC | Stale | WD reload |
|------:|:----:|--------------|----:|------:|----------:|
| 1 | PASS | 1xcanceled (stale) | 0 | 1 | 0 |
| 2 | PASS | 1xcanceled (stale) | 0 | 1 | 0 |
| 3 | PASS | (none) | 0 | 0 | 0 |
| 4 | PASS | (none) | 0 | 0 | 0 |
| 5 | PASS | (none) | 0 | 0 | 0 |
| **session** | **PASS** | 2xcanceled (stale) | 0 | 2 | 0 |

Flat verdict all trials: ARMED HUD=297% RGB~67,135,204

## Key MD5s

- `01-smooth-on-fit-info-closed-dark-150.png` `b5fe1a755751057d8360866c4f379c90`
- `02-smooth-on-fit-info-open-dark-150.png` `381ade7fd58c63df989ed0be11176500`
- `03a-smooth-on-1to1-100-dark-150.png` `b49b648e248020dea7869e2e44b1c128`
- `03b-smooth-on-12x-grid-dark-150.png` `4aee534aa52108a8a5dd29bfc1888e30`
- `07-first-open-arm-dark-150.png` `381ade7fd58c63df989ed0be11176500`
- `08-flat-still-smooth-hud-dark-150.png` `ac3a7ce399adc82d3a22e8c89faecd00`
- `09-mid-arm-preview-dark-150.png` `906c324a9e42358be304801f027d9d41`
- `10-armed-dark-150.png` `b5fe1a755751057d8360866c4f379c90`

## 09 caption (MidArm)

```
STATUS=[gallery] HUD=mid-arm (preview under Smooth; not legacy) InfoBtn=[on] version=0.3.129 tip=0c8b94612fc2c391ff524a93a99196e2ab7b23d5 HWND-PrintWindow 5E1F theme=dark ActualTheme=Dark scale=150% smoothLocalSettings=ON tip 0c8b946 MID-ARM preview under Smooth while Arming; checker-10000x6400; time-since-open=3.86s; RGB=162,161,160; markArmedSeen=False; midOk=True; zero Smooth toggles Phase B.
```

## Paths

- Pack: `media/pr-smooth-c-0.3.129`
- Failseq: `logs-r9-failseq/`
