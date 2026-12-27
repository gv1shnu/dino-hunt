# How the v0.1 demo video was made

The finished video and its raw recordings aren't in Git. The scripts read and write `/tmp/dino-video`; set `DINO_VIDEO` to use
another folder. They need macOS, `ffmpeg`, and Python with `numpy` and `Pillow`.

1. Make a Mac build that can film itself: copy `TmpAuto.cs` into `Assets/DinoHunt/Scripts/View/` and `TmpBuild.cs` into
   `Assets/DinoHunt/Editor/`, run `TmpBuild.Mac`, then delete both. Never commit them there.
2. `rec.sh <name> ...` records one match to `rec/<name>/`, without playing any sound. `TmpAuto.cs` reads the other arguments.
3. `python cut.py v2.py` cuts the recordings together and adds the words and the music. `v2.py` is the list of cuts, and
   `music.py` makes the music from scratch. `v2.py` names v0.1 recordings that are gone, so a new video needs a new list.
4. `TmpThumb.cs` (used like `TmpAuto.cs`, with `-thumb`) takes pictures of a posed raptor, and `thumb.py` makes the thumbnail.
