from __future__ import annotations
import concurrent.futures
import io
import json
import math
from pathlib import Path
import urllib.request
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
API = 'https://api.github.com/repos/tonybaloney/vscode-pets'
RAW = 'https://raw.githubusercontent.com/tonybaloney/vscode-pets/main/'
BLOB = 'https://github.com/tonybaloney/vscode-pets/blob/main/'
HEADERS = {'User-Agent': 'Desktop-Pet-Asset-Collector/1.0'}
for sub in ['透明PNG_单张', '动作PNG_逐帧', '来源与说明/原始GIF']:
    (ROOT / sub).mkdir(parents=True, exist_ok=True)


def fetch(url):
    error = None
    for _ in range(2):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=20) as response:
                return response.read()
        except Exception as exc:
            error = exc
    raise RuntimeError(f'{url}: {error}')


tree = json.loads(fetch(API + '/git/trees/main?recursive=1'))
paths = {entry['path'] for entry in tree['tree'] if entry['type'] == 'blob'}
pets = [
    ('01_柴犬', 'dog', 'akita'),
    ('02_黑狗', 'dog', 'black'),
    ('03_白狗', 'dog', 'white'),
    ('04_红狐狸', 'fox', 'red'),
    ('05_白狐狸', 'fox', 'white'),
    ('06_大熊猫', 'panda', 'black'),
    ('07_棕色熊猫', 'panda', 'brown'),
    ('08_绿色海龟', 'turtle', 'green'),
    ('09_橙色海龟', 'turtle', 'orange'),
    ('10_小白鸡', 'chicken', 'white'),
    ('11_小黄鸭', 'rubber-duck', 'yellow'),
    ('12_玄凤鹦鹉', 'cockatiel', 'gray'),
]
extra_actions = {'01_柴犬', '04_红狐狸', '06_大熊猫', '08_绿色海龟'}
action_names = {'idle': '待机', 'walk': '走路', 'run': '跑步'}
tasks = []
for name, animal, color in pets:
    actions = ['idle', 'walk', 'run'] if name in extra_actions else ['idle']
    for action in actions:
        source = f'media/{animal}/{color}_{action}_8fps.gif'
        if source not in paths:
            candidates = sorted(p for p in paths if p.startswith(f'media/{animal}/') and p.endswith(f'_{action}_8fps.gif'))
            if not candidates:
                raise RuntimeError(f'No {action} image for {name}')
            source = candidates[0]
        tasks.append((name, action, source))

images = {}
with concurrent.futures.ThreadPoolExecutor(max_workers=6) as pool:
    futures = {pool.submit(fetch, RAW + source): (name, action, source) for name, action, source in tasks}
    for future in concurrent.futures.as_completed(futures):
        name, action, source = futures[future]
        data = future.result()
        images[(name, action)] = data
        output = ROOT / '来源与说明' / '原始GIF' / f'{name}_{action}.gif'
        output.write_bytes(data)
        print(f'Downloaded {name} {action}: {len(data)} bytes', flush=True)

# Keep the original credit and license files with the downloads.
for source, filename in [
    ('docs/credits.md', '原始作者署名.md'),
    ('LICENSE', '仓库MIT许可.txt'),
    ('media/dog/license.txt', '狗狗素材单独许可.txt'),
]:
    (ROOT / '来源与说明' / filename).write_bytes(fetch(RAW + source))

