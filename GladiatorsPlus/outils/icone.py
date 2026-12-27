# Genere src/gladiators-plus.ico : un G anguleux cyan sur plaque de metal, dans l'esprit des menus du jeu (dessin original).
import os
from PIL import Image, ImageDraw

def dessin(n):
    s = 4 * n; im = Image.new("RGBA", (s, s), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    f = lambda *p: [(x * s, y * s) for x, y in p]
    d.polygon(f((.16, .03), (.97, .03), (.97, .84), (.84, .97), (.03, .97), (.03, .16)), fill=(150, 156, 166))
    d.polygon(f((.18, .08), (.92, .08), (.92, .82), (.82, .92), (.08, .92), (.08, .18)), fill=(12, 14, 17))
    d.polygon(f((.32, .20), (.80, .20), (.80, .35), (.38, .35), (.35, .38), (.35, .65), (.65, .65), (.65, .57), (.52, .57), (.52, .45), (.80, .45), (.80, .80), (.30, .80), (.20, .70), (.20, .32)), fill=(0, 214, 226))
    return im.resize((n, n), Image.LANCZOS)

ici = os.path.dirname(os.path.abspath(__file__))
dessin(256).save(os.path.join(ici, "..", "src", "gladiators-plus.ico"), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print("ok")
