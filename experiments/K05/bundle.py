"""검증한 Studio 기본 ZIP과 고정된 네 릴리스로 Windows 오프라인 시험본을 만든다."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import stat
import tempfile
import zipfile

# release.json 원본의 SHA-256을 고정한다. 각 원본은 다시 ZIP의 SHA-256을 지정한다.
RELEASES = {
    'director': ('ked-story-director', '0.13.1', 'StoryDirector.exe',
                 '8d84c380529dffd3e370ad440fd463548cdcee254b1727e4c5acde1e5f228f90'),
    'assets': ('ked-story-assets', '0.6.0', 'KedStoryAssets.exe',
               'cb718cde9b37428386156a6998368cdd00efe9eeacb85d8053d825e32e0cf828'),
    'tools': ('ked-story-tools', '0.3.0', 'St.App.exe',
              '37c7f672968a4556675e7285ceb07aee9cd82af78ba8ec91bbd8a86cc79c6d4a'),
    'player': ('ked-presentation-runtime', '0.6.0', 'KedPlayer.exe',
               '69992e8fd42a8496b5107a667c04341ceec01ea685b9196627cbeaa4c4e877b4'),
}
BASE = {'KedLauncher.exe', 'tools.json', 'export/KedStart.exe', '먼저 읽어주세요.txt',
        'licenses/StoryDirector.txt', 'licenses/Pretendard-Tools.txt', 'licenses/Pretendard-Assets.txt',
        'studio/Director.zip', 'studio/Assets.zip', 'studio/Tools.zip'}
START_STORY = 'dune_bazaar'
EXTRA = {
    'tools': {'st.exe'},
    'player': {'UnityPlayer.dll', 'KedPlayer_Data/Managed/Assembly-CSharp.dll',
               'sample-project/ked-project.json', 'sample-project/game/motions.json',
               'sample-project/game/emojis.json', 'sample-project/assets/audio/bazaar_theme.wav',
               'sample-project/stories/dune_bazaar/dune_bazaar.vnproject.json',
               'sample-project/stories/dune_bazaar/staging/dune_bazaar_01_bazaar.yarn',
               f'sample-project/game/story/{START_STORY}/{START_STORY}_01.progression.json',
               f'sample-project/game/story/{START_STORY}/{START_STORY}_01_bazaar.yarn'},
}


def copy_files(source, dest, prefix, required):
    seen = set()
    for item in source.infolist():
        name = item.filename.replace('\\', '/')
        parts = name.removesuffix('/').split('/')
        key = name.casefold()
        if (key in seen or ':' in name or stat.S_ISLNK(item.external_attr >> 16)
                or any(not p or p.endswith((' ', '.')) for p in parts)):
            raise ValueError(f'잘못되거나 중복된 항목 {name}')
        seen.add(key)
        if name.endswith('/') or key.endswith('.pdb'):
            continue
        if not item.file_size and name in required:
            raise ValueError(f'비어 있는 필수 파일 {name}')
        with source.open(item) as src, dest.open(prefix + name, 'w') as dst:
            shutil.copyfileobj(src, dst, length=1024 * 1024)
    missing = {prefix + name for name in required}.difference(dest.namelist())
    if missing:
        raise ValueError(f'필수 파일 누락 {missing}')


def add_release(root, folder, dest):
    tool, version, run, digest = RELEASES[folder]
    raw = (root / folder / 'release.json').read_bytes()
    if hashlib.sha256(raw).hexdigest() != digest:
        raise ValueError(f'{tool} release.json 지문 불일치')
    manifest = json.loads(raw)
    package = manifest['packages']['win-x64']
    if (manifest['format'], manifest['tool'], manifest['version'], package['run']) != (
            'ked-release/1', tool, version, run):
        raise ValueError(f'{tool} 릴리스 정보 불일치')
    prefix = f'tools/{tool}/{version}/'
    with (root / folder / package['asset']).open('rb') as stream:
        digest = hashlib.file_digest(stream, 'sha256').hexdigest()
        if digest != package['sha256']:
            raise ValueError(f'{tool} ZIP 지문 불일치')
        stream.seek(0)
        with zipfile.ZipFile(stream) as source:
            copy_files(source, dest, prefix, {run} | EXTRA.get(folder, set()))
    dest.writestr(prefix + 'release.json', raw)
    if folder == 'player':
        dest.writestr(prefix + 'sample-start.txt', START_STORY + '\n')
    print(tool, version, digest)


def bundle(base, releases, output):
    if output.exists():
        raise FileExistsError(output)
    with tempfile.TemporaryDirectory(dir=output.parent) as scratch:
        staged = Path(scratch) / 'bundle.zip'
        with zipfile.ZipFile(staged, 'w', zipfile.ZIP_DEFLATED, compresslevel=3) as dest:
            with zipfile.ZipFile(base) as source:
                if set(source.namelist()) != BASE:
                    raise ValueError('기본 ZIP의 파일 목록을 확인하세요.')
                config = json.loads(source.read('tools.json'))
                if (set(config['tools']) != {v[0] for v in RELEASES.values()}
                        or config['roles']['player'] != RELEASES['player'][0]
                        or config['programs'] != {
                            'player': {'tool': RELEASES['player'][0], 'file': RELEASES['player'][2]},
                            'st': {'tool': RELEASES['tools'][0], 'file': 'st.exe'}}):
                    raise ValueError('tools.json과 릴리스가 일치하지 않습니다.')
                copy_files(source, dest, '', BASE)
            for folder in RELEASES:
                add_release(releases, folder, dest)
            dest.writestr('studio/first-sample', '1\n')
        with zipfile.ZipFile(staged) as archive:
            if archive.testzip() is not None:
                raise ValueError('완성된 ZIP의 CRC 검증 실패')
        output.hardlink_to(staged)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('base', type=Path)
    parser.add_argument('releases', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    bundle(args.base, args.releases, args.output)
