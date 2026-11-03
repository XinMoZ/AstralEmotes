"""Deterministic catalog: preserve PNGs; decode GIF timing/composited frames into PNG atlases."""
from pathlib import Path
from PIL import Image
import json, math, shutil

root = Path(__file__).resolve().parents[1]
source = root.parent / 'starengine-emotes'
output = root / 'assets'
output.mkdir(exist_ok=True)
existing = json.loads((output / 'catalog.json').read_text(encoding='utf-8')) if (output / 'catalog.json').exists() else []
assert [x['id'] for x in existing] == list(range(len(existing))), 'Non-contiguous catalog'
known = {x['source'] for x in existing}
files = [source / x['source'] for x in existing]
files += sorted(p for p in source.iterdir() if p.suffix.lower() in ('.png', '.gif') and p.name not in known)
assert all(p.is_file() for p in files), 'Existing catalog source is missing; never renumber assets'
catalog = []
gifs = {p.stem: i for i, p in enumerate(files) if p.suffix.lower() == ".gif"}
for index, path in enumerate(files):
    stem = f'emote_{index:03}'
    with Image.open(path) as im:
        if path.suffix.lower() == '.png' and getattr(im, 'n_frames', 1) > 1 and path.stem in gifs:
            catalog.append(dict(id=index, source=path.name, frames=im.n_frames, alias=gifs[path.stem]))
            for ext in ('png', 'json'):
                (output / (stem + '.' + ext)).unlink(missing_ok=True)
            continue
        width, height = im.size
        if getattr(im, 'n_frames', 1) > 1:
            scale = min(1, 192 / max(width, height))
            width, height = round(width * scale), round(height * scale)
        count = getattr(im, 'n_frames', 1)
        columns = min(count, max(1, 2048 // width))
        if count == 1:
            shutil.copyfile(path, output / (stem + '.png'))
            durations = [1000]
        else:
            atlas = Image.new('RGBA', (columns * width, math.ceil(count / columns) * height))
            durations = []
            for frame in range(count):
                im.seek(frame)
                durations.append(max(20, im.info.get('duration', 100)))
                atlas.paste(im.convert('RGBA').resize((width, height), Image.Resampling.LANCZOS), ((frame % columns) * width, (frame // columns) * height))
            assert atlas.height <= 16384
            atlas.save(output / (stem + '.png'))
        meta = dict(width=width, height=height, columns=columns, durations=durations)
        (output / (stem + '.json')).write_text(json.dumps(meta), encoding='utf-8')
        catalog.append(dict(id=index, source=path.name, frames=count))
(output / 'catalog.json').write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding='utf-8')
print(f'Prepared {len(files)} emotes; {sum(x["frames"] > 1 for x in catalog)} animations')
