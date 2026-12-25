"""One picture of the game: a Blender picture of a recorded moment with the driving display of that moment.

  python3 tools/Showcase/still.py runs_dir pictures_dir run@second [run@second ...]
Reads pictures_dir/run@second_0000.png from blender/showcase.py and writes run@second.jpg beside it."""
import json, sys
from pathlib import Path
from reel import BAR, FULL, W, Image, display, drops, shade

runs, pictures = Path(sys.argv[1]), Path(sys.argv[2])
for name in sys.argv[3:]:
    run, second = name.split('@')
    frame = min(json.loads((runs / (run + '.json')).read_text())['frames'], key=lambda f: abs(f['t'] - float(second)))
    im = Image.open(pictures / (name + '_0000.png')).convert('RGB').resize((W, FULL), Image.LANCZOS)
    im.paste((10, 11, 17), (0, 0), shade((.62, 420), (.32, 330)))
    safe = im.crop((0, BAR, W, FULL))
    display(safe, frame)
    im.paste(safe, (0, BAR))
    im.save(pictures / (name + '.jpg'), quality=92)
