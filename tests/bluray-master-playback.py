"""Exercise the local Blu-ray ISO with libVLC; never opens a physical drive."""
import ctypes as C
from collections import deque
import json
import os
from pathlib import Path
import sys
import time
from PIL import Image, ImageChops, ImageDraw, ImageStat

image, work, out = [Path(s).resolve() for s in sys.argv[1:4]]
out.mkdir(parents=True, exist_ok=True)
project = json.loads((work/'job.json').read_text(encoding='utf-8-sig'))['project']
films = [m for m in project['Media'] if m['Role'] != 'Intro']
intro = next(m for m in project['Media'] if m['Role'] == 'Intro')
pages = project['Menus']
records = []
vlc_dir = Path(os.environ.get('ProgramFiles', 'C:/Program Files'))/'VideoLAN/VLC'
dll_directory = os.add_dll_directory(str(vlc_dir))
lib = C.CDLL(str(vlc_dir/'libvlc.dll'))
ptr, integer = C.c_void_p, C.c_int

def api(name, restype, args):
    method = getattr(lib, name)
    method.restype, method.argtypes = restype, args
    return method

get_title = api('libvlc_media_player_get_title', integer, [ptr])
get_chapter = api('libvlc_media_player_get_chapter', integer, [ptr])
get_time = api('libvlc_media_player_get_time', C.c_int64, [ptr])
get_length = api('libvlc_media_player_get_length', C.c_int64, [ptr])
set_title = api('libvlc_media_player_set_title', None, [ptr, integer])
set_chapter = api('libvlc_media_player_set_chapter', None, [ptr, integer])
set_time = api('libvlc_media_player_set_time', None, [ptr, C.c_int64])
navigate = api('libvlc_media_player_navigate', None, [ptr, C.c_uint])

def wait_for(predicate, seconds=12):
    deadline = time.monotonic()+seconds
    while time.monotonic()<deadline:
        if predicate(): return
        time.sleep(.04)
    raise AssertionError('Timed out waiting for Blu-ray playback')

