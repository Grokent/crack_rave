# Glowstick art

Modeled and rendered in Blender 4.5. The glowing tube is a solid glossy emissive
rod with dark end caps and a hang loop.

## Dimensions

- Total length: ~0.66 m
- Tube diameter: ~66 mm
- Tube section: 0.56 m
- Caps: 52 mm long, 74 mm diameter
- Hang loop: 52 mm outer diameter

This is intentionally oversized, roughly tool-handle/baton size.

## Colors

| Name | Emission color (linear) |
|---|---|
| cyan | (0.00, 0.85, 1.00) |
| magenta | (1.00, 0.05, 0.75) |
| lime | (0.25, 1.00, 0.05) |
| orange | (1.00, 0.25, 0.02) |
| yellow | (1.00, 0.85, 0.02) |
| red | (1.00, 0.02, 0.03) |
| blue | (0.05, 0.25, 1.00) |
| violet | (0.55, 0.05, 1.00) |

Each stick also carries a colored point light (no shadows) so it can light the
floor and nearby geometry.

## Files

- `render_glowsticks.py` — scene/model/render script
- `model/glowsticks.blend` — editable scene
- `model/glowstick.glb` — single-stick GLB
- `model/glowstick.obj` / `.mtl` — single-stick OBJ
- `renders/glowsticks-lineup-1920.png` — all eight, full frame
- `renders/glowsticks-lineup-crop.png` — tighter lineup crop
- `renders/glowstick-hero-1024.png` — magenta hero shot
- `renders/glowstick-colors-contact.png` — labeled color sheet
- `icons/glowstick-<color>.png` — transparent 512px icons

## Re-render

```bash
blender -b -P art/render_glowsticks.py
```

The script writes into `art/renders`, `art/icons`, and `art/model`.

## Release art (Thunderstore icon + GitHub banner)

> **Note:** the shipped icon and banner are the final generated images supplied
> for the release. The scripts below are the earlier procedural composite — they
> are kept for reference and will overwrite the shipped art if run.


`render_floor_stick.py` renders one green stick on the floor (`renders/glowstick-green-floor.png`)
with a low camera angle, so it keeps its foreshortening instead of looking like a
flat sticker. `make_release_art.py` composites the release art from that render
and `base/rave-hall-base.png`: blackout, green glow necklace on the egg crown,
green laser fan from the walls, smoke, and the floor glowstick.

```bash
blender -b -P art/render_floor_stick.py
python3 art/make_release_art.py
```

Outputs: `thunderstore/icon.png` (256x256), `thunderstore/candidates/crack-rave-banner-1920.png`,
`docs/images/crack-rave-banner.webp`, `docs/images/crack-rave-cover.png`.
