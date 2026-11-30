# R8 fail-sequence diagnostic SUMMARY

**Tip:** `564f84aa15efe904040f324de49c44bf67fa315e`
**Host:** FENRIR-STUDIO / PalaceOrganizeTest-5E1F
**RepoRoot:** `C:\Users\iadag\wkspaces\Palace-215-564f84a`
**DataDir:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc`
**OutDir:** `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq`
**Trials:** 5 (min dwell 90s, no touch until MarkArmed)
**Captured:** 2026-11-30 08:17:16 America/New_York

## Phase A / B

| Check | Result |
|-------|--------|
| Phase A persisted Smooth ON | on |
| Phase B Smooth readback (no toggle) | on |
| Phase B TglSmoothPresenter toggles | 0 |

## Per-trial HUD / RGB / black? / smooth_life

| Trial | Checker HUD | Checker RGB | Checker black? | Flat HUD | Flat RGB | Flat black? | Flat near 67,135,203? | Flat verdict | smooth_life Restart | smooth_life Unloaded | decode exits | decode stalls | decode exits | decode stalls |
|------:|-------------|-------------|----------------|----------|----------|-------------|----------------------|--------------|---------------------:|---------------------:|--------------|---------------|--------------|---------------|
| 1 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True | 2xcanceled | 1 |
| 2 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True | 2xcanceled | 1 |
| 3 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True | 3xcanceled,1xstale_after_decode | 2 |
| 4 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True | 4xcanceled,1xstale_after_decode | 2 |
| 5 | 19% | 163,161,159 | False | 297% | 67,135,204 | False | True | ARMED | True | True | 6xcanceled,1xstale_after_decode | 2 |

## smooth_life key lines (restart path)

### Trial 1

```
smooth-presenter-frames.log: 2026-11-30T13:06:25.9508319+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:06:52.9082121+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:08:02.2858431+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:08:18.5924864+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:08:20.1825046+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:08:21.6181671+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 2

```
smooth-presenter-frames.log: 2026-11-30T13:06:25.9508319+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:06:52.9082121+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:08:02.2858431+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:08:18.5924864+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:08:20.1825046+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:08:21.6181671+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:08:35.2797726+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:09:01.6880875+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:10:09.9825351+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:10:26.4599308+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:10:28.4651272+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:10:30.2666810+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 3

```
smooth-presenter-frames.log: 2026-11-30T13:08:35.2797726+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:09:01.6880875+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:10:09.9825351+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:10:26.4599308+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:10:28.4651272+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:10:30.2666810+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:10:44.0522145+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:11:29.0150862+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:12:16.7257743+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:12:32.9830077+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:12:34.9141924+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:12:36.3303146+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 4

```
smooth-presenter-frames.log: 2026-11-30T13:10:44.0522145+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:11:29.0150862+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:12:16.7257743+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:12:32.9830077+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:12:34.9141924+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:12:36.3303146+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:12:50.0118344+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:13:15.6568669+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:14:24.4726154+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:14:41.1077644+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:14:43.2201048+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:14:44.9712006+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

### Trial 5

```
smooth-presenter-frames.log: 2026-11-30T13:12:50.0118344+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:13:15.6568669+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:14:24.4726154+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:14:41.1077644+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:14:43.2201048+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:14:44.9712006+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:14:58.9144585+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:15:26.9590642+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\checker-10000x6400.png
smooth-presenter-frames.log: 2026-11-30T13:16:34.4108801+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
smooth-presenter-frames.log: 2026-11-30T13:16:51.4735610+00:00 note=smooth_life Restart gallery sessionLive=True phase=Arming presenter=False path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:16:53.2661252+00:00 note=smooth_life MarkArmed phase=Armed path=C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc\flat-67-135-203-640x360.png
smooth-presenter-frames.log: 2026-11-30T13:16:55.2791874+00:00 note=smooth_life Unloaded galleryBound=False sessionLive=False phase=Idle presenter=False
```

## Sequence

1. Phase A: Settings Viewer, TglSmoothPresenter ON, kill process.
2. Phase B: relaunch; read Smooth ON; do not toggle.
3. Open checker-10000x6400 in new GalleryWindow; wait HUD; HWND PrintWindow center RGB.
4. Close checker; open flat-67-135-203 SEPARATE GalleryWindow.
5. Poll flat HUD ~20-30s; HWND shot; sample center vs 67,135,203; record armed (>=5%) or black.
6. Close flat; repeat (checker already closed; zero Smooth toggles).
7. Scrape smooth-presenter-frames.log + smooth-diligent-debug-*.log; emphasize smooth_life into scraped-*-smooth_life.txt.

## Artifacts

- Events: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\CAPTURE_EVENTS.txt`
- Final scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-final.txt`
- Final smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-final-smooth_life.txt`
- Trial 1 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial1-checker-hwnd.png`
- Trial 1 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial1-flat-hwnd.png`
- Trial 1 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial1.txt`
- Trial 1 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial1-smooth_life.txt`
- Trial 2 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial2-checker-hwnd.png`
- Trial 2 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial2-flat-hwnd.png`
- Trial 2 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial2.txt`
- Trial 2 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial2-smooth_life.txt`
- Trial 3 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial3-checker-hwnd.png`
- Trial 3 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial3-flat-hwnd.png`
- Trial 3 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial3.txt`
- Trial 3 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial3-smooth_life.txt`
- Trial 4 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial4-checker-hwnd.png`
- Trial 4 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial4-flat-hwnd.png`
- Trial 4 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial4.txt`
- Trial 4 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial4-smooth_life.txt`
- Trial 5 checker: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial5-checker-hwnd.png`
- Trial 5 flat: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\trial5-flat-hwnd.png`
- Trial 5 scrape: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial5.txt`
- Trial 5 smooth_life: `C:\Users\iadag\wkspaces\_fenrir\media\pr-smooth-c-0.3.129\logs-r8-failseq\scraped-trial5-smooth_life.txt`

Diagnostic only -- no REPORT pack frames; media not pushed.

