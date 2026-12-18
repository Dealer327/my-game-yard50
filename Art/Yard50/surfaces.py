"""Fetch CC0 sources from https://polyhaven.com/a/<id>. No Unity dependencies."""
import hashlib
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import requests


OUT = Path(__file__).resolve().parents[2] / 'Assets' / 'Yard' / 'Surfaces'
MAPS = {
    'asphalt_02': ('Diffuse', 'nor_gl'),
    'worn_asphalt': ('Diffuse',),
    'sparse_grass': ('Diffuse',),
    'rough_concrete': ('Diffuse', 'nor_gl'),
    'brick_wall_001': ('Diffuse', 'nor_gl'),
    'wood_planks_dirt': ('Diffuse',),
    'green_metal_rust': ('Diffuse',),
}


def fetch(name):
    size = '2k' if name == 'asphalt_02' else '1k'
    with requests.Session() as client:
        client.headers['User-Agent'] = 'Yard50 art sources, Unity prototype'
        data = client.get('https://api.polyhaven.com/files/' + name, timeout=20)
        data.raise_for_status()
        for channel in MAPS[name]:
            spec = data.json()[channel][size]['jpg']
            dest = OUT / (name + ('_n' if channel == 'nor_gl' else '') + '.jpg')
            if dest.exists() and hashlib.md5(dest.read_bytes()).hexdigest() == spec['md5']:
                continue
            r = client.get(spec['url'], timeout=45)
            r.raise_for_status()
            if hashlib.md5(r.content).hexdigest() != spec['md5']:
                raise ValueError('Unexpected checksum: ' + name)
            dest.write_bytes(r.content)
            print(dest.name, len(r.content), flush=True)


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(fetch, MAPS))
