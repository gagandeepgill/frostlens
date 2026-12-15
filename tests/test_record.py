"""tools/record.sh with a stand-in ffmpeg that records its arguments and waits. Captures nothing.
Runs in the cloud and in Git Bash on Windows: python -I -B tests/test_record.py"""
from pathlib import Path
import os
import shutil
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
RECORD = ROOT / 'tools' / 'record.sh'
FAKE = '''#!/usr/bin/env bash
if [[ ${1:-} == -hide_banner && ${2:-} == -filters ]]; then
  [[ -n ${FAKE_DDAGRAB:-} ]] && echo ' ... ddagrab           |->V       Grab Windows Desktop images'
  exit 0
fi
printf '%s\\n' "$@" > "$FAKE_ARGS"
exec sleep 60
'''


class RecordTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.top = Path(folder.name)
        self.out = self.top / 'Videos' / 'FrostLensCaptures'
        self.args = self.top / 'args.txt'
        fake = self.top / 'bin' / 'ffmpeg'
        fake.parent.mkdir()
        fake.write_text(FAKE, newline='\n')
        fake.chmod(0o755)
        self.env = dict(os.environ, FROSTLENS_RECORD_OUT=self.out.as_posix(),
                        FROSTLENS_RECORD_STATE=(self.top / 'state').as_posix(),
                        FROSTLENS_FFMPEG=fake.as_posix(), FAKE_ARGS=self.args.as_posix())
        self.env.pop('FAKE_DDAGRAB', None)
        self.addCleanup(self.record, 'stop')

    def record(self, *args, env=None):
        done = subprocess.run([shutil.which('bash') or 'bash', RECORD.as_posix(), *args], capture_output=True,
                              text=True, env=env or self.env, timeout=60)
        return done.returncode, done.stdout + done.stderr

    def started(self, *args, env=None):
        code, text = self.record('start', *args, env=env)
        self.assertEqual(code, 0, text)
        self.assertIn('Recording the screen at 10 fps', text)
        return self.args.read_text().split('\n')

    def test_start_status_stop(self):
        args = self.started()
        self.assertEqual(args[args.index('-t') + 1], '600')        # 10 minutes by default
        self.assertIn('gdigrab', args)
        self.assertEqual(args[args.index('-framerate') + 1], '10')
        for fixed in ('-nostdin', '-an', 'libx264'):
            self.assertIn(fixed, args)
        clip = Path(args[-2])
        self.assertEqual(clip.parent.as_posix(), self.out.as_posix())
        self.assertEqual(clip.suffix, '.mkv')
        code, text = self.record('status')
        self.assertEqual(code, 0)
        self.assertIn('Recording until', text)
        code, text = self.record('start')
        self.assertNotEqual(code, 0)
        self.assertIn('already running', text)
        code, text = self.record('stop')
        self.assertEqual(code, 0, text)
        self.assertIn('Stopped', text)
        self.assertIn('No recording is running', self.record('status')[1])
        self.assertIn('No recording is running', self.record('stop')[1])

    def test_minutes_limits(self):
        args = self.started('30')
        self.assertEqual(args[args.index('-t') + 1], '1800')
        self.record('stop')
        for bad in ('0', '31', '90', 'ten', '-5', '5m'):
            code, text = self.record('start', bad)
            self.assertNotEqual(code, 0, bad)
            self.assertIn('minutes must be', text)

    def test_other_arguments_refused(self):
        for args in ((), ('begin',), ('start', '5', 'extra'), ('stop', 'now'), ('status', '-v')):
            code, text = self.record(*args)
            self.assertNotEqual(code, 0, args)
            self.assertIn('usage:', text)
        self.assertFalse(self.args.exists())

    def test_desktop_duplication_when_available(self):
        args = self.started(env=dict(self.env, FAKE_DDAGRAB='1'))
        self.assertEqual(args[args.index('-i') + 1], 'ddagrab=output_idx=0:framerate=10,hwdownload,format=bgra')
        self.assertNotIn('gdigrab', args)

    def test_never_inside_a_checkout(self):
        repo = self.top / 'repo'
        subprocess.run(['git', 'init', '-q', str(repo)], check=True)
        code, text = self.record('start', env=dict(self.env, FROSTLENS_RECORD_OUT=(repo / 'clips').as_posix()))
        self.assertNotEqual(code, 0)
        self.assertIn('inside a git checkout', text)
        self.assertFalse(self.args.exists())

    def test_missing_ffmpeg(self):
        code, text = self.record('start', env=dict(self.env, FROSTLENS_FFMPEG=(self.top / 'none').as_posix()))
        self.assertNotEqual(code, 0)
        self.assertIn('ffmpeg not found', text)


if __name__ == '__main__':
    unittest.main()
