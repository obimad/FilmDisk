"""Read playlists and independently decode every Blu-ray chapter from a local ISO."""
import ctypes as C
import json
import os
from pathlib import Path
import subprocess
import sys

image, out, ffmpeg = [Path(s).resolve() for s in sys.argv[1:4]]
library = Path(sys.argv[4]) if len(sys.argv)>4 else Path(os.environ.get('ProgramFiles','C:/Program Files'))/'XMedia Recode 64bit/libbluray.dll'
out.mkdir(parents=True,exist_ok=True)
original=image.stat()
dll_directory=os.add_dll_directory(str(library.parent))
lib=C.CDLL(str(library));ptr=C.c_void_p
def api(name,restype,args):
    function=getattr(lib,name);function.restype,function.argtypes=restype,args;return function

class TitleHeader(C.Structure):
    # Stable prefix only: installed libraries differ in trailing clip structures.
    _fields_=[('index',C.c_uint32),('playlist',C.c_uint32),('duration',C.c_uint64),('clip_count',C.c_uint32),('angle_count',C.c_uint8),('chapter_count',C.c_uint32)]

report={'isoFile':image.name,'playlists':[],'entries':[],'complete':False,'physicalPlayerApproved':False}
save=lambda:(out/'chapter-entries.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
bd=api('bd_open',ptr,[C.c_char_p,C.c_char_p])(str(image).encode(),None)
if not bd:raise RuntimeError('Cannot open local Blu-ray ISO')
try:
    count=api('bd_get_titles',C.c_uint32,[ptr,C.c_uint8,C.c_uint32])(bd,0,0)
    assert 0<count<100
    get=api('bd_get_title_info',C.POINTER(TitleHeader),[ptr,C.c_uint32,C.c_uint])
    free=api('bd_free_title_info',None,[C.POINTER(TitleHeader)])
    select=api('bd_select_title',C.c_int,[ptr,C.c_uint32])
    seek=api('bd_seek_chapter',C.c_uint64,[ptr,C.c_uint])
    read=api('bd_read',C.c_int,[ptr,ptr,C.c_int])
    buffer=C.create_string_buffer(4*1024*1024)
    for index in range(count):
        info=get(bd,index,0);assert info
        t=info.contents;playlist,chapters,duration=t.playlist,t.chapter_count,t.duration/90000;free(info)
        assert 0<chapters<1000
        row={'playlist':playlist,'chapters':chapters,'duration':duration}
        report['playlists'].append(row)
        assert select(bd,index)==1
        for chapter in range(chapters):
            offset=seek(bd,chapter);length=read(bd,buffer,len(buffer));assert length>0
            sample=out/'entry-sample.m2ts';sample.write_bytes(buffer.raw[:length])
            if chapter==0:
                probe=subprocess.run([str(ffmpeg.with_name('ffprobe.exe')),'-v','error','-count_packets','-show_entries','stream=codec_name,codec_type,width,height,r_frame_rate,profile,level,sample_rate,channels,nb_read_packets','-of','json',str(sample)],capture_output=True,text=True,timeout=20,creationflags=subprocess.CREATE_NO_WINDOW)
                assert probe.returncode==0
                streams=json.loads(probe.stdout)['streams']
                audio=[s for s in streams if s.get('codec_type')=='audio']
                assert audio and all(int(s.get('nb_read_packets',0))>0 for s in audio),'Missing actual audio packets'
                row['streams']=streams
            result=subprocess.run([str(ffmpeg),'-hide_banner','-v','error','-i',str(sample),'-map','0:v:0','-frames:v','1','-f','framemd5','pipe:1'],capture_output=True,text=True,timeout=20,creationflags=subprocess.CREATE_NO_WINDOW)
            label=f'{playlist:05}-chapter-{chapter+1}'
            (out/(label+'.log')).write_text(result.stdout+result.stderr,encoding='utf-8')
            assert result.returncode==0 and any(line.startswith('0,') for line in result.stdout.splitlines()),'No independent frame at '+label
            report['entries'].append({'playlist':playlist,'chapter':chapter+1,'titleOffset':offset,'bytes':length,'decodedFrame':True});save()
            print('PASS independent ISO frame '+label,flush=True)
    after=image.stat();assert after.st_size==original.st_size and after.st_mtime_ns==original.st_mtime_ns
    report['complete']=True;save()
finally:api('bd_close',None,[ptr])(bd)
