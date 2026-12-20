"""호스트와 도구의 빌드 디렉터리가 서로 떨어져 있어도 쓸 수 있는 시험 포장기."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import zipfile

FILES = {
    'Assets': ['Sa.Core', 'KedStoryAssets'],
    'Director': ['Ked.Progression', 'Vn.Authoring', 'StoryDirector'],
    'Tools': ['Ked.Presentation.Core', 'St.Spec', 'St.Authoring', 'St.App'],
}


def pack(tool, version, files, key, output, contract=4):
    manifest = json.dumps(dict(Tool=tool, Version=version, Contract=contract,
        Avalonia='12.1.1', Files={name: hashlib.sha256(data).hexdigest()
                                  for name, data in files.items()}), sort_keys=True).encode()
    signature = subprocess.run(['openssl', 'dgst', '-sha256', '-sign', str(key)],
                               input=manifest, capture_output=True, check=True).stdout
    with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED) as archive:
        archive.writestr('module.json', manifest)
        archive.writestr('signature.bin', signature)
        for name, data in files.items():
            archive.writestr(name, data)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('tool', choices=FILES)
    parser.add_argument('version')
    parser.add_argument('directory', type=Path)
    parser.add_argument('key', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    files = {f'{name}.dll': (args.directory / f'{name}.dll').read_bytes()
             for name in FILES[args.tool]}
    pack(args.tool, args.version, files, args.key, args.output)
