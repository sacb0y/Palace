# Palace PR #215 Smooth GalleryWindow — Studio pack (0.3.129) Round 4

**Status:** DRAFT · dark-only (Isiac) · FENRIR-STUDIO · identity `PalaceOrganizeTest-5E1F`
**Tip:** `f7139f398c2595de3961560c10b1e733e23e47e1` (CI green; CoarseLevel-0 tiles from Working + present-before-reveal)
**Host:** 150% DPI · HWND PrintWindow · all `winapp ui` with `-w <HWND>` (no Auto-selected HWND)
**Theme:** Palace `CmbTheme` Dark only · OS Apps/System light theme untouched
**Data:** `C:\Users\iadag\AppData\Local\Temp\palace-agent-data-215-prc` / SFW `C:\Users\iadag\AppData\Local\Temp\palace-sfw-215-prc` (LocalState `palace-data` junction)

## Round 4 order

1. Harness: every input uses `-w <HWND>` (reject Auto-selected).
2. Build tip f7139f3 5E1F Release x64 + register.
3. Recapture **07** (no Smooth toggle), **08** (tile fix + pixel sample vs flat 67,135,203), **04** beside 08.

## Frames (dark)

| # | File | MD5 | Notes |
|---|------|-----|-------|
| 01 | 01-smooth-on-fit-info-closed-dark-150.png | 839d20ca87318e96a20ba49e14dd3471 | keeper |
| 02 | 02-smooth-on-fit-info-open-dark-150.png | 07b53528b00d1e595d69f58a1d3b11a8 | keeper |
| 03a | 03a-smooth-on-1to1-100-dark-150.png | ebea8f24721a923f31cafbc0b05f1807 | keeper |
| 03b | 03b-smooth-on-12x-grid-dark-150.png | 0c4da6dc3d5a402207d73470151bcf49 | keeper |
| 04 | 04-smooth-off-legacy-still-dark-150.png | b03f2ff12b8d597f64dd730e1f4ac11b | R4 beside 08; Smooth OFF; same flat asset |
| 05 | 05-smooth-on-gif-legacy-dark-150.png | 57791e3987fe2715f3c22b3d501247fa | keeper |
| 06 | 06-smooth-on-video-legacy-dark-150.png | 2ef0ef085b49153fdf04d7c5bc61855d | keeper |
| 07 | 07-smooth-on-rapid-page-dark-150.png | 0aa0f41d436eb1d3f0e9b3226abc0a99 | R4; rapid settle; **no Smooth toggle**; HUD 19%; Info on |
| 08 | 08-gif-to-still-smooth-hud-dark-150.png | d62de1819a11a55152b6756d26e222b4 | R4; flat CoarseLevel-0 Smooth ON; HUD 297% |

## Pixel samples (center 25x25 mean) vs flat RGB(67,135,203)

| Frame | Center RGB | Delta | Verdict |
|-------|------------|-------|---------|
| 08 Smooth ON | 67,135,204 | (0,0,1) | PASS near flat |
| 04 Smooth OFF | 67,135,203 | (0,0,0) | PASS exact |

## Parity checklist (honest)

| Key | Result |
|-----|--------|
| apply-gallery-scaling-fit-dark | PASS (01 keeper) |
| gallery-smooth-on-fit-dark | PASS (01) |
| hud-info-dark | PASS (01/02 keepers) |
| histogram-gamut-smooth-dark | PASS (02) |
| one-to-one-100-dark | PASS (03a) |
| twelve-x-grid-dark | PASS (03b) |
| smooth-off-legacy-still-dark | PASS 04 sample RGB=67,135,203 |
| gif-smooth-on-legacy-dark | PASS (05) |
| video-smooth-on-legacy-dark | PASS (06) |
| rapid-page-settle-no-toggle-dark | PASS 07 HUD%=19% no Smooth toggle during settle |
| gif-to-still-smooth-hud-dark | PASS 08 HUD%=297% sample RGB=67,135,204 near flat 67,135,203 (tile fix) |
| tile-fix-flat-sample | PASS 08 center near 67,135,203 |
| dark-hud-fill-dark | PASS dark-only pack |
| light-gallery-frames | N/A (Isiac dark-by-design; light Gallery frames not opened) |

## Notes

- **07:** Smooth armed from settings before open; no OFF/ON rebind during rapid Next/Prev settle.
- **08:** Flat `flat-67-135-203-640x360.png` opened with Smooth ON after settings rebind (not during 07). Center sample ΔB=1 vs fixture.
- **04:** Same gallery HWND after Smooth OFF; legacy `ImgGalleryWindowContent` path; exact fixture RGB.
- Light theme Gallery evidence remains N/A per Isiac dark-by-design.
