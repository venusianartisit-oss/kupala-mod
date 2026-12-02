# X287 (28.11, PM): pack every *.txt of one folder into one ERA pac (LOD v500, stored, sorted by name).
# Usage: python mk_lang_pac.py <folder with uk txt> <out.pac>
# Same layout as our working kupala_ui_uk.pac / kupala_dlg.pac. Prints name, size, SHA-256 of the pac.
import struct, sys, os, hashlib
src, out = sys.argv[1], sys.argv[2]
names = sorted([n for n in os.listdir(src) if n.lower().endswith('.txt') and os.path.isfile(os.path.join(src, n))], key=str.lower)
if not names: raise SystemExit('no txt files in ' + src)
files = []
for n in names:
    b = n.encode('ascii')
    if len(b) > 15: raise SystemExit('name too long for LOD: ' + n)
    files.append((b, open(os.path.join(src, n), 'rb').read()))
off = 92 + 32 * len(files); ents = b''; data = b''
for b, d in files:
    ents += b + b'\0' * (16 - len(b)) + struct.pack('<IIII', off + len(data), len(d), 0, 0)
    data += d
pac = b'LOD\0' + struct.pack('<II', 500, len(files)) + b'\0' * 80 + ents + data
open(out, 'wb').write(pac)
for b, d in files: print('%-16s %7d' % (b.decode(), len(d)))
print('files', len(files), 'bytes', len(pac), 'sha256', hashlib.sha256(pac).hexdigest().upper())
