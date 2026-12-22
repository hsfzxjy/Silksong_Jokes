
"""Regenerate the fishing-region index from an installed Silksong scene catalog.

Requires UnityPy (tested with 1.25.4). The Architect VanillaObjects.cs argument
is the source corresponding to the pinned 3.52.11 adapter version. No game's
assets are copied or embedded; only native numeric map-zone membership is emitted.
"""
from __future__ import annotations

import argparse
import gc
import json
import re
import warnings
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

# These original boss objects are authored in additive scenes, whose
# CustomSceneManager is supplied by the parent gameplay room.
PARENT_SCENES = {
    "bone_05_boss": "bone_05",
    "ward_02_boss": "ward_02",
    "cog_dancers_boss": "cog_dancers",
    "bay_island_basement_boss": "bay_island_basement",
    "bonetown_boss": "bonetown",
    "greymoor_05_boss": "greymoor_05",
    "greymoor_08_mapper": "greymoor_08",
    "bone_east_08_boss_golem": "bone_east_08",
}


def normalize(name: str) -> str:
    return re.sub(r"\s*\((?:\d+|Clone)\)$", "", name, flags=re.I).strip().casefold()


def rosters(architect_objects: Path):
    normal = re.findall(r'\{ "([^"]+)", "([^"]+)", "([^"]+)" \}',
                        (ROOT / "src/FishingEnemyCatalog.cs").read_text(encoding="utf-8"))
    bosses = (ROOT / "src/FishingBossCatalog.cs").read_text(encoding="utf-8")
    rows = re.findall(r'\{ "([^"]+)", "([^"]*)" \}', bosses[:bosses.index("Verified")])
    native = re.findall(r'\{ "([^"]+)","([^"]+)","([^"]+)"',
                        bosses[bosses.index("SceneAdapters"):])
    sources = {name: (room, path) for name, room, path in native}
    reference = architect_objects.read_text(encoding="utf-8-sig")
    for name, ident in rows:
        if name in sources or name == "Double Moss Mother":
            continue
        match = re.search(r'AddEnemy\("[^"]+",\s*"' + re.escape(ident)
                          + r'",\s*\("([^"]+)",\s*"([^"]+)"\)', reference)
        if not match:
            raise ValueError("Missing original boss source: " + name)
        sources[name] = match.groups()
    return normal, rows, sources


def scan(scene_dir: Path, normal):
    import UnityPy
    UnityPy.config.FALLBACK_UNITY_VERSION = "6000.0.50f1"
    warnings.filterwarnings("ignore", category=UserWarning, module="UnityPy")
    aliases = defaultdict(set)
    for room, path, name in normal:
        aliases[normalize(path.split("/")[-1])].add(name)
        aliases[normalize(name)].add(name)

    found = defaultdict(set)
    zones = {}
    files = sorted(scene_dir.glob("*.bundle"))
    if not files:
        raise ValueError("No scene bundles found")
    for i, bundle in enumerate(files, 1):
        env = UnityPy.load(str(bundle))
        zone = None
        names = set()
        for obj in env.objects:
            if obj.type.name != "GameObject":
                continue
            try:
                go = obj.read()
            except Exception:
                continue
            name = normalize(go.m_Name)
            if name != "_scenemanager" and name not in aliases:
                continue
            for component in go.m_Component:
                try:
                    reader = component.component.deref()
                    if reader.type.name != "MonoBehaviour":
                        continue
                    data = reader.read_typetree()
                except Exception:
                    continue
                if name == "_scenemanager" and "mapZone" in data and "isTremorZone" in data:
                    zone = data["mapZone"]
                    break
                if name in aliases and "hp" in data and "enemyType" in data:
                    names.update(aliases[name])
                    break
        if zone is not None and zone > 1:
            zones[bundle.stem.casefold()] = zone
            for name in names:
                found[name].add(zone)
        del env
        if i % 40 == 0:
            gc.collect()
            print(f"{i}/{len(files)}", flush=True)
    return zones, found


def emit(normal, bosses, sources, zones, found, output):
    mapping = {}
    for room, path, name in normal:
        # The selected source is always included. Other actual HealthManager
        # instances of the same actor name also establish native regions.
        mapping[name] = set(found.get(name, ())) | {zones[room.casefold()]}
    for name, (room, _) in sources.items():
        key = room.casefold()
        mapping[name] = {zones[PARENT_SCENES.get(key, key)]}
    # Weavenest Atla's two actors are Mossbone Mother A/B in weave_03.
    mapping["Double Moss Mother"] = {zones["weave_03"]}
    # Native additional encounters of these same catalog identities.
    mapping["Savage Beastfly"].add(zones["bone_east_08"])
    mapping["Moss Mother"].add(zones["tut_02"])
    expected = {r[2] for r in normal} | {r[0] for r in bosses}
    if mapping.keys() != expected or any(not v or min(v) < 2 or max(v) >= 64 for v in mapping.values()):
        raise ValueError("Incomplete or unsupported regional catalog")
    lines = ["using System.Collections.Generic;", "", "namespace JokesMod", "{",
             "    // Derived from native CustomSceneManager.mapZone and exact HealthManager",
             "    // actor names in the installed Steam 1.1.33404 scene bundles.",
             "    // Each bit is the integer value of a GlobalEnums.MapZone.",
             "    internal static class FishingRegionData", "    {",
             "        internal static readonly Dictionary<string,ulong> Zones=new Dictionary<string,ulong>",
             "        {"]
    for name, value in sorted(mapping.items()):
        mask = sum(1 << v for v in value)
        lines.append('            { "' + name + '", 0x' + format(mask, "X")
                     + "UL }, // " + ",".join(map(str, sorted(value))))
    lines.extend(["        };", "    }", "}", ""])
    output.write_text("\n".join(lines), encoding="utf-8")
    print(f"Mapped {len(mapping)} encounters across {len(zones)} gameplay scenes.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--scene-dir", type=Path, required=True)
    parser.add_argument("--architect-objects", type=Path, required=True)
    parser.add_argument("--output", type=Path, default=ROOT / "src/FishingRegionData.cs")
    parser.add_argument("--scan-cache", type=Path, help="Optional precomputed native scene scan (JSON).")
    args = parser.parse_args()
    normal, bosses, sources = rosters(args.architect_objects)
    if args.scan_cache and args.scan_cache.exists():
        cache = json.loads(args.scan_cache.read_text(encoding="utf-8"))
        if cache.get("errors") or cache["scanned"] != cache["total"]:
            raise ValueError("Incomplete scan cache")
        zones, found = cache["mapzones"], cache["found"]
    else:
        zones, found = scan(args.scene_dir, normal)
    emit(normal, bosses, sources, zones, found, args.output)


if __name__ == "__main__":
    main()
