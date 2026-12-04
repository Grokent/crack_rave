# CRACK Rave

A standalone BepInEx 5 / Harmony plugin that adds a **dance break** to CRACK: the
lights cut, glowing necklaces and glowsticks come out, the room signs and golf
carts start strobing, the egg scanner throws a laser show, iridescent bubbles fill
the room, and a seven-track rotation takes over the music. The same rotation is
also available as a **RAVE** station on the boombox.

![CRACK Rave](docs/images/crack-rave-banner.webp)

## ⚠️ Disclaimer

This project is **100% vibe coded** and **100% the product of AI use**. It is an
unofficial fan mod. I make **no claims of ownership** over CRACK, its code,
assets, names, or anything derived from it. **All credit and all rights belong to
Rafoli.** If you own the game, you are welcome to use this mod for private play.
No game code or game asset files are redistributed here.

## What happens

The rave is a regular world event, so it can appear in the event rotation on its
own. It also registers itself in the console help list, and can be started on
demand with the console command **`DANCEBREAK`** from an in-game computer.

When it runs:

- the lights cut for the duration (a full blackout),
- eight glowing necklaces appear on a table beside the pizza table, also casting coloured
  light and volumetric glow,
- eight glowsticks in eight colours spawn for players to pick up and throw, each casting
  bright coloured light and a matching volumetric glow,
- room signs chase and pulse, and golf-cart roof bars alternate red and blue,
- the egg scanner sweeps the room and projects a rotating laser show,
- iridescent bubbles fill the main chamber and pop when they hit anything,
- the game's music is muted and a seven-track rave rotation plays instead,
- everything is cleaned up and the lights come back when the event ends.

The event is server-authoritative: the host spawns everything and syncs it, and
each client drives its own light show and music from that state. Every player in
a session should have the same version installed.

## Boombox station

The same seven tracks are also available as a **RAVE** station on the boombox
radio, after the game's stations. The station plays the tracks in a fixed order
and keeps every player on the same point in the playlist.

It is compatible with [Custom Radio](https://thunderstore.io/c/crack/p/khovanet/Custom_Radio/):
when that mod is installed, RAVE is added after its stations using its own
station list instead of replacing or overriding it. It has been tested against
Khovanet's Custom Radio 0.1.2. Players who want to hear the station should have
this mod installed; the event itself is unaffected.

## Install

### Recommended: Thunderstore

Install from the [CRACK Rave listing](https://thunderstore.io/c/crack/p/Grokent/Crack_Rave/)
with r2modman or Gale. BepInEx is pulled in automatically from the BepInExPack
dependency.

### Manual

1. Install [BepInEx 5.4.23 x64](https://thunderstore.io/c/crack/p/BepInEx/BepInExPack/)
   into the game folder.
2. Copy `BepInEx/plugins/CrackRave/` into the same folder.
3. Start the game once so the config file is created.

## Configuration

`BepInEx/config/Grokent.CrackRave.cfg`, created on first launch:

| Setting | Default | What it does |
|---|---|---|
| `Rave/DurationSeconds` | `360` | Event length in seconds. |
| `Rave/Glowsticks` | `8` | Number of glowsticks to spawn. |
| `Rave/Blackout` | `true` | Cut the lights for the event. |
| `Rave/MusicVolume` | `0.65` | Trim on top of the game's music/master volume settings. |
| `Rave/ThrowMultiplier` | `3` | Glowstick throw velocity multiplier. |
| `Rave/GlowTrails` | `true` | Coloured trail behind a thrown glowstick. |
| `Rave/TrailThickness` | `0.09` | Thickness of each trail strand. |
| `Rave/SignLightShow` | `true` | Animate the room signs. |
| `Rave/CartPoliceLights` | `true` | Red/blue police alternation on the golf-cart roof bars. |
| `Rave/Bubbles` | `true` | Iridescent bubbles fill the chamber and pop on contact. |
| `Rave/BubbleRate` | `20` | Bubbles emitted per second (0–80). Lower for slower GPUs; `0` disables them. |
| `Radio/RaveStation` | `true` | Add a RAVE station to the boombox radio. |
| `Debug/VerboseLogging` | `false` | Extra diagnostics in the BepInEx log. |
| `Debug/EnableTestHotkeys` | `false` | Development only: F10 starts the event, F9 ends it. Leave off in normal play. |

The rave volume follows the in-game music and master volume sliders, so a player
who has music at 50% hears the dance break at 50% as well.

## Building

```bash
./setup.sh     # one-time: fetch the project-local .NET SDK and BepInEx
./build.sh     # build the DLL
./deploy.sh    # copy the DLL and music into the game folder
```

The project expects the game at `~/.local/share/Steam/steamapps/common/CRACK`
(override with `GAME_DIR=...`).

## License and credits

The plugin's own code is MIT licensed (see `LICENSE`). BepInEx and Harmony are
compile-time references and are not redistributed in this repository; see
`THIRD_PARTY_NOTICES.md`.

CRACK and all related content are © Rafoli. This is an unofficial, fan-made,
**AI-generated** mod with no affiliation with or endorsement from Rafoli. All
rights to the game and its assets remain with them.

Built with [BepInEx](https://github.com/BepInEx/BepInEx) and
[Harmony](https://github.com/pardeike/Harmony).

Repository: <https://github.com/Grokent/crack_rave>
