# Rave music

Source tracks supplied by the project owner, generated separately.

| In-game file | Source | Length | Notes |
|---|---|---:|---|
| `sunrise-trance-01.ogg` | `Sunrise Trance 1.mp3` | 186.9 s | re-normalized to -10.5 LUFS |
| `sunrise-trance-02.ogg` | `Sunrise Trance 2.mp3` | 183.8 s | re-normalized to -10.5 LUFS |
| `get-cracking.ogg` | `Get Cracking.mp3` | 214.4 s | re-normalized to -10.5 LUFS |
| `morale-will-be-raised.ogg` | `Morale Will Be Raised.mp3` | 220.0 s | re-normalized to -10.5 LUFS |
| `eggscelent.ogg` | `Eggscelent.mp3` | 229.9 s | re-normalized to -10.5 LUFS |
| `work.ogg` | `Work.mp3` | 243.2 s | re-normalized to -10.5 LUFS |
| `i-dream-of-eggs.ogg` | `I Dream of Eggs.mp3` | 283.5 s | re-normalized to -10.5 LUFS |

All are 44.1 kHz stereo Vorbis, q6. The shipped OGGs were re-normalized to
**-10.5 LUFS** integrated with a **-1.5 dBTP** ceiling (measured -9.8 to -11.1
LUFS, true peaks -0.8 to -1.0 dBFS). This is roughly 3-5 dB louder than the
original -13.3 to -14.9 LUFS set.

The event target is 180 s, so either track covers the full event; the plugin
should fade out around the end rather than hard-cut.

## Adding more tracks

```bash
ffmpeg -i "New Track.mp3" -vn -t <trimmed-length> \
  -af "loudnorm=I=-10.5:TP=-1.5:LRA=11" \
  -c:a libvorbis -q:a 6 -ar 44100 -ac 2 new-track.ogg
```

Always pass `-vn`. Suno (and some other generators) embed cover art, and
without `-vn` that artwork becomes a Theora video stream inside the .ogg.
Unity's OGG Vorbis loader then fails with "music decode failed" and the track
is silent.

Trim trailing silence first (`silencedetect`), then add the file to
`tracks.json`.
