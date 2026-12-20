"""Check every published manifest and the source hash used for the integrated recording."""
from pathlib import Path
import gzip, hashlib, json
root=Path.cwd()
def digest(path):
    with (gzip.open(str(path)+'.gz','rb') if not path.exists() else path.open('rb')) as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()
runs=files=0
for folder in ('examples','rebuild'):
    for p in sorted((root/'evidence'/folder).glob('*/manifest.json')):
        runs+=1
        for rel, expected in json.loads(p.read_text())['files'].items():
            assert digest(p.parent/rel)==expected, str(p.parent/rel)
            files+=1
print('PASS',runs,'manifests,',files,'recorded files')
paths=['Makefile','Portfolio.csproj','packages.lock.json','global.json']
for part in ('register','change-lab','feed-recovery','integration','contracts','fixtures','tools'):
    paths += [p.relative_to(root).as_posix() for p in (root/part).rglob('*') if p.is_file() and not {'.terraform','bin','obj'}.intersection(p.parts) and '.tfstate' not in p.name and not p.name.endswith('.tfplan')]
data=''.join(digest(root/f)+'  '+f+'\n' for f in sorted(paths))
actual=hashlib.sha256(data.encode('utf8')).hexdigest()
m=json.loads((root/'evidence/examples/20261220T212646605-51a1db1f/manifest.json').read_text())
assert actual==m['source']==m['end_source'],actual
print('PASS',len(paths),'native inputs,',actual)