def check(label, **data):
    records.append({'test': label, **data})
    (out/'result.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    print('PASS '+label+' '+json.dumps(data),flush=True)

def graph(page_index):
    # Parse the actual authored Interactive Composition Segment, not a
    # duplicate of the application's neighbor-selection algorithm.
    data=(work/('menu_'+str(page_index)+'_ig.sup')).read_bytes()
    fragments=[];at=0
    while at<len(data):
        assert data[at:at+2]==b'PG'
        size=int.from_bytes(data[at+11:at+13],'big')
        payload=data[at+13:at+13+size]
        if data[at+10]==0x18: fragments.append(payload[9:])
        at+=13+size
    composed=b''.join(fragments)
    body=composed[3:]
    assert len(body)==int.from_bytes(composed[:3],'big') and body[14]==1
    at=15+20
    bogs=body[at];at+=1
    result={}
    for _ in range(bogs):
        count=body[at+2];at+=3
        for _ in range(count):
            button=int.from_bytes(body[at:at+2],'big')
            result[button]={direction:int.from_bytes(body[at+offset:at+offset+2],'big') for direction,offset in [('up',9),('down',11),('left',13),('right',15)]}
            commands=int.from_bytes(body[at+33:at+35],'big');at+=35+12*commands
    assert at==len(body)
    return result

def button_sequence(page_index, target):
    nodes=graph(page_index)
    initial=frozenset(nodes)
    queue,seen=deque([(initial,[])]),{initial}
    while queue:
        current,steps=queue.popleft()
        if current==frozenset([target]): return steps
        for direction,code in [('up',1),('down',2),('left',3),('right',4)]:
            next_nodes=frozenset(nodes[n][direction] for n in current)
            if next_nodes not in seen:
                seen.add(next_nodes);queue.append((next_nodes,steps+[code]))
    raise AssertionError('Button cannot be selected without guessing initial state')

references=[]
for page in pages:
    assert not page['BackgroundIsVideo'],'This visual navigation test requires static menu backgrounds'
    reference=Image.open(work/'menus'/('page-'+page['Id']+'.png')).convert('RGB').resize((640,360),Image.Resampling.LANCZOS)
    mask=Image.new('L',(640,360),255);draw=ImageDraw.Draw(mask)
    for element in page['Elements']:
        if element['Kind']=='Button':
            x,y=element['X']/3,element['Y']/3
            draw.rectangle((x-5,y-5,x+element['Width']/3+5,y+element['Height']/3+5),fill=0)
    references.append((reference,mask))

class Player:
    def __init__(self):
        self.frames=0
        self.buffer=(C.c_ubyte*(640*360*4))()
        opts=[b'--quiet',b'--ignore-config',b'--no-audio',b'--avcodec-hw=none',b'--disc-caching=100',b'--bluray-menu']
        self.instance=api('libvlc_new',ptr,[integer,C.POINTER(C.c_char_p)])(len(opts),(C.c_char_p*len(opts))(*opts))
        self.media=api('libvlc_media_new_location',ptr,[ptr,C.c_char_p])(self.instance,('bluray:///'+image.as_posix()).encode())
        self.player=api('libvlc_media_player_new_from_media',ptr,[ptr])(self.media)
        LOCK=C.CFUNCTYPE(ptr,ptr,C.POINTER(ptr));UNLOCK=C.CFUNCTYPE(None,ptr,ptr,C.POINTER(ptr));DISPLAY=C.CFUNCTYPE(None,ptr,ptr)
        def lock(_,planes): planes[0]=C.cast(self.buffer,ptr);return None
        def display(*_): self.frames+=1
        self.callbacks=(LOCK(lock),UNLOCK(lambda *_:None),DISPLAY(display))
        api('libvlc_video_set_callbacks',None,[ptr,LOCK,UNLOCK,DISPLAY,ptr])(self.player,*self.callbacks,None)
        api('libvlc_video_set_format',None,[ptr,C.c_char_p,C.c_uint,C.c_uint,C.c_uint])(self.player,b'RV32',640,360,640*4)
        api('libvlc_media_player_play',integer,[ptr])(self.player)
        wait_for(lambda:self.frames>=4)

    def picture(self): return Image.frombytes('RGB',(640,360),bytes(self.buffer),'raw','BGRX')

    def distance(self,page):
        reference,mask=references[page]
        difference=ImageChops.difference(self.picture(),reference)
        return sum(ImageStat.Stat(difference,mask).mean)/3

    def menu(self,page): return self.distance(page)<12

    def save(self,label): self.picture().save(out/(label+'.png'))

    def close(self):
        api('libvlc_media_player_stop',None,[ptr])(self.player)
        api('libvlc_media_player_release',None,[ptr])(self.player)
        api('libvlc_media_release',None,[ptr])(self.media)
        api('libvlc_release',None,[ptr])(self.instance)

def activate(player,page,button_index):
    wait_for(lambda:player.menu(page))
    # Composition and button graphics become available after the background.
    time.sleep(.6)
    for direction in button_sequence(page,button_index+1):
        navigate(player.player,direction);time.sleep(.12)
    navigate(player.player,0);time.sleep(.3)

player=Player()
try:
    player.save('intro')
    assert not player.menu(0) and not player.menu(1),'First-play intro must precede menus'
    initial=player.frames
    check('intro-first',title=get_title(player.player),frames=initial)
    wait_for(lambda:player.menu(0),intro['Info']['DurationSeconds']+12)
    assert player.frames>initial+100
    player.save('main-menu')
    check('intro-main-menu',frames=player.frames,distance=player.distance(0))
    main_buttons=[e for e in pages[0]['Elements'] if e['Kind']=='Button']
    bonus_open=next(i for i,e in enumerate(main_buttons) if e['Action']=='OpenMenu')
    bonus_page=next(i for i,p in enumerate(pages) if p['Id']==main_buttons[bonus_open]['TargetId'])
    bonus_buttons=[e for e in pages[bonus_page]['Elements'] if e['Kind']=='Button']
    activate(player,0,bonus_open)
    wait_for(lambda:player.menu(bonus_page));player.save('bonus-menu')
    back=next(i for i,e in enumerate(bonus_buttons) if e['Action']=='Back')
    activate(player,bonus_page,back)
    wait_for(lambda:player.menu(0))
    check('main-bonus-back',distance=player.distance(0))
    for index,button in enumerate(bonus_buttons):
        if button['Action']=='Back': continue
        activate(player,0,bonus_open)
        wait_for(lambda:player.menu(bonus_page))
        activate(player,bonus_page,index)
        title=next(i for i,f in enumerate(films) if f['Id']==button['TargetId'])+1
        wait_for(lambda:get_title(player.player)==title and get_time(player.player)>500 and not player.menu(bonus_page))
        duration=films[title-1]['Info']['DurationSeconds']
        wait_for(lambda:abs(get_length(player.player)/1000-duration)<1.5)
        before=player.frames
        set_time(player.player,get_length(player.player)-5000)
        wait_for(lambda:player.menu(bonus_page),20)
        assert player.frames>before+20
        check('bonus-button-return',button=button['Text'],title=title,frames=player.frames)
        activate(player,bonus_page,back);wait_for(lambda:player.menu(0))
    start=next(i for i,e in enumerate(main_buttons) if e['Action']=='PlayFilm')
    activate(player,0,start)
    wait_for(lambda:get_title(player.player)==1 and get_time(player.player)>500 and not player.menu(0))
    check('main-film-start',title=get_title(player.player))
    chapters=sorted(set([0]+[c['Seconds'] for c in films[0]['Chapters']]))
    count=api('libvlc_media_player_get_chapter_count_for_title',integer,[ptr,integer])(player.player,1)
    assert count in (len(chapters),len(chapters)+1),(count,len(chapters))
    chapter_offset=None
    for index,seconds in enumerate(chapters):
        before=player.frames
        set_chapter(player.player,index)
        wait_for(lambda:player.frames>=before+4 and abs(get_time(player.player)/1000-seconds)<1.5)
        observed=get_chapter(player.player)
        if chapter_offset is None:
            chapter_offset=observed-index;assert chapter_offset in (0,1)
        assert observed==index+chapter_offset
        check('main-chapter',chapter=index+1,playerChapter=observed,time=get_time(player.player)/1000,frames=player.frames)
finally: player.close()
check('complete',physicalPlayerApproved=False)
