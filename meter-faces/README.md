# RetroMeter meter faces

**Creator:** Sina Jahanbakhsh

Replacement skins for the 38 mm VU meters: scale 0-100 % (major tick every 10, minor every 2, red zone 80-100) and label plates CPU / GPU / RAM.

- `classic/` (ivory) and `navy/` (like the original): `cpu|gpu|ram-scale.svg` (38 x 25 mm) and `-label.svg` (38 x 14.85 mm + dome). True mm size, all text converted to outlines.
- Each SVG has a group `artwork` (colour bleeds 1 mm past the edge) and `cut-line` (grey 0.08 mm hairline: outer edge, pivot notch, 2.3 mm holes, half-round notches).
- `retrometer-faces-A4.pdf`: 2 A4 pages (classic, navy), each with 3 copies of every part at 1:1, crop marks and 12 mm margins. Also as single-page `retrometer-faces-A4-classic.pdf` / `-navy.pdf` (and SVGs). Print at 100 % / Actual size, then check the 50 mm bar.
- `preview-assembled.png`: how the meters look assembled.

Geometry (measured from photos): needle pivot assumed at x=19, y=28.5 mm in scale-plate coords (3.5 mm below its bottom edge, under the label dome), swing +/-35 deg, scale arc radius 21 mm.
Set the real 0 % and 100 % needle positions with the firmware calibration so the needle lands on the 0 and 100 ticks.

Regenerate: `pip install fonttools cairosvg`, put Barlow Condensed Medium/SemiBold/Bold (OFL) as BC-Medium.ttf / BC-SemiBold.ttf / BC-Bold.ttf in a folder, then `python3 src/make_faces.py FONT_DIR OUT_DIR`.

## One-page sheet: faces + panel labels
`retrometer-A4-faces-and-labels.pdf` (and .svg): one A4 page in the classic style with 2 sets of CPU/GPU/RAM faces, DISK and PWR LED-box fronts (20 x 10 mm, text centred, 2 of each), ON/OFF labels (14 x 8 mm, 2 of each) and a "Sina RetroMETER" brand plate (56 x 16 mm, 2 copies). Same rules: 100 % / Actual size, check the 50 mm bar.
