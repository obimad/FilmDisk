"""Exercise the actual local DVD ISO with libVLC. No physical-drive access."""
import ctypes as C
import json
import os
from pathlib import Path
import sys
import time
import xml.etree.ElementTree as ET
from collections import deque
from PIL import Image

image = Path(sys.argv[1]).resolve(strict=True)
work = Path(sys.argv[2]).resolve(strict=True)
out = Path(sys.argv[3]).resolve()
out.mkdir(parents=True, exist_ok=True)
if image.suffix.lower() != '.iso':
    raise SystemExit('A local ISO is required')
project = json.loads((work / 'job.json').read_text(encoding='utf-8-sig'))['project']
result = json.loads((work / 'result.json').read_text(encoding='utf-8-sig'))
master = json.loads(Path(str(image) + '.dvd-master.json').read_text(encoding='utf-8-sig'))
films = [m for m in project['Media'] if m['Role'] != 'Intro']
intro = next(m for m in project['Media'] if m['Role'] == 'Intro')
pages = project['Menus']
vlc = Path(os.environ.get('ProgramFiles', 'C:/Program Files')) / 'VideoLAN/VLC'
dll_directory = os.add_dll_directory(str(vlc))
lib = C.CDLL(str(vlc / 'libvlc.dll'))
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
records = []
DEBUG = '--debug' in sys.argv

def wait_for(predicate, seconds=5):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        if predicate():
            return
        time.sleep(.04)
    raise AssertionError('Timed out waiting for actual DVD playback')

class Player:
    def __init__(self, honor_intro=False):
        self.frames = 0
        self.buffer = (C.c_ubyte * (640 * 360 * 4))()
        opts = [b'--verbose=2' if DEBUG else b'--quiet', b'--ignore-config', b'--no-audio', b'--avcodec-hw=none', b'--disc-caching=100']
        opts.append(b'--no-dvdnav-menu' if honor_intro else b'--dvdnav-menu')
        self.instance = api('libvlc_new', ptr, [integer, C.POINTER(C.c_char_p)])(len(opts), (C.c_char_p * len(opts))(*opts))
        self.messages = []
        if DEBUG:
            LOG = C.CFUNCTYPE(None, ptr, integer, ptr, C.c_char_p, ptr)
            crt = C.CDLL('msvcrt')
            formatter = crt._vsnprintf
            formatter.argtypes, formatter.restype = [C.c_char_p, C.c_size_t, C.c_char_p, ptr], integer
            def logger(_, level, context, text, arguments):
                buffer = C.create_string_buffer(8192)
                formatter(buffer, len(buffer)-1, text, arguments)
                self.messages.append(buffer.value.decode('utf-8', 'replace'))
            self.log_callback = LOG(logger)
            api('libvlc_log_set', None, [ptr, LOG, ptr])(self.instance, self.log_callback, None)
        self.media = api('libvlc_media_new_location', ptr, [ptr, C.c_char_p])(self.instance, ('dvd:///' + image.as_posix()).encode())
        self.player = api('libvlc_media_player_new_from_media', ptr, [ptr])(self.media)
        LOCK = C.CFUNCTYPE(ptr, ptr, C.POINTER(ptr))
        UNLOCK = C.CFUNCTYPE(None, ptr, ptr, C.POINTER(ptr))
        DISPLAY = C.CFUNCTYPE(None, ptr, ptr)
        def lock(_, planes):
            planes[0] = C.cast(self.buffer, ptr)
            return None
        def display(*_):
            self.frames += 1
        self.callbacks = (LOCK(lock), UNLOCK(lambda *_: None), DISPLAY(display))
        api('libvlc_video_set_callbacks', None, [ptr, LOCK, UNLOCK, DISPLAY, ptr])(self.player, *self.callbacks, None)
        api('libvlc_video_set_format', None, [ptr, C.c_char_p, C.c_uint, C.c_uint, C.c_uint])(self.player, b'RV32', 640, 360, 640 * 4)
        api('libvlc_media_player_play', integer, [ptr])(self.player)
        wait_for(lambda: self.frames >= 3)

    def save(self, label):
        Image.frombytes('RGB', (640, 360), bytes(self.buffer), 'raw', 'BGRX').save(out / (label + '.png'))

    def close(self):
        api('libvlc_media_player_stop', None, [ptr])(self.player)
        api('libvlc_media_player_release', None, [ptr])(self.player)
        api('libvlc_media_release', None, [ptr])(self.media)
        api('libvlc_release', None, [ptr])(self.instance)
        if DEBUG:
            (out/'debug-vlc.log').write_text('\n'.join(self.messages), encoding='utf-8')

