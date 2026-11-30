# Changelog

## 1.2.0

- Added iridescent soap bubbles that fill the main chamber, drift down and pop
  on contact with the world, players or items.
- Added `Rave/Bubbles` (on/off) and `Rave/BubbleRate` (bubbles per second,
  default 20, range 0-80) so the effect can be reduced or disabled on slower
  GPUs.
- Rave music now stops when the player returns to the main menu or leaves the
  level, instead of continuing over the menu.

## 1.1.0

- Added a **RAVE** station to the boombox radio, carrying the same seven-track
  rotation. The station is appended after the game's stations and stays in sync
  across players.
- Custom Radio compatibility: when `khovanet-Custom_Radio` is installed, the
  RAVE station is added to its station list through an additive hook rather than
  replacing its patches. Tested against Custom Radio 0.1.2.

## 1.0.3

- Fixed music tracks that silently failed to play. Two tracks generated with
  Suno carried embedded cover art, and converting them to Ogg kept that artwork
  as a video stream inside the file, so Unity's audio loader rejected them. All
  bundled tracks are now audio-only Vorbis.
- Refreshed the rotation with Suno tracks: Hardhouse Folk 1 and 2 were replaced
  by Eggscelent, Work, and I Dream of Eggs. The rotation is now seven tracks.

## 1.0.2

- Fixed the listing banner: pinned the image URL so the CDN serves the new art.

## 1.0.1

- New release art: updated icon and banner.

## 1.0.0

- Dance break added to the random world-event rotation, plus a `DANCEBREAK`
  console command.
- Blackout with automatic light restore.
- Eight glowing necklaces and eight throwable glowsticks in eight colours.
- Room-sign light show and red/blue police alternation on golf-cart roof bars.
- Egg-scanner laser show.
- Six-track music rotation with crossfades, following the in-game music volume.
