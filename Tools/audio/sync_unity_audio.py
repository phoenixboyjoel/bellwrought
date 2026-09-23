#!/usr/bin/env python
"""Tools/audio/sync_unity_audio.py - write the .meta files and AudioCueLibrary.asset that match Audio/Generated/manifest.json.

Run after Tools/audio/synth_sfx.py:
    uv run --python 3.13 python Tools/audio/sync_unity_audio.py [--check]

WHY THIS EXISTS, AND WHAT IT IS NOT.
`Scripts/UI/Editor/AudioLibraryGenerator.cs` is and remains the source of truth: it is a [ContentGenerator(100)] and
`Tools/regenerate_unity_content.ps1` runs it. But it needs the Unity editor, and Wave H's lanes are forbidden from
opening one (one editor, many lanes - R-070). Without this script a cue can be synthesised, measured and committed and
STILL be missing from `AudioCueLibrary.asset` at HEAD, which is precisely the state Wave H found: eleven authored
Morrowfang cue ids, zero of them in the library, every tell falling through to telegraph.generic.

So this writes exactly what the editor generator would write, offline:
  * a `.meta` for every generated WAV that lacks one, with a deterministic GUID derived from the file name (so a
    re-run is idempotent and two machines agree);
  * importer settings that match `GeneratedAudioImportRules`: PCM + DecompressOnLoad for the short cues so transients
    are not Vorbis-smeared, Vorbis + Streaming for the beds and themes (over 1 MiB), and `normalize: 0` EVERYWHERE -
    see below;
  * `Assets/Bellwrought/Audio/AudioCueLibrary.asset`, sorted by id exactly as the generator sorts it.

`--check` exits 1 instead of writing when anything is out of date; that is what CI and the EditMode test want.

ON `normalize`. Unity's AudioImporter has a `normalize` flag that goes with `forceToMono`, and every .meta in this
folder carried `normalize: 1` because that is Unity's default. The generator authors a ~20 dB loudness ladder INTO the
files (synth_sfx.py: a menu move at -24 dBFS, a Weapon Art at -4), so a re-normalise to full scale on import would
flatten the whole ladder and make a light tap as loud as a Break. Unity is documented to apply it only when it
actually downmixes (channels > 1) and these files are already mono, so it is most likely inert - but "most likely
inert" is not a thing to leave under a mix. It is now explicitly off, here and in the postprocessor.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
GENERATED = REPO / "Assets" / "Bellwrought" / "Audio" / "Generated"
LIBRARY = REPO / "Assets" / "Bellwrought" / "Audio" / "AudioCueLibrary.asset"
# Bellwrought.Presentation::AudioCueLibrary - the MonoScript guid already in the committed asset.
LIBRARY_SCRIPT_GUID = "cce989a67a09be44f97a71a70381371d"
BUSES = ["Master", "Music", "Ambience", "Player", "Boss", "Weapons", "Impacts", "Telegraphs", "UI"]
# Over this size a cue is a bed or a theme: stream it and let Vorbis have it. The longest one-shot in the project is
# 3.25 s (~312 KiB), so nothing percussive can cross this line by accident.
STREAMING_BYTES = 1024 * 1024


def guid_for(name: str) -> str:
    return hashlib.md5(("bellwrought.audio/" + name).encode("utf-8")).hexdigest()


def meta_text(name: str, guid: str, streaming: bool) -> str:
    load_type = 2 if streaming else 0            # 0 DecompressOnLoad, 1 CompressedInMemory, 2 Streaming
    compression = 1 if streaming else 0          # 0 PCM, 1 Vorbis, 2 ADPCM
    quality = "0.7" if streaming else "1"
    preload = 0 if streaming else 1
    background = 1 if streaming else 0
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "AudioImporter:\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 8\n"
        "  defaultSettings:\n"
        "    serializedVersion: 2\n"
        f"    loadType: {load_type}\n"
        "    sampleRateSetting: 0\n"
        "    sampleRateOverride: 44100\n"
        f"    compressionFormat: {compression}\n"
        f"    quality: {quality}\n"
        "    conversionMode: 0\n"
        f"    preloadAudioData: {preload}\n"
        "  platformSettingOverrides: {}\n"
        "  forceToMono: 1\n"
        "  normalize: 0\n"
        f"  loadInBackground: {background}\n"
        "  ambisonic: 0\n"
        "  3D: 1\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def existing_guid(meta: Path) -> str | None:
    for line in meta.read_text(encoding="utf-8").splitlines():
        if line.startswith("guid: "):
            return line[6:].strip()
    return None


def library_text(cues: list[dict], guids: dict[str, str]) -> str:
    rows = sorted(cues, key=lambda c: c["id"])
    out = [
        "%YAML 1.1",
        "%TAG !u! tag:unity3d.com,2011:",
        "--- !u!114 &11400000",
        "MonoBehaviour:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        "  m_GameObject: {fileID: 0}",
        "  m_Enabled: 1",
        "  m_EditorHideFlags: 0",
        f"  m_Script: {{fileID: 11500000, guid: {LIBRARY_SCRIPT_GUID}, type: 3}}",
        "  m_Name: AudioCueLibrary",
        "  m_EditorClassIdentifier: Bellwrought.Presentation::Bellwrought.Presentation.AudioCueLibrary",
        "  cues:",
    ]
    for c in rows:
        out.append(f"  - id: {c['id']}")
        out.append(f"    bus: {BUSES.index(c['bus'])}")
        out.append("    clips:")
        for f in c["files"]:
            out.append(f"    - {{fileID: 8300000, guid: {guids[f]}, type: 3}}")
        out.append(f"    gainDb: {fmt(c['gainDb'])}")
        out.append(f"    gainJitterDb: {fmt(c['gainJitterDb'])}")
        out.append(f"    pitchJitterSemitones: {fmt(c['pitchJitterSemitones'])}")
        out.append(f"    maxVoices: {int(c['maxVoices'])}")
        out.append(f"    cooldownTicks: {int(c['cooldownTicks'])}")
        out.append(f"    loop: {1 if c.get('loop') else 0}")
    return "\n".join(out) + "\n"


def fmt(v: float) -> str:
    f = float(v)
    return str(int(f)) if f == int(f) else repr(round(f, 4))


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="Sync Unity audio metas + AudioCueLibrary.asset with the manifest")
    parser.add_argument("--check", action="store_true", help="report drift and exit 1 instead of writing")
    try:
        args = parser.parse_args(argv)
    except SystemExit:
        return 2
    manifest_path = GENERATED / "manifest.json"
    if not manifest_path.exists():
        print(f"ERROR no manifest at {manifest_path} (run Tools/audio/synth_sfx.py)", file=sys.stderr)
        return 2
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    cues = manifest["cues"]

    guids: dict[str, str] = {}
    stale: list[str] = []
    written = 0
    for c in cues:
        for name in c["files"]:
            wav = GENERATED / name
            if not wav.exists():
                print(f"ERROR manifest names a missing file: {name}", file=sys.stderr)
                return 2
            meta = GENERATED / (name + ".meta")
            guid = existing_guid(meta) if meta.exists() else guid_for(name)
            guids[name] = guid
            want = meta_text(name, guid, wav.stat().st_size > STREAMING_BYTES)
            if not meta.exists() or meta.read_text(encoding="utf-8") != want:
                stale.append(name + ".meta")
                if not args.check:
                    meta.write_text(want, encoding="utf-8", newline="\n")
                    written += 1

    want_library = library_text(cues, guids)
    library_stale = not LIBRARY.exists() or LIBRARY.read_text(encoding="utf-8") != want_library
    if library_stale:
        stale.append(LIBRARY.name)
        if not args.check:
            LIBRARY.write_text(want_library, encoding="utf-8", newline="\n")

    if args.check:
        if stale:
            print(f"STALE {len(stale)} file(s): " + ", ".join(stale[:8]) + (" ..." if len(stale) > 8 else ""), file=sys.stderr)
            return 1
        print(f"OK {len(cues)} cues, {len(guids)} clips, library up to date")
        return 0
    print(f"WROTE {written} meta file(s); library {'updated' if library_stale else 'unchanged'}: {len(cues)} cues, {len(guids)} clips")
    print(f"ARTIFACT {LIBRARY}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
