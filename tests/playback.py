"""Local libVLC navigation smoke test. No network, no physical disc access."""
import ctypes as C, os, sys, time, json
from pathlib import Path
from PIL import Image

folder=Path('C:/Program Files/VideoLAN/VLC')
dll_dir=os.add_dll_directory(str(folder))
v=C.CDLL(str(folder/'libvlc.dll'))
def fn(name,restype,args):
 f=getattr(v,name);f.restype=restype;f.argtypes=args;return f
ptr=C.c_void_p;integer=C.c_int
new=fn('libvlc_new',ptr,[integer,C.POINTER(C.c_char_p)])
media=fn('libvlc_media_new_location',ptr,[ptr,C.c_char_p])
player=fn('libvlc_media_player_new_from_media',ptr,[ptr])
play=fn('libvlc_media_player_play',integer,[ptr])
stop=fn('libvlc_media_player_stop',None,[ptr])
nav=fn('libvlc_media_player_navigate',None,[ptr,C.c_uint])
title=fn('libvlc_media_player_get_title',integer,[ptr])
chapter=fn('libvlc_media_player_get_chapter',integer,[ptr])
state=fn('libvlc_media_player_get_state',integer,[ptr])
position=fn('libvlc_media_player_get_time',C.c_int64,[ptr])
titles=fn('libvlc_media_player_get_title_count',integer,[ptr])
opts=[b'--no-audio',b'--no-video-title-show',b'--avcodec-hw=none',b'--no-skip-frames',b'--verbose=2',b'--disc-caching=100']
if sys.argv[1]=='Dvd':opts.append(b'--no-dvdnav-menu')  # Honour first-play instead of VLC's default menu shortcut.
instance=new(len(opts),(C.c_char_p*len(opts))(*opts))
messages=[]
LOG=C.CFUNCTYPE(None,ptr,integer,ptr,C.c_char_p,ptr)
crt=C.CDLL('msvcrt');fmt=crt._vsnprintf;fmt.argtypes=[C.c_char_p,C.c_size_t,C.c_char_p,ptr];fmt.restype=integer
@LOG
def logger(_,level,context,format,args):
 b=C.create_string_buffer(8192)
 try:fmt(b,len(b)-1,format,args);messages.append(b.value.decode('utf-8','replace'))
 except Exception:pass
fn('libvlc_log_set',None,[ptr,LOG,ptr])(instance,logger,None)
kind=sys.argv[1];iso=str(Path(sys.argv[2]).resolve()).replace('\\','/')
location=(('dvd:///' if kind=='Dvd' else 'bluray:///')+iso).encode('utf-8')
m=media(instance,location);p=player(m)
W,H=1280,720;buf=(C.c_ubyte*(W*H*4))();frames=0
LOCK=C.CFUNCTYPE(ptr,ptr,C.POINTER(ptr));UNLOCK=C.CFUNCTYPE(None,ptr,ptr,C.POINTER(ptr));DISPLAY=C.CFUNCTYPE(None,ptr,ptr)
@LOCK
def lock(_,planes):planes[0]=C.cast(buf,ptr);return None
@UNLOCK
def unlock(*args):pass
@DISPLAY
def display(*args):
 global frames
 frames+=1
fn('libvlc_video_set_callbacks',None,[ptr,LOCK,UNLOCK,DISPLAY,ptr])(p,lock,unlock,display,None)
fn('libvlc_video_set_format',None,[ptr,C.c_char_p,C.c_uint,C.c_uint,C.c_uint])(p,b'RV32',W,H,W*4)
six_buttons='--six-buttons' in sys.argv
out=Path('artifacts/tests/playback-'+kind+('-six-buttons' if six_buttons else ''));out.mkdir(exist_ok=True,parents=True)
log=[]
def snap(label):
 data={'label':label,'title':title(p),'titles':titles(p),'chapter':chapter(p),'state':state(p),'time':position(p),'frames':frames}
 log.append(data);print(json.dumps(data),flush=True)
 if frames:Image.frombytes('RGB',(W,H),bytes(buf),'raw','BGRX').save(out/(label+'.png'))
play(p)
if '--intro' in sys.argv:
 time.sleep(1);snap('intro-first');assert title(p)>0,'Intro did not start before menu'
 time.sleep(16)
if six_buttons:
 time.sleep(3);snap('main-menu');main_pixels=bytes(buf)
 nav(p,2);time.sleep(.2);nav(p,0);time.sleep(2);snap('bonus-menu')
 assert sum(abs(a-b) for a,b in zip(main_pixels[::100],bytes(buf)[::100]))/len(main_pixels[::100])>15,'Bonus menu did not open'
 nav(p,4);time.sleep(.2);nav(p,0);time.sleep(2);snap('back-to-main')
 assert sum(abs(a-b) for a,b in zip(main_pixels[::100],bytes(buf)[::100]))/len(main_pixels[::100])<5,'Back button did not return to main menu'
 nav(p,2);time.sleep(.2);nav(p,0);time.sleep(2)
 nav(p,3);time.sleep(.2)
 for _ in range(4):nav(p,1);time.sleep(.1)
 nav(p,0);time.sleep(1);snap('bonus-film')
 assert title(p)==2,'Bonus button did not start title 2'
 print('PASS actual six-button layout: main → bonus → back, bonus film starts',flush=True)
else:
 time.sleep(1);snap('intro')
 time.sleep(3);snap('main-menu')
 nav(p,2);time.sleep(.2);nav(p,0);time.sleep(4);snap('bonus-menu')
 nav(p,0);time.sleep(1.5);snap('bonus-film')
 time.sleep(4);snap('return-menu')
stop(p)
fn('libvlc_media_player_release',None,[ptr])(p);fn('libvlc_media_release',None,[ptr])(m);fn('libvlc_release',None,[ptr])(instance)
(out/'result.json').write_text(json.dumps(log,indent=2),encoding='utf-8')
(out/'vlc.log').write_text('\n'.join(messages),encoding='utf-8')
if not frames:raise SystemExit('FAIL no decoded video frames')
