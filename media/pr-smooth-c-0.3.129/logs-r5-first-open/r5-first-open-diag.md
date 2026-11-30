# R5 first-open Smooth arm — diagnostic (saved; hold for efa867c)

**Tip under test:** `f7139f398c2595de3961560c10b1e733e23e47e1`  
**Product next tip (do not capture yet):** `efa867c313f6f5a9cc1e4d9e3f593c53a0d42135` (RestartBoundSessionIfNeeded + Scrgb hist)  
**Host:** FENRIR-STUDIO · PalaceOrganizeTest-5E1F · temp PALACE_DATA_DIR · HWND `-w`  
**Captured:** 2026-11-30 03:43:05 America/New_York  
**Status:** Diag artifacts saved. **Hold** full R5 evidence recapture until CI-green kickoff for efa867c. No further f7139f3 captures.

## Verdict (this controlled run)

**NOT REPRO on `still-207`:** with `ViewerSmoothPresenter` persisted ON before launch and **zero** `TglSmoothPresenter` toggles in Phase B, Smooth **did arm** on first gallery open (`TxtZoomHudPercent` = **297%** at wait[0]).

| Check | Result |
|-------|--------|
| Phase A persisted Smooth ON | on |
| Phase B launch Smooth readback (no toggle) | on |
| Phase B TglSmoothPresenter toggles | **0** |
| UIA TxtZoomHudPercent ever present | True |
| HUD ever armed (>=5%) | **True (297%)** |
| Asset | still-207 |
| Frame log after open | ImageStats + DisplayTarget + d3d12 presents |

## Exact sequence (this run)

1. Ensure LocalState `palace-data` junction → temp catalog.
2. **Phase A:** launch 5E1F → Settings → Viewer → `TglSmoothPresenter` toggle-on (persist `ViewerSmoothPresenter`) → kill process.
3. **Phase B:** fresh launch (Smooth already ON in LocalSettings).
4. Read `TglSmoothPresenter` = On — **do not invoke toggle**.
5. Library → open `still-207` in new GalleryWindow (context menu / `-w` HWND).
6. Poll UIA `TxtZoomHudPercent` — armed immediately.
7. Snapshot diligent debug / presenter frames / UIA / HWND shot.

## Related prior evidence on same tip (R4, not re-run)

Same tip/host earlier the same night (Round 4 surgical path):

- After Smooth ON from settings, opening **flat** `flat-67-135-203-640x360` **without** a settings rebind left Smooth **unarmed** (HUD absent / center RGB 0,0,0; diligent peak SRV unused).
- Settings OFF→ON rebind, then same flat: HUD **297%**, center sample **67,135,204**.

So first-open failure on f7139f3 was **asset/path sensitive** (seen on CoarseLevel-0 flat; not seen on `still-207` in this diag). Product tip efa867c adds `RestartBoundSessionIfNeeded` — re-verify on CI-green kickoff, not here.

## Code hypothesis (why rebind masked / why RestartBoundSessionIfNeeded)

`SmoothStillSurface.Unloaded` → `TearDownSession()` (dispose presenter, clear `_sessionArmed`).  
`SmoothStillSurface.Loaded` → `HookSmoothPanel()` only — **no** `EnsureSession()` / re-decode.

`Bind(gallery)` short-circuits on `ReferenceEquals(_gallery, gallery)` with `Visibility=Visible; return` (no `EnsureSession`).

Toggle OFF→ON → `OnViewerSettingsChanged` → `RebindStillSurfaces` → `Bind(null)` then `Bind(Gallery)` → fresh `EnsureSession` (studio harness mask).

efa867c `RestartBoundSessionIfNeeded` is the product fix to re-arm without requiring a settings flip.

## HUD poll (Phase B)

```
wait[0] present=True hud=297%
(stop — armed; no further waits)
```

## UIA search summary

- `TxtZoomHudPercent` matchCount=1 (Name=297%)
- `ScrStill` matchCount=1
- `ImgGalleryWindowContent` matchCount=0 (expected when Smooth hosts)
- `SrfSmoothStill` / `BrdZoomHud` matchCount=0 (AutomationId may not surface; HUD text did)

## Artifacts

- Pack: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r5-first-open\`
- Store mirrors: AgentStores + `C:\cursor\stores\bc-d62b1545-...\media\pr-smooth-c-0.3.129\logs-r5-first-open\`
- `CAPTURE_EVENTS.txt`, `uia-gallery-search.json`, `first-open-still-hwnd.png`, `smooth-presenter-frames.tail.txt`, `WARN-and-notes.txt`, `phaseB-after-wait-20261130-034249\`

## Hold

Waiting for **CI-green kickoff on efa867c**. No full R5 pack / no more f7139f3 evidence capture.
