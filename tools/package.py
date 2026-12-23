"""Build a deterministic, self-contained Mod ZIP. No game or dependency assets."""
import json
from pathlib import Path
import sys
import zipfile
from draw_icon import make_icon

def main():
    dll, version, output = sys.argv[1:]
    meta = {
        "name": "Jokes",
        "version_number": version,
        "website_url": "https://github.com/hsfzxjy/Silksong_Jokes",
        "description": "A Silksong joke mod collection with the Fort cannon cart, random monster catches, and stackable debuffs.",
        "dependencies": ["silksong_modding-AssetHelper-1.3.2", "cometcake575-Architect-3.52.11"],
    }
    plugin = Path(dll).read_bytes()
    if not plugin.startswith(b"MZ"):
        raise ValueError("Expected the compiled Jokes DLL")
    entries = {
        "manifest.json": (json.dumps(meta, indent=2) + "\n").encode("utf-8"),
        "README.md": Path("README.md").read_bytes(),
        "icon.png": make_icon(),
        "plugins/Jokes.dll": plugin,
    }
    with zipfile.ZipFile(output, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for name, data in entries.items():
            info = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))
            archive.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(output) as archive:
        if archive.testzip() or set(archive.namelist()) != set(entries):
            raise ValueError("Package verification failed")
        if json.loads(archive.read("manifest.json")) != meta or archive.read("plugins/Jokes.dll") != plugin:
            raise ValueError("Packaged manifest or DLL differs")
    print(output)

if __name__ == "__main__":
    main()
