# R6 fail-sequence diagnostic SUMMARY

**Tip:** `c562a45641a098f334d732a95f422911fc1d57f2`
**Host:** FENRIR-STUDIO / PalaceOrganizeTest-5E1F
**RepoRoot:** `C:\Users\iadag\wkspaces\Palace-215-c562a45`
**DataDir:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc`
**OutDir:** `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq`
**Trials:** 3
**Captured:** 2026-11-30 05:14:54 America/New_York

## Phase A / B

| Check | Result |
|-------|--------|
| Phase A persisted Smooth ON | on |
| Phase B Smooth readback (no toggle) | on |
| Phase B TglSmoothPresenter toggles | 0 |

## Per-trial HUD / RGB / black? / smooth_life

| Trial | Checker HUD | Checker RGB | Checker black? | Flat HUD | Flat RGB | Flat black? | Flat near 67,135,203? | Flat verdict | smooth_life Restart | smooth_life Unloaded |
|------:|-------------|-------------|----------------|----------|----------|-------------|----------------------|--------------|---------------------:|---------------------:|
| 1 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True |
| 2 |  | 0,0,0 | True | 297% | 67,135,204 | False | True | ARMED | True | True |
| 3 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True |

## smooth_life key lines (restart path)

### Trial 1

```
smooth-presenter-frames.log: 2026-11-30T09:49:26.2054383+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T09:50:02.3752432+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T09:50:03.7339106+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:04:27.3154432+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:05:28.0121829+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:05:29.9127876+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:11:29.9088769+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:12:17.6741604+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:12:19.5207532+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
```

### Trial 2

```
smooth-presenter-frames.log: 2026-11-30T09:49:26.2054383+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T09:50:02.3752432+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T09:50:03.7339106+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:04:27.3154432+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:05:28.0121829+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:05:29.9127876+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:11:29.9088769+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:12:17.6741604+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:12:19.5207532+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:12:33.2481731+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:13:30.6399759+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:13:32.1344940+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
```

### Trial 3

```
smooth-presenter-frames.log: 2026-11-30T09:50:03.7339106+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:04:27.3154432+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:05:28.0121829+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:05:29.9127876+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:11:29.9088769+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:12:17.6741604+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:12:19.5207532+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:12:33.2481731+00:00 note=smooth_life Restart gallery sessionLive=True armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:13:30.6399759+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:13:32.1344940+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:14:30.6538128+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:14:32.3851068+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
```

## Sequence

1. Phase A: Settings Viewer, TglSmoothPresenter ON, kill process.
2. Phase B: relaunch; read Smooth ON; do not toggle.
3. Open checker-10000x6400 in new GalleryWindow; wait HUD; HWND PrintWindow center RGB.
4. Keep checker open; open flat-67-135-203 in a SECOND GalleryWindow (PopupHost dismiss + retry).
5. Poll flat HUD ~20-30s; HWND shot; sample center vs 67,135,203; record armed (>=5%) or black.
6. Close both galleries; repeat reopen sequence for remaining trials (zero Smooth toggles).
7. Scrape smooth-presenter-frames.log + smooth-diligent-debug-*.log; emphasize smooth_life into scraped-*-smooth_life.txt.

## Artifacts

- Events: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\CAPTURE_EVENTS.txt`
- Final scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-final.txt`
- Final smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-final-smooth_life.txt`
- Trial 1 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\trial1-checker-hwnd.png`
- Trial 1 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\trial1-flat-hwnd.png`
- Trial 1 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-trial1.txt`
- Trial 1 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-trial1-smooth_life.txt`
- Trial 2 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\trial2-checker-hwnd.png`
- Trial 2 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\trial2-flat-hwnd.png`
- Trial 2 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-trial2.txt`
- Trial 2 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-trial2-smooth_life.txt`
- Trial 3 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\trial3-checker-hwnd.png`
- Trial 3 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\trial3-flat-hwnd.png`
- Trial 3 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-trial3.txt`
- Trial 3 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r6-failseq\scraped-trial3-smooth_life.txt`

Diagnostic only -- no REPORT pack frames; media not pushed.

