"""Shows the filmed game on a phone inside an editor window.

  python3 tools/Showcase/reel.py takes_dir fonts_dir out.mp4
  python3 tools/Showcase/reel.py takes_dir fonts_dir out.jpg second [second ...]     stills to check
The pictures come from film.py: display, pages and buttons are those of the game, nothing is drawn over them but the status bar.
fonts_dir holds Inter.ttf and JetBrainsMono.ttf (variable fonts, SIL OFL) for the window."""
import re, subprocess, sys, wave
from concurrent.futures import ProcessPoolExecutor
from functools import lru_cache
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
SCRIPTS = HERE.parents[1] / 'godot/scripts'
sys.path.insert(0, str(HERE))
import plan

CITRUS, GRAPHITE = '#C2EB5D', '#111315'


def rgb(c): return tuple(int(c[i:i + 2], 16) for i in (1, 3, 5))


# ------------------------------------------------------------ the window around the phone

CX, LINE, TOP, FOOT = 798, 30, 136, 1866
SCREEN = (47, 210, 720, 1560)
PANEL, TAB, EDITOR, WHITE, DIM, BLUE = (30, 31, 34), (43, 45, 48), (26, 27, 31), (223, 225, 229), (140, 143, 150), (84, 126, 210)
WORDS = set('using namespace public private protected internal static readonly const sealed class struct interface enum void bool int float double string return if else for foreach in while do new true false null this get set switch case break default continue out ref var is as params'.split())
COLOR = dict(k=(199, 146, 220), t=(78, 190, 165), c=(106, 140, 95), s=(214, 150, 110), n=(180, 205, 160), f=(110, 170, 235), v=(170, 205, 240), p=(200, 203, 208))
TOKEN = re.compile(r'(?P<c>//.*)|(?P<s>"(?:\\.|[^"\\])*")|(?P<n>\b\d[\w.]*)|(?P<w>[A-Za-z_]\w*)|(?P<p>\s+|.)')
FONTS = Path('.')


@lru_cache(None)
def face(name, size, weight):
    f = ImageFont.truetype(str(FONTS / (name + '.ttf')), size)
    f.set_variation_by_axes([weight])
    return f


