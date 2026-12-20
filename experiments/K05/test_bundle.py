import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
import zipfile

import bundle


class OfflineBundleTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.base = self.root / 'base.zip'
        self.output = self.root / 'out.zip'
        tools = Path(__file__).resolve().parents[2] / 'src/Kl.App/tools.json'
        with zipfile.ZipFile(self.base, 'w') as z:
            for name in bundle.BASE:
                z.writestr(name, tools.read_bytes() if name == 'tools.json' else b'test')
        pins = patch.dict(bundle.RELEASES)
        pins.start()
        self.addCleanup(pins.stop)
        for folder in bundle.RELEASES:
            self.release(folder)

    def release(self, folder, omit=None, extra=None):
        tool, version, run, _ = bundle.RELEASES[folder]
        directory = self.root / folder
        directory.mkdir(exist_ok=True)
        archive = directory / 'release.zip'
        with zipfile.ZipFile(archive, 'w') as z:
            for name in {run} | bundle.EXTRA.get(folder, set()):
                if name != omit:
                    z.writestr(name, b'example')
            if extra:
                z.writestr(extra, b'test')
        package = dict(asset=archive.name, run=run, sha256=hashlib.sha256(archive.read_bytes()).hexdigest())
        raw = json.dumps(dict(format='ked-release/1', tool=tool, version=version, packages={'win-x64': package})).encode()
        (directory / 'release.json').write_bytes(raw)
        bundle.RELEASES[folder] = tool, version, run, hashlib.sha256(raw).hexdigest()

    def build(self):
        bundle.bundle(self.base, self.root, self.output)

    def test_portable_executables_and_no_user_state(self):
        self.build()
        with zipfile.ZipFile(self.output) as z:
            self.assertIn('studio/first-sample', z.namelist())
            self.assertNotIn('state.json', z.namelist())
            self.assertEqual(b'dune_bazaar\n', z.read('tools/ked-presentation-runtime/0.6.0/sample-start.txt'))
            for tool, version, run, _ in bundle.RELEASES.values():
                self.assertIn(f'tools/{tool}/{version}/{run}', z.namelist())
        before = self.output.read_bytes()
        with self.assertRaises(FileExistsError):
            self.build()
        self.assertEqual(before, self.output.read_bytes())

    def test_rejects_extra_state_in_base(self):
        with zipfile.ZipFile(self.base, 'a') as z:
            z.writestr('state.json', '{}')
        with self.assertRaises(ValueError):
            self.build()
        self.assertFalse(self.output.exists())

    def test_rejects_corruption_before_publication(self):
        for name in ['release.json', 'release.zip']:
            with self.subTest(name=name):
                self.release('director')
                (self.root / 'director' / name).write_bytes(b'changed')
                with self.assertRaisesRegex(ValueError, '지문 불일치'):
                    self.build()
                self.assertFalse(self.output.exists())

    def test_missing_files_conflicts_and_unsafe_paths(self):
        for folder, omit, extra in [('tools', 'st.exe', None), ('player', 'sample-project/ked-project.json', None),
                                    ('player', None, 'kedplayer.exe'), ('player', None, '..\\state.json')]:
            with self.subTest(folder=folder, omit=omit, extra=extra):
                self.release(folder, omit, extra)
                with self.assertRaises(ValueError):
                    self.build()
                self.assertFalse(self.output.exists())
                self.release(folder)
