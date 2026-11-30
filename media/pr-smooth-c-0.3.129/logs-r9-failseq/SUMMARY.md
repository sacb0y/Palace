# R9 fail-sequence diagnostic SUMMARY (windowed)

**Tip:** `0c8b94612fc2c391ff524a93a99196e2ab7b23d5`
**Host:** FENRIR-STUDIO / PalaceOrganizeTest-5E1F
**Pass rule:** zero watchdog reloads + zero current-epoch canceled (stale cancel epoch<currentEpoch OK)
**Note:** Harness scrape initially counted entire `smooth-presenter-frames.log` history (pre-R9). Metrics below are **per-trial time-windowed** from Phase B / trial bounds in the harness log.
**Captured:** 2026-11-30 09:31:25 America/New_York

## R9 pass/fail (windowed)

| Trial | Pass | Exit reasons | CEC | Stale canceled | Watchdog reload | Begins | Exits |
|------:|:----:|--------------|----:|---------------:|----------------:|-------:|------:|
| 1 | PASS | 1xcanceled | 0 | 1 | 0 | 3 | 1 |
| 2 | PASS | 1xcanceled | 0 | 1 | 0 | 3 | 1 |
| 3 | PASS | (none) | 0 | 0 | 0 | 2 | 0 |
| 4 | PASS | (none) | 0 | 0 | 0 | 2 | 0 |
| 5 | PASS | (none) | 0 | 0 | 0 | 2 | 0 |
| **session** | **PASS** | 2xcanceled | 0 | 2 | 0 | 12 | 2 |

## Flat / HUD (from harness)

| Trial | Flat verdict | Flat HUD | Flat RGB |
|------:|--------------|----------|----------|
| 1 | ARMED | 297% | 67,135,204 |
| 2 | ARMED | 297% | 67,135,204 |
| 3 | ARMED | 297% | 67,135,204 |
| 4 | ARMED | 297% | 67,135,204 |
| 5 | ARMED | 297% | 67,135,204 |

## Overall

- **R9_PASS (windowed):** `True`
- **R9_WATCHDOG_RELOADS (windowed):** `0`
- **R9_CURRENT_EPOCH_CANCELED (windowed):** `0`
- **R9_STALE_CANCELED (windowed session):** `2`
- Phase B Smooth toggles: `0`
- HWND `-w` on folder-select and open: yes (Ui wrapper)
