# R7 fail-sequence diagnostic SUMMARY

**Tip:** `fae70e4c1bc643603ddda4cfd1b1cd28cd1cdedd`
**Host:** FENRIR-STUDIO / PalaceOrganizeTest-5E1F
**RepoRoot:** `C:\Users\iadag\wkspaces\Palace-215-fae70e4`
**DataDir:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc`
**OutDir:** `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq`
**Trials:** 5 (min dwell 90s, no touch until MarkArmed)
**Captured:** 2026-11-30 06:46:40 America/New_York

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
| 2 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True |
| 3 |  | 244,243,240 | False | 297% | 67,135,204 | False | True | ARMED | True | True |
| 4 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True |
| 5 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True |

## smooth_life key lines (restart path)

### Trial 1

```
smooth-presenter-frames.log: 2026-11-30T10:56:17.2568371+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:58:54.7256621+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming armed=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:59:15.2660937+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T10:59:34.0772759+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T10:59:47.5875828+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T10:59:58.1339058+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False armed=False
smooth-presenter-frames.log: 2026-11-30T11:34:14.6457357+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:34:40.2173503+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:36:07.9567299+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:36:09.9811556+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:36:12.4985503+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:36:14.3494690+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 2

```
smooth-presenter-frames.log: 2026-11-30T11:34:14.6457357+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:34:40.2173503+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:36:07.9567299+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:36:09.9811556+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:36:12.4985503+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:36:14.3494690+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:36:28.4135995+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:36:48.1544425+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:38:16.8738462+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:38:18.4584396+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:38:20.5266715+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:38:22.4365964+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 3

```
smooth-presenter-frames.log: 2026-11-30T11:36:14.3494690+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:36:28.4135995+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:36:48.1544425+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:38:16.8738462+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:38:18.4584396+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:38:20.5266715+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:38:22.4365964+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:38:39.0812048+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:41:28.9636839+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:41:30.8151013+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:41:33.3470712+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:41:35.5969895+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 4

```
smooth-presenter-frames.log: 2026-11-30T11:38:22.4365964+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:38:39.0812048+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:41:28.9636839+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:41:30.8151013+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:41:33.3470712+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:41:35.5969895+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:41:54.7851947+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:42:21.6423457+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:43:59.9410037+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:44:02.0012797+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:44:04.1962437+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:44:06.1448373+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 5

```
smooth-presenter-frames.log: 2026-11-30T11:41:54.7851947+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:42:21.6423457+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:43:59.9410037+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:44:02.0012797+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:44:04.1962437+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:44:06.1448373+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:44:26.8615674+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:44:51.9099315+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T11:46:17.9390400+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:46:19.7664020+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T11:46:22.2316141+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T11:46:24.1875364+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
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

- Events: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\CAPTURE_EVENTS.txt`
- Final scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-final.txt`
- Final smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-final-smooth_life.txt`
- Trial 1 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial1-checker-hwnd.png`
- Trial 1 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial1-flat-hwnd.png`
- Trial 1 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial1.txt`
- Trial 1 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial1-smooth_life.txt`
- Trial 2 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial2-checker-hwnd.png`
- Trial 2 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial2-flat-hwnd.png`
- Trial 2 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial2.txt`
- Trial 2 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial2-smooth_life.txt`
- Trial 3 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial3-checker-hwnd.png`
- Trial 3 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial3-flat-hwnd.png`
- Trial 3 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial3.txt`
- Trial 3 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial3-smooth_life.txt`
- Trial 4 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial4-checker-hwnd.png`
- Trial 4 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial4-flat-hwnd.png`
- Trial 4 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial4.txt`
- Trial 4 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial4-smooth_life.txt`
- Trial 5 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial5-checker-hwnd.png`
- Trial 5 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\trial5-flat-hwnd.png`
- Trial 5 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial5.txt`
- Trial 5 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r7-failseq\scraped-trial5-smooth_life.txt`

Diagnostic only -- no REPORT pack frames; media not pushed.

