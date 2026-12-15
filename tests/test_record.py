"""tools/record.sh with a stand-in ffmpeg that records its arguments and waits for its quit key, and,
where a real ffmpeg is installed, with ffmpeg's own test pattern in place of the screen. Captures
nothing. Runs in the cloud and in Git Bash on Windows: python -I -B tests/test_record.py"""
from pathlib import Path
import os
import shutil
import subprocess
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[1]
RECORD = ROOT / 'tools' / 'record.sh'
FAKE = '''#!/usr/bin/env bash
if [[ ${1:-} == -hide_banner && ${2:-} == -filters ]]; then
  [[ -n ${FAKE_DDAGRAB:-} ]] && echo ' ... ddagrab           |->V       Grab Windows Desktop images'
  exit 0
fi
printf '%s\\n' "$@" > "$FAKE_ARGS"
# Like ffmpeg: 'q' on stdin finishes the clip. FAKE_DEAF ignores it, to test the forced stop.
while IFS= read -r -n 1 -t 60 key; do
  if [[ $key == q && -z ${FAKE_DEAF:-} ]]; then
    echo finished > "$FAKE_ARGS.quit"
    exit 0
  fi
done
[[ -n ${FAKE_DEAF:-} ]] && sleep 60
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
        for fixed in ('-an', 'libx264'):
            self.assertIn(fixed, args)
        self.assertNotIn('-nostdin', args)     # stdin is the script's own pipe for the quit key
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
        self.assertIn('Stopped. Clip:', text)
        self.assertEqual(Path(str(self.args) + '.quit').read_text().strip(), 'finished')
        self.assertIn('No recording is running', self.record('status')[1])
        self.assertIn('No recording is running', self.record('stop')[1])

    def test_stop_forces_only_after_the_wait(self):
        self.started(env=dict(self.env, FAKE_DEAF='1'))
        code, text = self.record('stop', env=dict(self.env, FROSTLENS_RECORD_STOP_WAIT='2'))
        self.assertEqual(code, 0, text)
        self.assertIn('Stopped by force after 2 s', text)
        self.assertFalse(Path(str(self.args) + '.quit').exists())
        self.assertIn('No recording is running', self.record('status')[1])

    @unittest.skipUnless(shutil.which('ffmpeg') and shutil.which('ffprobe'), 'no ffmpeg/ffprobe installed')
    def test_real_ffmpeg_stop_keeps_every_frame(self):
        env = dict(self.env, FROSTLENS_FFMPEG='ffmpeg', FROSTLENS_RECORD_GRAB='testsrc')
        code, text = self.record('start', '1', env=env)
        self.assertEqual(code, 0, text)
        clip = text.strip().rsplit(': ', 1)[1]
        time.sleep(5)
        code, text = self.record('stop', env=env)
        self.assertEqual(code, 0, text)
        self.assertIn('Stopped. Clip:', text)
        if os.name == 'nt' and clip.startswith('/'):
            clip = subprocess.run([shutil.which('bash') or 'bash', '-c', 'cygpath -w "$1"', '_', clip],
                                  capture_output=True, text=True).stdout.strip()
        probe = subprocess.run(['ffprobe', '-v', 'warning', '-count_frames', '-select_streams', 'v',
                                '-show_entries', 'stream=nb_read_frames:format=duration', '-of', 'default=nw=1',
                                clip], capture_output=True, text=True, timeout=60)
        self.assertEqual(probe.stderr.strip(), '', 'ffprobe warned: ' + probe.stderr)   # e.g. "ended prematurely"
        values = dict(line.split('=', 1) for line in probe.stdout.split())
        frames, seconds = int(values['nb_read_frames']), float(values['duration'])
        # About 6 s ran (1 s start-up, 5 s wait, up to 1 s for the quit key): 10 frames a second,
        # and the clip's length is what was recorded, not the 60 s limit.
        self.assertTrue(45 <= frames <= 90, frames)
        self.assertAlmostEqual(seconds, frames / 10, delta=0.2)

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
