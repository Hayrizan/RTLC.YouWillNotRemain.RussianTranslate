import argparse
import hashlib
import subprocess
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


NAME = "RTLC.YouWillNotRemain.RussianTranslate"
BEPINEX_SHA256 = "82f9878551030f54657792c0740d9d51a09500eeae1fba21106b0c441e6732c4"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("bepinex", type=Path, help="Official BepInEx_win_x64_5.4.23.5.zip")
    parser.add_argument("--game-dir", type=Path, required=True, help="Steam game installation directory")
    args = parser.parse_args()
    base = Path(__file__).resolve().parent
    blob = args.bepinex.read_bytes()
    if hashlib.sha256(blob).hexdigest() != BEPINEX_SHA256:
        parser.error("BepInEx archive hash does not match the official Windows x64 release.")

    subprocess.run([sys.executable, str(base / "build_catalog.py")], check=True)
    deps = base / "obj" / "bepinex-5.4.23.5"
    project = base / "src"
    packaging = base / "packaging"
    assets = base / "assets"
    out = base / "dist" / (NAME + ".zip")
    out.parent.mkdir(exist_ok=True)
    with ZipFile(args.bepinex) as bepinex:
        bepinex.extractall(deps)
        subprocess.run([
            "dotnet", "build", str(project / (NAME + ".csproj")), "-c", "Release",
            f"-p:BepInExCore={deps / 'BepInEx' / 'core'}",
            f"-p:GameDir={args.game_dir.resolve()}",
        ], check=True)

        tmp = out.with_suffix(".tmp")
        with ZipFile(tmp, "w", compression=ZIP_DEFLATED) as package:
            for item in bepinex.infolist():
                if not item.is_dir() and item.filename != "changelog.txt":
                    package.writestr(item.filename, bepinex.read(item))
            package.write(packaging / "RTLC.Установка.txt", "RTLC.Установка.txt")
            for notice in sorted(p for p in (packaging / "notices").iterdir() if p.is_file()):
                package.write(notice, f"RTLC-Licenses/{notice.name}")
            plugin = f"BepInEx/plugins/{NAME}"
            for source in (
                project / "bin" / "Release" / "netstandard2.0" / (NAME + ".dll"),
                base / "obj" / "ru.json",
                assets / "lana-pixel-11px-square.ttf",
                assets / "LanaPixel-OFL.txt",
            ):
                package.write(source, f"{plugin}/{source.name}")
        tmp.replace(out)
    checksum = hashlib.sha256(out.read_bytes()).hexdigest()
    out.with_suffix(".zip.sha256").write_bytes(f"{checksum}  {out.name}\n".encode("ascii"))
    print(out)


if __name__ == "__main__":
    main()
