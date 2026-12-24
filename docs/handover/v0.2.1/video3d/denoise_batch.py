"""Process completed native render samples in chronological batches. Do not alter render files."""
from pathlib import Path
import subprocess,sys,time,fcntl
from PIL import Image
root=Path(__file__).resolve().parent
lock=open(root/'denoise.lock','w');fcntl.flock(lock,fcntl.LOCK_EX)
files=sorted((root/'frames').glob('*.png'))
valid=[]
for f in files:
 try:
  with Image.open(f) as im:im.verify()
  valid.append(f)
 except Exception:
  if '--partial' not in sys.argv:raise
files=valid
clean=root/'clean_frames';clean.mkdir(exist_ok=True)
files=[f for f in files if not (clean/f.name).exists()]
if not files:print('No samples pending');sys.exit(0)
stamp=str(time.time_ns());seq=root/('denoise_input_'+stamp);out=root/('denoise_output_'+stamp);seq.mkdir();out.mkdir()
for i,f in enumerate(files):(seq/f'{i:04d}.png').symlink_to(f.resolve())
subprocess.run(['ffmpeg','-xerror','-v','warning','-y','-filter_threads','2','-threads','2','-framerate','5','-i',str(seq/'%04d.png'),'-vf','median=radius=1:radiusV=1,hqdn3d=9:9:5:5,nlmeans=s=17:p=5:r=9,eq=contrast=1.04:saturation=1.06,unsharp=5:5:0.25:5:5:0','-threads','2','-start_number','0',str(out/'%04d.png')],check=True)
for i,f in enumerate(files):
 p=out/f'{i:04d}.png';assert p.exists(),p;p.rename(clean/f.name)
for p in seq.iterdir():p.unlink()
seq.rmdir();out.rmdir()
print('DENOISED',len(files),flush=True)
