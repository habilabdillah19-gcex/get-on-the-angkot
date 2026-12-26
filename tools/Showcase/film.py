"""Films the takes of plan.py in the running game: python3 tools/Showcase/film.py out_dir [draft] [take ...]
A draft is small and keeps two pictures a second. Build first with Reel=1 dotnet build godot. Needs xvfb; without a graphics
card Vulkan in software (lavapipe) takes some seconds per picture."""
import subprocess, sys, time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import plan

ROOT = Path(__file__).resolve().parents[2]
AT_ONCE = 2
# in software these two cost most of the time and hardly show at this size
CHEAPER = '''[rendering]

textures/default_filters/anisotropic_filtering_level=0
lights_and_shadows/directional_shadow/size=512
'''


def film(job):
    name, frames, out, draft, part = job
    take = plan.TAKES[name]
    args = ['route=' + take.get('route', '07'), 'seed=%d' % take.get('seed', 11), 'reel=' + take.get('reel', 'trip'), 't=%g' % take.get('t', 0), 'out=%s' % (out / name), 'frames=' + ','.join('%d-%d' % f for f in frames), 'does=' + ';'.join(take.get('does', []))]
    args += [k for k in ('rear', 'roadside') if take.get(k)]
    if draft: args += ['every=12', 'shadows=0', 'msaa=0', 'mirrors=0']
    elif 'reel' not in take: args.append('shadows=0')     # the shade of the trees is painted on the road as well
    size = '240x520' if draft else '720x1560'
    if take.get('wide'): size = 'x'.join(size.split('x')[::-1])
    began = time.time()
    with open(out / ('%s_%d.log' % (name, part)), 'w') as log:
        subprocess.run(['xvfb-run', '-a', '-s', '-screen 0 1600x1600x24', 'godot', '--audio-driver', 'Dummy', '--path', str(ROOT / 'godot'), '--resolution', size, '--fixed-fps', str(plan.FPS), '--', *args], stdout=log, stderr=log)
    print(name, part, frames, '%.0f s' % (time.time() - began), flush=True)


def main():
    out, rest = Path(sys.argv[1]), sys.argv[2:]
    draft = 'draft' in rest
    names = [n for n in rest if n != 'draft'] or list(plan.TAKES)
    out.mkdir(parents=True, exist_ok=True)
    jobs = []
    for n in names:
        spans = [plan.span(c) for c in plan.CUTS if c[0] == n]
        jobs.append((n, [(a, a + k - 1) for a, k in spans], out, draft, 0))
    override = ROOT / 'godot/override.cfg'
    override.write_text(CHEAPER)
    try:
        with ThreadPoolExecutor(AT_ONCE) as pool: list(pool.map(film, jobs))
    finally: override.unlink()


if __name__ == '__main__': main()
