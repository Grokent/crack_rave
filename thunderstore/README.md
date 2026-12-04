# CRACK Rave

![CRACK Rave](https://raw.githubusercontent.com/Grokent/crack_rave/ac06872/docs/images/crack-rave-banner.webp)

## What it does

Adds a **dance break** to CRACK. The event joins the normal world-event rotation,
and can also be started on demand with the console command **`DANCEBREAK`** from
an in-game computer.

- Cuts the lights for the duration, then restores them.
- Puts eight glowing necklaces on a table beside the pizza table.
- Spawns eight pickupable, throwable glowsticks in eight colours, each with a
  coloured light and an optional motion trail.
- Runs a room-sign light show and turns the golf-cart roof bars into red/blue
  police lights.
- Sweeps the egg scanner around the room with a rotating laser show.
- Drifts iridescent soap bubbles through the main chamber; they pop on contact.
- Mutes the game music and plays a seven-track dance-break rotation instead, with
  crossfades between tracks.
- Adds a **RAVE** station to the boombox radio with the same rotation, after the
  game's stations.

The event is server-authoritative and works in co-op. Every player should have
the same version installed.

## Configuration

`BepInEx/config/Grokent.CrackRave.cfg` covers the event duration, glowstick
count, blackout, music trim, throw strength, trails, sign and cart light shows,
and the bubble effect. The dance-break music follows the in-game music and
master volume sliders.

The bubble effect is client-side, so each player can tune it independently:

- `Rave/Bubbles` (default `true`) turns the effect on or off.
- `Rave/BubbleRate` (default `20`, range `0–80`) sets bubbles per second. Lower
  it on slower GPUs; `0` also disables the effect.

## Compatibility

- Works alongside Khovanet's **Custom Radio** (tested against `0.1.2`). The RAVE
  station is appended after that mod's stations using its own station list,
  rather than replacing or overriding its handling.

## Notes

- Requires BepInEx 5.4.23 x64 (installed automatically by the mod manager).
- All seven music tracks are included in the package.

## AI use disclosure

This project is **100% vibe coded and 100% the product of AI use**. It is an
unofficial fan mod and is tagged as AI-generated.

All credit for CRACK, its code and its assets belongs to **Rafoli**. This mod
redistributes no game code or game assets and has no affiliation with or
endorsement from Rafoli.