def check(label, **data):
    records.append({'test': label, **data})
    (out / 'result.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    print('PASS ' + label + ' ' + json.dumps(data), flush=True)

def route(page_index, target_index, start):
    # Read the authored remote-control graph, then verify its actions in the player.
    nodes = ET.parse(work / ('spumux_' + str(page_index) + '.xml')).findall('.//button')
    graph = {node.attrib['name']: node.attrib for node in nodes}
    queue, seen = deque([(start, [])]), {start}
    while queue:
        current, steps = queue.popleft()
        if current == 'b' + str(target_index + 1):
            return steps
        for direction, code in [('up', 1), ('down', 2), ('left', 3), ('right', 4)]:
            next_node = graph[current][direction]
            if next_node not in seen:
                seen.add(next_node)
                queue.append((next_node, steps + [code]))
    raise AssertionError('Menu button unreachable with remote control')

def synchronize_selection(page_index):
    # Vmem video callbacks are not a reliable source of DVD-SPU selection state.
    # Find a remote-control sequence that leads ALL possible starting buttons
    # to the same button. No assumption about inherited menu selection is needed.
    nodes = ET.parse(work / ('spumux_' + str(page_index) + '.xml')).findall('.//button')
    graph = {node.attrib['name']: node.attrib for node in nodes}
    initial = frozenset(graph)
    queue, seen = deque([(initial, [])]), {initial}
    while queue:
        current, steps = queue.popleft()
        if len(current) == 1:
            return steps, next(iter(current))
        for direction, code in [('up', 1), ('down', 2), ('left', 3), ('right', 4)]:
            target = frozenset(graph[name][direction] for name in current)
            if target not in seen:
                seen.add(target)
                queue.append((target, steps + [code]))
    raise AssertionError('Cannot normalize selection without guessing')

def activate(player, page_index, button_index):
    reset, start = synchronize_selection(page_index)
    for direction in reset + route(page_index, button_index, start):
        navigate(player.player, direction)
        time.sleep(.08)
    navigate(player.player, 0)
    time.sleep(.2)

first = Player(honor_intro=True)
try:
    assert get_title(first.player) == len(films) + 1, 'Intro must be the first title'
    first.save('intro')
    check('intro-first', title=get_title(first.player), decodedFrames=first.frames)
    wait_for(lambda: get_title(first.player) == 0, intro['Info']['DurationSeconds'] + 6)
    time.sleep(.4)
    first.save('main-menu')
    check('intro-returns-main-menu', decodedFrames=first.frames)
finally:
    first.close()

main_buttons = [e for e in pages[0]['Elements'] if e['Kind'] == 'Button']
bonus_open = next(i for i, e in enumerate(main_buttons) if e['Action'] == 'OpenMenu')
bonus_page = next(i for i, page in enumerate(pages) if page['Id'] == main_buttons[bonus_open]['TargetId'])
bonus_buttons = [e for e in pages[bonus_page]['Elements'] if e['Kind'] == 'Button']

for index, button in enumerate(bonus_buttons):
    player = Player()
    try:
        assert get_title(player.player) == 0
        activate(player, 0, bonus_open)
        player.save('bonus-menu')
        activate(player, bonus_page, index)
        if button['Action'] == 'Back':
            wait_for(lambda: get_title(player.player) == 0)
            player.save('back-main-menu')
            start_index = next(i for i, e in enumerate(main_buttons) if e['Action'] == 'PlayFilm')
            activate(player, 0, start_index)
            wait_for(lambda: get_title(player.player) == 1)
            check('bonus-back-main-start', decodedFrames=player.frames)
        else:
            expected_title = next(i for i, film in enumerate(films) if film['Id'] == button['TargetId']) + 1
            previous = player.frames
            wait_for(lambda: get_title(player.player) == expected_title and player.frames >= previous + 3)
            expected_duration = films[expected_title-1]['Info']['DurationSeconds']
            wait_for(lambda: abs(get_length(player.player)/1000 - expected_duration) < 1.5 and get_time(player.player) > 500)
            print('CHECK bonus end seek ' + json.dumps({'button': button['Text'], 'length':get_length(player.player), 'before':get_time(player.player)}), flush=True)
            # libdvdnav rejects a seek into the final fractional TMAP interval
            # (observed: idx=201, entries=201). Play the last five seconds through
            # the real end instead; this actually exercises the PGC post-command.
            set_time(player.player, get_length(player.player) - 5000)
            wait_for(lambda: get_title(player.player) == 0 or get_time(player.player) >= (expected_duration-8)*1000)
            print('CHECK bonus after seek ' + json.dumps({'title':get_title(player.player), 'time':get_time(player.player)}), flush=True)
            wait_for(lambda: get_title(player.player) == 0, 12)
            check('bonus-button-and-return', button=button['Text'], title=expected_title, decodedFrames=player.frames)
    finally:
        player.close()

player = Player()
try:
    set_title(player.player, 1)
    wait_for(lambda: get_title(player.player) == 1 and get_time(player.player)>500)
    chapters = result['resolvedDvdChapters'][0]['seconds']
    count = api('libvlc_media_player_get_chapter_count_for_title', integer, [ptr, integer])(player.player, 1)
    assert count == len(chapters), (count, len(chapters))
    for index, seconds in enumerate(chapters):
        previous = player.frames
        set_chapter(player.player, index)
        wait_for(lambda: get_chapter(player.player) == index and player.frames >= previous + 4 and abs(get_time(player.player) / 1000 - seconds) < 1.5)
        check('main-chapter', chapter=index + 1, seconds=seconds, decodedFrames=player.frames)
    set_time(player.player, int((master['time'] - 3) * 1000))
    wait_for(lambda: abs(get_time(player.player) / 1000 - (master['time'] - 3)) < 1)
    previous = player.frames
    wait_for(lambda: get_time(player.player) / 1000 >= master['time'] + 3, 10)
    assert player.frames >= previous + 100, 'Video frames must continue across the logical layer boundary'
    check('continuous-video-around-planned-layer-break', time=master['time'], l0Sectors=master['l0Sectors'], additionalFrames=player.frames-previous, physicalPlayerApproved=False)
finally:
    player.close()

print('PASS actual master ISO playback checks complete; physical DVD test still required', flush=True)
