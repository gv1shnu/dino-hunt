import subprocess,sys,os,json
from PIL import Image,ImageDraw,ImageFont
HERE=os.path.dirname(os.path.abspath(__file__))+'/'; S=os.environ.get('DINO_VIDEO','/tmp/dino-video')+'/'; O=S+'cut/'; os.makedirs(O,exist_ok=True)
exec(open(HERE+sys.argv[1]).read())   # CLIPS=[(name,start,dur,gain)|('black',dur)], TEXTS=[(at,dur,text,size,y)], HITS, TURN, ACT, END, OUT, CREDIT
def run(*a): subprocess.run(['ffmpeg','-v','error','-y',*a],check=True)
F='/System/Library/Fonts/Avenir Next Condensed.ttc'
files=[]; t=0; starts=[]
for i,c in enumerate(CLIPS):
    f=f'{O}{i:02d}.mov'; starts.append(round(t,2))
    if c[0]=='black':
        d=c[1]; run('-f','lavfi','-i',f'color=black:s=1920x1080:r=60:d={d}','-f','lavfi','-i',f'anullsrc=r=48000:cl=stereo:d={d}','-c:v','libx264','-crf','12','-preset','veryfast','-pix_fmt','yuv420p','-c:a','pcm_s16le','-shortest',f)
    else:
        n,s,d,g=c; frames=round(d*60); d=frames/60
        run('-ss',str(s),'-i',f'{S}rec/{n}/v.mp4','-ss',str(s),'-i',f'{S}rec/{n}/a.wav','-map','0:v','-map','1:a','-frames:v',str(frames),'-af',f'volume={g},afade=t=in:d=0.04,afade=t=out:st={d-.08}:d=0.08,apad','-t',str(d),'-c:v','libx264','-crf','12','-preset','veryfast','-pix_fmt','yuv420p','-c:a','pcm_s16le',f)
    files.append(f); t+=d
T=t; print('length',T,'starts',list(zip([c[0] for c in CLIPS],starts)))
open(O+'l.txt','w').write(''.join(f"file '{f}'\n" for f in files)); run('-f','concat','-safe','0','-i',O+'l.txt','-c','copy',O+'all.mov')
hits=[starts[h] if isinstance(h,int) else h for h in HITS]; turn=starts[TURN]; act=starts[ACT]; end=starts[END]
subprocess.run([sys.executable,HERE+'music.py',O+'m.wav',str(T),','.join(map(str,hits)),str(turn),str(end),str(act)],check=True)
inp=['-i',O+'all.mov','-i',O+'m.wav']; fl=[]; last='0:v'
for i,(clip,off,d,text,size,y) in enumerate(TEXTS):
    at=starts[clip]+off; im=Image.new('RGBA',(1920,1080),(0,0,0,0)); dr=ImageDraw.Draw(im); font=ImageFont.truetype(F,size,index=8 if size>120 else 2)
    sp=size*(.16 if size>120 else .06); ws=[dr.textlength(ch,font=font) for ch in text]; w=sum(ws)+sp*(len(text)-1); x=(1920-w)/2
    from PIL import ImageFilter
    sh=Image.new('RGBA',im.size,(0,0,0,0)); ds=ImageDraw.Draw(sh); xx=x
    for ch,cw in zip(text,ws): ds.text((xx,y),ch,font=font,fill=(0,0,0,230)); dr.text((xx,y),ch,font=font,fill=(240,236,225,255)); xx+=cw+sp
    im=Image.alpha_composite(sh.filter(ImageFilter.GaussianBlur(9)),im); im.save(f'{O}t{i}.png')
    inp+=['-loop','1','-framerate','60','-t',str(d),'-i',f'{O}t{i}.png']; k=i+2
    fl.append(f'[{k}:v]format=rgba,fade=in:st=0:d=0.45:alpha=1,fade=out:st={d-.45}:d=0.45:alpha=1,setpts=PTS+{at}/TB[t{i}];[{last}][t{i}]overlay=eof_action=pass:enable=\'between(t,{at},{at+d})\'[v{i}]'); last=f'v{i}'
fl.append(f'[{last}]fade=in:st=0:d=1.6,fade=out:st={T-1.2}:d=1.2[v]')
fl.append(f'[0:a]volume=1.0[g];[1:a]volume={MUSIC}[m];[g][m]amix=inputs=2:normalize=0,volume=1.35,alimiter=limit=0.8:attack=3:release=120:level=false,aresample=48000,afade=t=out:st={T-1.5}:d=1.5[a]')
run(*inp,'-filter_complex',';'.join(fl),'-map','[v]','-map','[a]','-c:v','libx264','-preset','slow','-crf','19','-profile:v','high','-pix_fmt','yuv420p','-r','60','-c:a','aac','-b:a','256k','-movflags','+faststart','-map_metadata','-1','-t',str(T),OUT); print(OUT)
