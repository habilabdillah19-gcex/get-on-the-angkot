"""Writes the import settings of the textures: compressed for the graphics chip, with mipmaps, normal maps marked.

  python3 tools/import_settings.py && godot --headless --path godot --import
Run it after adding a texture; Godot creates the .import file on its first import."""
import re
from pathlib import Path

TEXTURES = Path(__file__).resolve().parents[1] / 'godot/art/textures'
# read from less than two metres, or full of small letters
FINE = ('Asphalt', 'Pavers', 'Decals', 'Signs', 'Dial', 'Leaves')

for p in sorted(TEXTURES.glob('*.import')):
    name = p.name[:-7]
    sky = name.endswith('.hdr')
    values = {
        'compress/mode': 0 if sky else 2,
        'compress/high_quality': str(name.startswith(FINE)).lower(),
        'compress/normal_map': 1 if name.endswith('_N.jpg') else 0,
        'mipmaps/generate': str(not sky).lower(),
        'mipmaps/preserve_alpha_test_coverage': str(name == 'Leaves.png').lower(),
        'mipmaps/alpha_test_threshold': 0.45,
        'detect_3d/compress_to': 0,
    }
    text = p.read_text()
    for key, value in values.items():
        text, found = re.subn(rf'^{re.escape(key)}=.*$', f'{key}={value}', text, flags=re.M)
        assert found == 1, (name, key)
    p.write_text(text)
