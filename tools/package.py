"""Makes the release zip from the Release build. Run: python tools/package.py
The zip is unpacked straight into the SPT folder."""
import pathlib, re, sys, zipfile

root = pathlib.Path(__file__).resolve().parent.parent
folder = "BepInEx/plugins/TP9M-FieldTerminal/"
build = root / "src/FieldTerminal/bin/Release/TP9M-FieldTerminal"
version = re.search(r"<Version>(.+?)</Version>", (root / "Directory.Build.props").read_text("utf-8"))[1]
plugin = re.search(r'BepInPlugin\(Id, "(.+?)", "(.+?)"\)', (root / "src/FieldTerminal/Plugin.cs").read_text("utf-8"))
if plugin[2] != version: sys.exit(f"Plugin.cs says {plugin[2]}, Directory.Build.props says {version}")
if not re.fullmatch(r"[A-Za-z0-9]+-[A-Za-z0-9]+", plugin[1]): sys.exit(f"{plugin[1]} is not Username-ModName")

files = [build / "FieldTerminal.dll", build / "FieldTerminal.Core.dll", root / "LICENSE", root / "README.md"]
target = root / "dist" / f"TP9M-FieldTerminal-{version}.zip"
target.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as pack:
    for file in files: pack.write(file, folder + file.name)
print(target, target.stat().st_size)
