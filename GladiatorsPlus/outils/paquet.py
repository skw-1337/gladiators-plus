"""Fait le ZIP a distribuer depuis build/GladiatorsPlus (apres compiler.bat). Dates fixes : memes fichiers = meme ZIP."""
import hashlib, pathlib, re, zipfile

ici = pathlib.Path(__file__).resolve().parent.parent
v = re.search(r'AssemblyInformationalVersion\("([^"]+)"', (ici / "src/Version.cs").read_text("utf-8")).group(1)
sortie = ici / "build" / f"GladiatorsPlus-{v}.zip"
with zipfile.ZipFile(sortie, "w") as z:
    for n in ("GladiatorsPlus.exe", "game-files/d3drm.dll", "README.txt", "LICENSE"):
        i = zipfile.ZipInfo(f"GladiatorsPlus-{v}/{n}", (2026, 12, 29, 12, 0, 0))
        i.compress_type = zipfile.ZIP_DEFLATED
        d = (ici / "build/GladiatorsPlus" / n).read_bytes()
        z.writestr(i, d)
        print(hashlib.sha256(d).hexdigest(), len(d), n)
d = sortie.read_bytes()
print(hashlib.sha256(d).hexdigest(), len(d), sortie.name)
