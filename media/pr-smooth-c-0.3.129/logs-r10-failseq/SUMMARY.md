# R10 fail-sequence diagnostic SUMMARY

**Tip:** `494f1fbf8681f9f6c97653c5f52cbfc5c0a54c75`
**Host:** FENRIR-STUDIO / PalaceOrganizeTest-5E1F
**RepoRoot:** `C:\Users\iadag\wkspaces\Palace-215-494f1fb`
**DataDir:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc`
**OutDir:** `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq`
**Trials:** 5 (min dwell 90s, no touch until MarkArmed)
**Captured:** 2026-11-30 10:27:37 America/New_York

## Phase A / B

| Check | Result |
|-------|--------|
| Phase A persisted Smooth ON | on |
| Phase B Smooth readback (no toggle) | on |
| Phase B TglSmoothPresenter toggles | 0 |

## Per-trial checker / flat SUMMARY

| Trial | Checker HUD | Checker RGB | Checker ARMED? | Checker black? | Flat HUD | Flat RGB | Flat ARMED? | Flat black? | Flat near 67,135,203? | Flat verdict | DoubleBegins | CEC | WD | Pass |
|------:|-------------|-------------|:--------------:|----------------|----------|----------|:-----------:|-------------|----------------------|--------------|-------------:|----:|---:|:----:|
| 1 | 19% | 163,161,159 | True | False | 297% | 67,135,204 | True | False | True | ARMED | 0 | 0 | 0 | PASS |
| 2 | 19% | 163,161,159 | True | False | 297% | 67,135,204 | True | False | True | ARMED | 0 | 0 | 0 | PASS |
| 3 | 19% | 163,161,159 | True | False | 297% | 67,135,204 | True | False | True | ARMED | 0 | 0 | 0 | PASS |
| 4 | 19% | 163,161,159 | True | False | 297% | 67,135,204 | True | False | True | ARMED | 0 | 0 | 0 | PASS |
| 5 | 19% | 163,161,159 | True | False | 297% | 67,135,204 | True | False | True | ARMED | 0 | 0 | 0 | PASS |

## smooth_life key lines (restart path)

### Trial 1

```
smooth-presenter-frames.log: 2026-11-30T15:17:23.7841161+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:17:41.6713882+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:18:57.7605731+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:19:12.4399858+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:19:13.5833556+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:19:14.6780137+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 2

```
smooth-presenter-frames.log: 2026-11-30T15:17:23.7841161+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:17:41.6713882+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:18:57.7605731+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:19:12.4399858+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:19:13.5833556+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:19:14.6780137+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:19:27.1022387+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:19:45.5101086+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:21:00.8391420+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:21:16.5397316+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:21:18.2212793+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:21:19.4126577+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 3

```
smooth-presenter-frames.log: 2026-11-30T15:19:27.1022387+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:19:45.5101086+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:21:00.8391420+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:21:16.5397316+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:21:18.2212793+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:21:19.4126577+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:21:33.0561141+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:21:53.1177431+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:23:05.1286256+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:23:19.0979042+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:23:20.1460900+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:23:21.0269130+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 4

```
smooth-presenter-frames.log: 2026-11-30T15:21:33.0561141+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:21:53.1177431+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:23:05.1286256+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:23:19.0979042+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:23:20.1460900+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:23:21.0269130+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:23:32.9244205+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:23:50.8843499+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:25:07.2459774+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:25:21.1256119+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:25:22.1033225+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:25:23.0757881+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 5

```
smooth-presenter-frames.log: 2026-11-30T15:23:32.9244205+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:23:50.8843499+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:25:07.2459774+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:25:21.1256119+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:25:22.1033225+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:25:23.0757881+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:25:34.5737307+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:25:50.8772684+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T15:27:08.9250702+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T15:27:23.1652932+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:27:24.1452152+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T15:27:25.0858787+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

## R10 pass criteria

- **PASS** if DoubleBegins=0 AND WatchdogReloads=0 AND CurrentEpochCanceled=0.
- DoubleBegin = second `smooth_decode begin` for same path while prior begin still in-flight.
- Stale cancels (epoch < currentEpoch) alone do not fail, but typically accompany a DoubleBegin.
- HWND `-w` must appear on folder-select and open event lines.


1. Phase A: Settings Viewer, TglSmoothPresenter ON, kill process.
2. Phase B: relaunch; read Smooth ON; do not toggle.
3. Open checker-10000x6400 in new GalleryWindow; wait HUD; HWND PrintWindow center RGB.
4. Close checker; open flat-67-135-203 SEPARATE GalleryWindow.
5. Poll flat HUD ~20-30s; HWND shot; sample center vs 67,135,203; record armed (>=5%) or black.
6. Close flat; repeat (checker already closed; zero Smooth toggles).
7. Scrape smooth-presenter-frames.log + smooth-diligent-debug-*.log; emphasize smooth_life into scraped-*-smooth_life.txt.

## Artifacts

- Events: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\CAPTURE_EVENTS.txt`
- Final scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-final.txt`
- Final smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-final-smooth_life.txt`
- Trial 1 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial1-checker-hwnd.png`
- Trial 1 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial1-flat-hwnd.png`
- Trial 1 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial1.txt`
- Trial 1 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial1-smooth_life.txt`
- Trial 2 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial2-checker-hwnd.png`
- Trial 2 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial2-flat-hwnd.png`
- Trial 2 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial2.txt`
- Trial 2 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial2-smooth_life.txt`
- Trial 3 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial3-checker-hwnd.png`
- Trial 3 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial3-flat-hwnd.png`
- Trial 3 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial3.txt`
- Trial 3 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial3-smooth_life.txt`
- Trial 4 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial4-checker-hwnd.png`
- Trial 4 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial4-flat-hwnd.png`
- Trial 4 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial4.txt`
- Trial 4 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial4-smooth_life.txt`
- Trial 5 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial5-checker-hwnd.png`
- Trial 5 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\trial5-flat-hwnd.png`
- Trial 5 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial5.txt`
- Trial 5 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r10-failseq\scraped-trial5-smooth_life.txt`

Diagnostic only -- no REPORT pack frames; media not pushed.

