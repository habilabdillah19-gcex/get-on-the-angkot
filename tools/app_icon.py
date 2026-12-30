"""Draws the app icon from the garage symbol of the display: green over blue, as the angkot of route 03."""
from pathlib import Path
from PIL import Image

ART = Path(__file__).resolve().parent.parent / 'godot/art/ui'
GREEN, BLUE, IVORY = (63, 143, 47), (31, 95, 174), (251, 247, 229)

icons = Image.open(ART / 'Icons.png').convert('RGBA')
cell = icons.width // 4
symbol = icons.crop((2 * cell, 6 * cell, 3 * cell, 7 * cell)).getchannel('A')      # number 26, see Pen.cs
symbol = symbol.crop(symbol.getbbox())


def back(size):
    im = Image.new('RGBA', (size, size), GREEN)
    im.paste(BLUE, (0, round(size * .62), size, size))
    return im


def front(size, share):
    im = Image.new('RGBA', (size, size))
    k = size * share / max(symbol.size)
    s = symbol.resize((round(symbol.width * k), round(symbol.height * k)), Image.LANCZOS)
    im.paste(IVORY, ((size - s.width) // 2, (size - s.height) // 2), s)
    return im


Image.alpha_composite(back(192), front(192, .62)).save(ART / 'AppIcon.png')
back(432).save(ART / 'AppIconBack.png')
front(432, .42).save(ART / 'AppIconFront.png')       # launchers cut away everything outside the middle two thirds
