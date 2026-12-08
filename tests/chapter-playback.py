"""Check a neutral two-button DVD ISO: Film starten / chapter button. Never opens a physical drive."""
import ctypes as C
import os
from pathlib import Path
import sys
import time

image = Path(sys.argv[1]).resolve(strict=True)
expected_count = int(sys.argv[2]) if len(sys.argv) > 2 else 2
if image.suffix.lower() != '.iso':
    raise SystemExit('A local test ISO is required')
vlc = Path(os.environ.get('ProgramFiles', 'C:/Program Files')) / 'VideoLAN/VLC'
dll_directory = os.add_dll_directory(str(vlc))
library = C.CDLL(str(vlc / 'libvlc.dll'))
ptr, integer = C.c_void_p, C.c_int

def api(name, result, args):
    method = getattr(library, name)
    method.restype, method.argtypes = result, args
    return method

options = [b'--quiet', b'--no-audio', b'--vout=dummy', b'--no-dvdnav-menu', b'--disc-caching=100']
instance = api('libvlc_new', ptr, [integer, C.POINTER(C.c_char_p)])(len(options), (C.c_char_p * len(options))(*options))
media = api('libvlc_media_new_location', ptr, [ptr, C.c_char_p])(instance, ('dvd:///' + image.as_posix()).encode())
player = api('libvlc_media_player_new_from_media', ptr, [ptr])(media)
get_title = api('libvlc_media_player_get_title', integer, [ptr])
get_chapter = api('libvlc_media_player_get_chapter', integer, [ptr])
navigate = api('libvlc_media_player_navigate', None, [ptr, C.c_uint])
try:
    api('libvlc_media_player_play', integer, [ptr])(player)
    time.sleep(1.5)
    count = api('libvlc_media_player_get_chapter_count_for_title', integer, [ptr, integer])(player, 1)
    assert count == expected_count, f'Expected {expected_count} authored chapters, received {count}'
    print(f'PASS DVD title contains {count} authored chapters', flush=True)
    navigate(player, 2)
    time.sleep(.15)
    navigate(player, 0)
    deadline = time.monotonic() + 1.2
    while time.monotonic() < deadline:
        if get_title(player) == 1 and get_chapter(player) == expected_count - 1:
            print(f'PASS menu chapter button starts title 1, chapter {expected_count}', flush=True)
            break
        time.sleep(.03)
    else:
        raise AssertionError(f'Chapter target failed: title={get_title(player)}, chapter={get_chapter(player)}')
finally:
    api('libvlc_media_player_stop', None, [ptr])(player)
    api('libvlc_media_player_release', None, [ptr])(player)
    api('libvlc_media_release', None, [ptr])(media)
    api('libvlc_release', None, [ptr])(instance)
