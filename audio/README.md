# Rave music

Source tracks supplied by the project owner, generated separately.

| In-game file | Source | Length | Notes |
|---|---|---:|---|
| `sunrise-trance-01.ogg` | `Sunrise Trance 1.mp3` | 186.9 s | trailing silence trimmed, -4 dB |
| `sunrise-trance-02.ogg` | `Sunrise Trance 2.mp3` | 183.8 s | trailing silence trimmed, -4 dB |
| `hardhouse-folk-01.ogg` | `Hardhouse Folk 1.mp3` | 156.6 s | trailing silence trimmed, -4 dB |
| `hardhouse-folk-02.ogg` | `Hardhouse Folk 2.mp3` | 176.95 s | trailing silence trimmed, -4 dB |
| `get-cracking.ogg` | `Get Cracking.mp3` | 214.4 s | no trim needed, no gain (already ~-14.9 LUFS) |
| `morale-will-be-raised.ogg` | `Morale Will Be Raised.mp3` | 219.96 s | no trim needed, no gain (already ~-14.4 LUFS) |

All are 44.1 kHz stereo Vorbis, q6. Peak levels are about -3 dB, mean -16.5 dB.
The two newest tracks were already at the same integrated loudness as the
existing set, so they were encoded without an extra gain change.

The event target is 180 s, so either track covers the full event; the plugin
should fade out around the end rather than hard-cut.

## Adding more tracks

```bash
ffmpeg -i "New Track.mp3" -t <trimmed-length> -af "volume=-4dB" \
  -c:a libvorbis -q:a 6 -ar 44100 -ac 2 new-track.ogg
```

Trim trailing silence first (`silencedetect`), then add the file to
`tracks.json`.