@lru_cache(None)
def code(file):
    lines, s = (SCRIPTS / file).read_text(encoding='utf-8-sig').split('\n'), 2
    f = face('JetBrainsMono', 20 * s, 430)
    step = f.getlength('x')
    im = Image.new('RGB', ((1080 - CX) * s, (len(lines) + 70) * LINE * s), EDITOR)
    d = ImageDraw.Draw(im)
    for i, line in enumerate(lines):
        y = (i + .5) * LINE * s
        d.text((46 * s, y), str(i + 1), font=f, fill=(92, 96, 104), anchor='rm')
        x, line = 66 * s, line[min(8, len(line) - len(line.lstrip())):]     # the indent of namespace and class is folded away
        for m in TOKEN.finditer(line):
            t, k = m.group(), m.lastgroup
            if x > im.width: break
            if k == 'w': k = 'k' if t in WORDS else 'f' if line[m.end():m.end() + 1] == '(' else 't' if t[0].isupper() else 'v'
            if t.strip(): d.text((x, y), t, font=f, fill=COLOR[k], anchor='lm')
            x += step * len(t)
    return im.resize((im.width // s, im.height // s), Image.LANCZOS), lines


# the phone held sideways: the panel is pulled wide over the editor
WIDE = (40, 700, 1000, 461)


@lru_cache(2)
def window(wide=False):
    s = 2
    im = Image.new('RGB', (1080 * s, 1920 * s), PANEL)
    d = ImageDraw.Draw(im)
    q = lambda *a: tuple(round(v * s) for v in a)
    t = lambda word, x, y, size, weight, c, a='lm': d.text((x * s, y * s), word, font=face('Inter', size * s, weight), fill=c, anchor=a)
    x0, y0, w, h = WIDE if wide else SCREEN
    x0, y0, x1, y1 = x0 - 13, y0 - 13, x0 + w + 12, y0 + h + 12
    d.rectangle(q(0, 0, 1080, 73), fill=TAB)
    d.rectangle(q(0, 73, 1080, 125), fill=(37, 38, 42))
    d.line(q(0, 125, 1080, 125), fill=(24, 25, 28), width=s)
    d.rounded_rectangle(q(26, 18, 63, 55), 9 * s, fill=rgb(CITRUS))
    t('07', 44.5, 37, 21, 850, rgb(GRAPHITE), 'mm')
    t('Angkot', 76, 37, 24, 680, WHITE)
    t('main', 172, 37, 22, 450, DIM)
    d.rounded_rectangle(q(430, 15, 727, 60), 9 * s, fill=(58, 60, 65))
    d.rounded_rectangle(q(448, 26, 463, 49), 3 * s, outline=DIM, width=2 * s)
    t('Samsung Galaxy S26', 476, 37, 22, 500, WHITE)
    d.line([q(704, 34), q(710, 41), q(716, 34)], fill=DIM, width=2 * s)
    d.rounded_rectangle(q(756, 15, 849, 60), 9 * s, fill=(58, 60, 65))
    t('app', 802, 37, 22, 500, WHITE, 'mm')
    green = (95, 173, 101)
    d.polygon([q(878, 26), q(878, 50), q(900, 38)], fill=green)
    d.ellipse(q(933, 29, 955, 50), outline=green, width=round(2.5 * s))
    for y, o in ((33, 0), (39, 3), (46, 0)):
        d.line(q(928 - o, y, 934, y), fill=green, width=2 * s)
        d.line(q(954, y, 960 + o, y), fill=green, width=2 * s)
    d.line(q(937, 30, 951, 30), fill=green, width=2 * s)
    d.rounded_rectangle(q(990, 27, 1011, 48), 4 * s, fill=(210, 96, 86))
    t('Running Devices', 50, 99, 22, 500, WHITE)
    d.rectangle(q(42, 120, 235, 124), fill=BLUE)
    if not wide:
        d.rectangle(q(CX, 126, 1080, FOOT), fill=EDITOR)
        d.rectangle(q(CX, 120, 1080, 124), fill=BLUE)
    r = 58 if wide else 94
    # the phone: shadow, metal edge, side keys, black rim
    m = Image.new('L', im.size)
    ImageDraw.Draw(m).rounded_rectangle(q(x0, y0 + 20, x1, y1 + 32), r * s, fill=130)
    m = m.resize((270, 480)).filter(ImageFilter.GaussianBlur(6)).resize(im.size, Image.BICUBIC)
    if not wide: ImageDraw.Draw(m).rectangle(q(CX, 0, 1080, 1920), fill=0)
    im.paste((12, 12, 14), (0, 0), m)
    edge = (128, 130, 168)
    for a, b in ((400, 522), (562, 634)):
        if wide: d.rounded_rectangle(q(a, y0 - 5, b, y0 + 3), 3 * s, fill=edge)
    for a, b in ((537, 728), (791, 903)):
        if not wide: d.rounded_rectangle(q(x1 - 3, a, x1 + 7, b), 3 * s, fill=edge)
    d.rounded_rectangle(q(x0, y0, x1, y1), r * s, fill=edge)
    d.rounded_rectangle(q(x0 + 4, y0 + 4, x1 - 4, y1 - 4), (r - 4) * s, fill=(6, 6, 8))
    d.rectangle(q(0, FOOT, 1080, 1920), fill=TAB)
    for word, x in (('app  \u203a  angkot', 26), ('Direkam di Godot, bukan di HP', 250), ('UTF-8', 846), ('4 spasi', 925), ('main', 1010)): t(word, x, 1893, 20, 450, DIM)
    return im.resize((1080, 1920), Image.LANCZOS)


@lru_cache(1)
def glass():
    """Status bar, camera hole and gesture bar of the phone, and the round corners."""
    s, (_, _, w, h) = 3, SCREEN
    corners = Image.new('L', (w * s, h * s))
    ImageDraw.Draw(corners).rounded_rectangle((0, 0, w * s - 1, h * s - 1), 78 * s, fill=255)
    o = Image.new('RGBA', (w * s, h * s), (255, 255, 255, 0))
    d = ImageDraw.Draw(o)
    q = lambda *a: tuple(round(v * s) for v in a)
    white = (255, 255, 255, 255)
    d.ellipse(q(345, 16, 375, 46), fill=(2, 2, 3, 255))
    d.ellipse(q(354, 25, 366, 37), fill=(18, 20, 34, 255))
    d.text(q(48, 31), '17.35', font=face('Inter', 25 * s, 620), fill=white, anchor='lm')
    d.rounded_rectangle(q(624, 18, 673, 44), 13 * s, fill=white)
    d.text(q(648.5, 31), '86', font=face('Inter', 20 * s, 750), fill=(20, 20, 24, 255), anchor='mm')
    for i in range(4): d.rounded_rectangle(q(584 + 7.2 * i, 35 - 5.2 * i, 589 + 7.2 * i, 42), s, fill=white)
    for r in (18, 11.5): d.arc(q(558 - r, 41 - r, 558 + r, 41 + r), -135, -45, fill=white, width=round(3.4 * s))
    d.pieslice(q(553, 35, 563, 45), -135, -45, fill=white)
    d.rounded_rectangle(q(260, h - 12, 460, h - 7), 3 * s, fill=(255, 255, 255, 225))
    return o.resize((w, h), Image.LANCZOS), corners.resize((w, h), Image.LANCZOS)


@lru_cache(1)
def wide_glass():
    """The phone sideways: a game has the whole screen, only the camera hole and the gesture bar are left."""
    s, (_, _, w, h) = 3, WIDE
    corners = Image.new('L', (w * s, h * s))
    ImageDraw.Draw(corners).rounded_rectangle((0, 0, w * s - 1, h * s - 1), 50 * s, fill=255)
    o = Image.new('RGBA', (w * s, h * s), (255, 255, 255, 0))
    d = ImageDraw.Draw(o)
    d.ellipse((10 * s, (h // 2 - 10) * s, 30 * s, (h // 2 + 10) * s), fill=(2, 2, 3, 255))
    d.rounded_rectangle((w // 2 * s - 64 * s, (h - 9) * s, w // 2 * s + 64 * s, (h - 6) * s), 2 * s, fill=(255, 255, 255, 225))
    return o.resize((w, h), Image.LANCZOS), corners.resize((w, h), Image.LANCZOS)


# ------------------------------------------------------------ sound

def engine(takes, out):
    """The sound of the engine as EngineSound.cs mixes it, from what film.py noted for every picture. The game has no other sounds."""
    rate, per = 32000, 32000 // plan.FPS
    def loop(name):
        with wave.open(str(SCRIPTS.parent / 'art/sounds' / ('Engine_%s.wav' % name))) as w: return np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768
    loops = [loop(n) for n in ('Idle', 'Coast', 'Pull')]
    rows = []
    for cut in plan.CUTS:
        first, count = plan.span(cut)
        noted = [[float(v) for v in l.split()[1:]] for l in open(takes / cut[0] / 'engine.txt')]
        part = np.array(noted[first:first + count])
        # a short breath between two cuts, so the note does not click
        part[0, 2], part[-1, 2] = part[0, 2] * .2, part[-1, 2] * .2
        rows.append(part)
    a = np.concatenate(rows)
    at = np.arange(len(a) * per) / per
    rpm, load, loud, inside = (np.interp(at, np.arange(len(a)), a[:, i]) for i in range(4))
    up, alive = np.clip((rpm - 1000) / 900, 0, 1), np.clip(rpm / 600, 0, 1) * loud
    mix = np.zeros(len(at))
    for sound, volume, pitch in zip(loops, (alive * (1 - up) * .42, alive * up * (1 - .75 * load) * .36, alive * np.maximum(up, load * .6) * load * .62), (rpm / 850, rpm / 2000, rpm / 2400)):
        mix += np.interp(np.cumsum(np.clip(pitch, .3, 2.5)) % len(sound), np.arange(len(sound) + 1), np.append(sound, sound[0])) * volume
    # the walls of the cabin: a low pass, open when the camera is outside
    def low(x, hz):
        f = np.fft.rfftfreq(len(x), 1 / rate)
        return np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (f / hz) ** 4), len(x))
    mix = low(mix, 1500) * inside + low(mix, 7000) * (1 - inside)
    mix *= .5 / max(1e-6, np.abs(mix).max())
    with wave.open(str(out), 'wb') as w:
        w.setparams((1, 2, rate, 0, 'NONE', ''))
        w.writeframes((mix * 32767).astype('<i2').tobytes())


# ------------------------------------------------------------ frames

def frame(takes, n):
    for cut in plan.CUTS:
        first, count = plan.span(cut)
        if n < count: break
        n -= count
    if plan.TAKES[cut[0]].get('wide'):
        im = window(True).copy()
        screen = Image.open(takes / cut[0] / ('%04d.png' % (first + n))).convert('RGB').resize(WIDE[2:], Image.LANCZOS)
        screen.paste(wide_glass()[0], (0, 0), wide_glass()[0])
        im.paste(screen, WIDE[:2], wide_glass()[1])
        return im
    im = window().copy()
    file, words = cut[3]
    picture, lines = code(file)
    top = round((next(i for i, s in enumerate(lines) if words in s) - 6) * LINE + n * .5)
    top = max(0, min(top, picture.height - (FOOT - TOP)))
    im.paste(picture.crop((0, top, 1080 - CX, top + FOOT - TOP)), (CX, TOP))
    ImageDraw.Draw(im).text((806, 99), file.split('/')[-1], font=face('Inter', 22, 500), fill=WHITE, anchor='lm')
    screen = Image.open(takes / cut[0] / ('%04d.png' % (first + n))).convert('RGB')
    if screen.size != SCREEN[2:]: screen = screen.resize(SCREEN[2:], Image.LANCZOS)
    screen.paste(glass()[0], (0, 0), glass()[0])
    im.paste(screen, SCREEN[:2], glass()[1])
    return im


def start(takes, fonts):
    global TAKES, FONTS
    TAKES, FONTS = Path(takes), Path(fonts)


def draw(n): return frame(TAKES, n).tobytes()


def main():
    *source, out = sys.argv[1:4]
    if not out.endswith('.mp4'):
        start(*source)
        seconds = [float(v) for v in sys.argv[4:]]
        sheet = Image.new('RGB', (540 * len(seconds), 960))
        for i, s in enumerate(seconds): sheet.paste(frame(TAKES, int(s * plan.FPS)).resize((540, 960), Image.LANCZOS), (540 * i, 0))
        sheet.save(out)
        return
    engine(Path(source[0]), out + '.wav')
    ff = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '1080x1920', '-r', str(plan.FPS), '-i', '-', '-i', out + '.wav', '-c:a', 'aac', '-b:a', '160k', '-c:v', 'libx264', '-preset', 'medium', '-crf', '18',
                           '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-vf', 'scale=out_color_matrix=bt709', '-movflags', '+faststart', out], stdin=subprocess.PIPE)
    with ProcessPoolExecutor(3, initializer=start, initargs=source) as pool:
        for a in range(0, plan.TOTAL, 24):     # one second at a time, so finished frames do not pile up
            for picture in pool.map(draw, range(a, min(plan.TOTAL, a + 24))): ff.stdin.write(picture)
    ff.stdin.close()
    done = ff.wait()
    Path(out + '.wav').unlink()
    sys.exit(done)


if __name__ == '__main__': main()
