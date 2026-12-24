"""Denoise native render samples, composite 24fps HUD, and package Reels mockup."""
from pathlib import Path
import subprocess,os,shutil
root=Path(__file__).resolve().parent
files=sorted((root/'frames').glob('*.png'));assert len(files)>70 and files[0].stem=='0000' and files[-1].stem=='1079',len(files)
subprocess.run(['python',str(root/'denoise_batch.py')],check=True)
assert len(list((root/'clean_frames').glob('*.png')))==len(files)
subprocess.run(['python',str(root/'composite.py')],check=True)
subprocess.run(['python',str(root/'reels_shell.py')],check=True)
game=root.parent/'ANGKOT-03-SenjaMalam-Gameplay-FHD.mp4'
reels=root.parent/'ANGKOT-03-SenjaMalam-S26-Reels-FHD.mp4'
# Device mockup transparent aperture; all 1080x1920 canvas and 9:16 game retained.
subprocess.run(['ffmpeg','-y','-i',str(game),'-i',str(root/'reels_shell.png'),'-filter_complex','[0:v]scale=756:1344:flags=lanczos,pad=1080:1920:43:278:color=black[base];[base][1:v]overlay=0:0:format=auto[out]','-map','[out]','-c:v','libx264','-crf','16','-preset','fast','-pix_fmt','yuv420p','-movflags','+faststart','-t','45',str(reels)],check=True)
for f in (game,reels):
 subprocess.run(['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=width,height,r_frame_rate,nb_frames,duration','-of','json',str(f)],check=True)
 subprocess.run(['ffmpeg','-v','error','-i',str(f),'-f','null','-'],check=True)
print('VIDEO COMPLETE',flush=True)