manifest = []
static_paths = []
frame_count = 0
for name, animal, color in pets:
    with Image.open(io.BytesIO(images[(name, 'idle')])) as animation:
        frames = [frame.convert('RGBA').copy() for frame in ImageSequence.Iterator(animation)]
    candidates = [frame for frame in frames if frame.getchannel('A').getbbox()]
    if not candidates:
        raise RuntimeError(f'Empty image: {name}')
    representative = candidates[0]
    bbox = representative.getchannel('A').getbbox()
    cropped = representative.crop(bbox)
    scale = max(1, min(224 // cropped.width, 224 // cropped.height))
    enlarged = cropped.resize((cropped.width * scale, cropped.height * scale), Image.Resampling.NEAREST)
    canvas = Image.new('RGBA', (256, 256), (0, 0, 0, 0))
    canvas.alpha_composite(enlarged, ((256 - enlarged.width) // 2, 240 - enlarged.height))
    output = ROOT / '透明PNG_单张' / f'{name}.png'
    canvas.save(output)
    static_paths.append((name, output))
    print(f'PNG {name}: 256x256, transparent', flush=True)
    pet_record = {'name': name, 'png': str(output.relative_to(ROOT)), 'source': '', 'actions': []}
    for task_name, action, source in tasks:
        if task_name != name:
            continue
        if action == 'idle':
            pet_record['source'] = BLOB + source
        if name not in extra_actions:
            continue
        folder = ROOT / '动作PNG_逐帧' / name / action_names[action]
        folder.mkdir(parents=True, exist_ok=True)
        durations = []
        with Image.open(io.BytesIO(images[(name, action)])) as animation:
            for index, frame in enumerate(ImageSequence.Iterator(animation)):
                rgba = frame.convert('RGBA')
                rgba.save(folder / f'{index:03d}.png')
                durations.append(int(frame.info.get('duration', 125)))
                frame_count += 1
        timing = {'source': BLOB + source, 'canvas': list(rgba.size), 'loop': True, 'frames': [{'file': f'{i:03d}.png', 'duration_ms': duration} for i, duration in enumerate(durations)]}
        (folder / '播放顺序.json').write_text(json.dumps(timing, ensure_ascii=False, indent=2), encoding='utf-8')
        pet_record['actions'].append({'action': action_names[action], 'frames': len(durations), 'source': BLOB + source})
    manifest.append(pet_record)

# Build a labeled preview; pet PNG files retain their transparent backgrounds.
font_path = Path('C:/Windows/Fonts/msyh.ttc')
font = ImageFont.truetype(str(font_path), 23) if font_path.exists() else ImageFont.load_default(size=23)
small_font = ImageFont.truetype(str(font_path), 18) if font_path.exists() else ImageFont.load_default(size=18)
columns, cell_w, cell_h = 4, 280, 300
rows = math.ceil(len(static_paths) / columns)
preview = Image.new('RGB', (columns * cell_w, rows * cell_h + 72), '#eef2f7')
draw = ImageDraw.Draw(preview)
draw.text((26, 20), '桌面宠物 PNG 素材 · 12 款透明背景', font=font, fill='#253246')
for index, (name, path) in enumerate(static_paths):
    x, y = (index % columns) * cell_w, 72 + (index // columns) * cell_h
    draw.rounded_rectangle((x + 8, y + 2, x + cell_w - 8, y + cell_h - 8), radius=14, fill='white')
    with Image.open(path) as img:
        preview.paste(img, (x + 12, y + 2), img)
    text = name.split('_', 1)[1]
    box = draw.textbbox((0, 0), text, font=small_font)
    draw.text((x + (cell_w - (box[2] - box[0])) // 2, y + 264), text, font=small_font, fill='#334155')
preview.save(ROOT / '素材总览.png')

notes = '''桌面宠物 PNG 素材\n\n透明PNG_单张：12 款角色，各 256×256 像素，透明背景，已用最近邻方式按整数倍放大像素画。\n动作PNG_逐帧：柴犬、红狐狸、大熊猫、绿色海龟的待机、走路、跑步图片。每个动作保留原始画布尺寸和帧顺序，避免动作播放时角色抖动。播放顺序.json 中记录了每帧的时间。\n素材总览.png：角色预览图，预览底色不属于角色原图。\n来源与说明/原始GIF：下载的原始动作图片。\n\n来源：VS Code Pets\nhttps://github.com/tonybaloney/vscode-pets\n原始作者署名：https://github.com/tonybaloney/vscode-pets/blob/main/docs/credits.md\n\n作者：\n狗狗原始素材：NVPH Studio；柴犬素材：Kevin Huang。\n狐狸：Elthen。\n熊猫：Jessie Ferris。\n海龟：enkeefe。\n小黄鸭、玄凤鹦鹉：Marc Duiker。\n其他素材署名以保留的原始作者署名文件及来源仓库为准。\n\n许可：仓库的 MIT 许可与狗狗素材的单独许可均已保留。狗狗目录声明使用 CC BY-ND 4.0（署名、禁止分发改编作品）。素材的具体授权以原作者及来源目录说明为准，不将所有角色一概标为 MIT 或 CC0。\n\n每张图的下载地址和动作信息见 素材清单.json。\n'''
(ROOT / '来源和使用说明.txt').write_text(notes, encoding='utf-8-sig')
(ROOT / '来源与说明' / '素材清单.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')

pngs = list((ROOT / '透明PNG_单张').glob('*.png')) + list((ROOT / '动作PNG_逐帧').rglob('*.png'))
for path in pngs:
    with Image.open(path) as img:
        img.load()
        if img.format != 'PNG' or 'A' not in img.getbands() or img.getchannel('A').getextrema()[0] != 0:
            raise RuntimeError(f'Invalid or non-transparent PNG: {path}')
print(json.dumps({'folder': str(ROOT), 'characters': len(static_paths), 'animation_frames': frame_count, 'verified_transparent_pngs': len(pngs), 'preview': str(ROOT / '素材总览.png')}, ensure_ascii=False), flush=True)
