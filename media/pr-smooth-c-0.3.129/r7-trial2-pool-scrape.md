# R7 prep — fail-seq trial 2 tile-pool scrape

**When:** 2026-11-30 06:12 America/New_York  
**Source tip (fail-seq):** `c562a45641a098f334d732a95f422911fc1d57f2`  
**Pack:** `media/pr-smooth-c-0.3.129` / `logs-r6-failseq` (+ mirrored `logs-r6` / `TEMP\palace-agent-data-215-prc`)  
**Ask:** scrape trial 2 for `tile pool failed` / `no host` / `tile pool device lost`  
**Hold:** full pack until CI-green kickoff on **R7** tip (≥5 trials, ≥90s, no touch until MarkArmed)

## Trial 2 surface result (from SUMMARY / CAPTURE_EVENTS)

| Field | Value |
|------:|-------|
| Window (ET) | 05:12:22 → 05:13:34 America/New_York |
| Window (UTC) | 10:12:22Z → 10:13:34Z |
| Checker open | 05:12:35 gallery hwnd; shot 05:13:11 |
| Checker HUD | *(empty)* |
| Checker RGB | **0,0,0** |
| Checker black? | **True** |
| Checker armed? | **False** |
| Flat (2nd window) | HUD **297%**, RGB 67,135,204, **ARMED** |
| smooth_life | Restart=True, Unloaded=True |

Caption: `R6 failseq trial=2 checker … HUD= armed=False`

## Needle search (exact product `_tileStatus` strings)

Product sets these in `SmoothDiligentPresenter.TryPrepareV1TilePool` (`Services/SmoothDiligentPresenter.cs`):

- `"no host"` — `_host == 0` / disposed
- `"tile pool device lost"` — `TilePoolCreate` → `DeviceLost`
- `"tile pool failed ({code}): …"` — create ≠ Ok

They surface to UI via `RaiseTiles(… + _presenter.TileStatus)`, **not** as dedicated `smooth-presenter-frames.log` / diligent NOTE lines.

### Scanned corpora

- `logs-r6-failseq/scraped-trial2.txt` + `scraped-trial2-smooth_life.txt`
- `logs-r6-failseq/CAPTURE_EVENTS.txt` / `SUMMARY.md`
- `logs-r6/smooth-presenter-frames.log` (~16 MB; full file + trial-2 window)
- `logs-r6/smooth-diligent-debug-20261130-101*.log` (101130, 101212, **101233**, 101326, 101345, 101426)
- `TEMP\palace-agent-data-215-prc` all `smooth*` files
- media-repo + AgentStores mirrors of the same

### Counts

| Needle | Hits in trial-2 corpora | Hits anywhere in scanned smooth logs |
|--------|------------------------:|-------------------------------------:|
| `tile pool failed` | **0** | **0** |
| `no host` | **0** | **0** |
| `tile pool device lost` | **0** | **0** |

**Verdict:** existing trial-2 logs do **not** contain those three strings. Cannot confirm or deny a `TryPrepareV1TilePool` failure from log text alone — status was never persisted into the scrapable log channels for this run.

## What trial 2 *does* show (checker black path)

### `smooth-presenter-frames.log` (UTC)

```
10:12:33.248 note=smooth_life Restart gallery sessionLive=True armed=False path=...\checker-10000x6400.png
10:12:33.466 note=SetMatrixTransform hr=0x00000000 scale=1.5x1.5
10:12:33.469 frame=1 d3d12 1899x1200 … total_ms=1.925
```

Then **no further frames/notes for ~53s** until flat opens:

```
10:13:26.225 note=SetMatrixTransform …   (flat session)
10:13:27.320 note=ImageStats …
10:13:27.337 note=DisplayTarget …
… flat presents / latency-skip notes …
10:13:30.639 note=smooth_life Unloaded …
10:13:32.134 note=smooth_life Unloaded …
```

- **No `MarkArmed`** in the trial-2 window (first MarkArmed on checker in this frames log is much later: 10:56Z preview-arm pack).
- Checker dwell ≈ gallery-open → shot (~36s ET) with black center; frames log effectively stuck after `frame=1`.

### Diligent debug at checker Restart

`smooth-diligent-debug-20261130-101233.log` (**1160 bytes**, created 10:12:33Z):

- Device bootstrap NOTES only (`debug log path set`, `PALACE_SMOOTH_GPU_EVIDENCE=1`, Diligent allocator / shader model).
- **No** `psv_tile_upload` pages, **no** pool/error/device-lost lines.

By contrast, flat’s `…-101326.log` (10:13:26Z) shows `psv_tile_upload` dynamic pages + shader compile — tile path progressed for the flat window while checker stayed black.

## Interpretation (bounded)

1. Trial 2 checker failure mode = **black + empty HUD + armed=False**, with presenter logging stopping after first present.
2. Requested pool-status strings are **absent** from all scrapable logs for this trial (and the broader smooth log set scanned).
3. Absence is consistent with `_tileStatus` being UI-only unless something else AppendNote’s it — fail-seq scrape never captured TileStatus text.
4. Stub diligent log at Restart + no tile-upload traffic on checker is compatible with arm/pool never getting past early session bring-up, but **does not prove** `no host` / `tile pool device lost` / `tile pool failed` specifically.

## R7 hold

- **Do not** start full pack / preview-arm recapture yet.
- Wait for **CI-green kickoff** on R7 tip.
- Expected R7 shape (from kickoff intent): **≥5 trials**, **≥90s** dwell, **no touch until MarkArmed**.
- When kicked: re-scrape should also capture **TileStatus / RaiseTiles** (or AppendNote the three strings) so pool failures are log-visible.

## Artifact paths

- Fail-seq: `…/media/pr-smooth-c-0.3.129/logs-r6-failseq/`
- Frames / diligent: `…/media/pr-smooth-c-0.3.129/logs-r6/`
- This note: `internal/smooth-viewer/r7-trial2-pool-scrape.md`
