# Rave music

Source tracks supplied by the project owner, generated separately.

| In-game file | Source | Length | Notes |
|---|---|---:|---|
| `sunrise-trance-01.ogg` | `Sunrise Trance 1.mp3` | 186.9 s | trailing silence trimmed, -4 dB |
| `sunrise-trance-02.ogg` | `Sunrise Trance 2.mp3` | 183.8 s | trailing silence trimmed, -4 dB |
| `get-cracking.ogg` | `Get Cracking.mp3` | 214.4 s | no trim needed, no gain (already ~-14.9 LUFS) |
| `morale-will-be-raised.ogg` | `Morale Will Be Raised.mp3` | 219.96 s | no trim needed, no gain (already ~-14.4 LUFS) |
| `eggscelent.ogg` | `Eggscelent.mp3` | 229.88 s | no trim needed, no gain (already ~-13.6 LUFS) |
| `work.ogg` | `Work.mp3` | 243.2 s | no trim needed, no gain (already ~-13.3 LUFS) |
| `i-dream-of-eggs.ogg` | `I Dream of Eggs.mp3` | 283.44 s | no trim needed, no gain (already ~-13.3 LUFS) |

All are 44.1 kHz stereo Vorbis, q6. Peak levels are about -3 dB, mean -16.5 dB.
The two newest tracks were already at the same integrated loudness as the
existing set, so they were encoded without an extra gain change.

The event target is 180 s, so either track covers the full event; the plugin
should fade out around the end rather than hard-cut.

## Adding more tracks

```bash
ffmpeg -i "New Track.mp3" -vn -t <trimmed-length> -af "volume=-4dB" \
  -c:a libvorbis -q:a 6 -ar 44100 -ac 2 new-track.ogg
```

Always pass `-vn`. Suno (and some other generators) embed cover art, and
without `-vn` that artwork becomes a Theora video stream inside the .ogg.
Unity's OGG Vorbis loader then fails with "music decode failed" and the track
is silent.

Trim trailing silence first (`silencedetect`), then add the file to
`tracks.json`.
