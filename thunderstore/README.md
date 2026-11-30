# CRACK Rave

Adds a **dance break** to CRACK. The event joins the normal world-event rotation,
and can also be started on demand with the console command **`DANCEBREAK`** from
an in-game computer.

![CRACK Rave](https://raw.githubusercontent.com/Grokent/crack_rave/ac06872/docs/images/crack-rave-banner.webp)

## What it does

- Cuts the lights for the duration, then restores them.
- Puts eight glowing necklaces on a table beside the pizza table.
- Spawns eight pickupable, throwable glowsticks in eight colours, each with a
  coloured light and an optional motion trail.
- Runs a room-sign light show and turns the golf-cart roof bars into red/blue
  police lights.
- Sweeps the egg scanner around the room with a rotating laser show.
- Drifts iridescent soap bubbles through the main chamber; they pop on contact.

## Performance

The bubble effect is client-side and can be tuned in
`BepInEx/config/Grokent.CrackRave.cfg`:

- `Rave/Bubbles = false` turns it off entirely.
- `Rave/BubbleRate` controls bubbles per second (default `20`, range `0–80`).
  Lower it on slower GPUs; `0` behaves like disabling the effect.
- Mutes the game music and plays a seven-track dance-break rotation instead, with
  crossfades between tracks.
- Adds a **RAVE** station to the boombox radio with the same rotation, after the
  game's stations. It coexists with Khovanet's Custom Radio instead of overriding
  it (tested against Custom Radio 0.1.2).

The event is server-authoritative and works in co-op. Every player should have
the same version installed.

## Configuration

`BepInEx/config/Grokent.CrackRave.cfg` covers duration, glowstick count, whether
the lights cut, music trim, throw strength, trails, sign and cart light shows.
The dance-break music follows the in-game music and master volume sliders.

## Notes

- Requires BepInEx 5.4.23 x64 (installed automatically by the mod manager).
- All seven music tracks are included in the package.
- The event is server-authoritative; install it on the host, and every client
  should have the same version.

## AI use disclosure

This project is **100% vibe coded and 100% the product of AI use**. It is an
unofficial fan mod and is tagged as AI-generated.

All credit for CRACK, its code and its assets belongs to **Rafoli**. This mod
redistributes no game code or game assets and has no affiliation with or
endorsement from Rafoli.
