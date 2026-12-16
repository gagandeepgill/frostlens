"""tools/press_report.py against a made-up press log in the documented line format.
No real log is read. Runs in the cloud and in Git Bash on Windows: python -I -B tests/test_press_report.py"""
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / 'tools' / 'press_report.py'
LOG = '''2026-12-15 12:03:55.010 start build 4b05e02, I on, Alt on, Shift on, tracking on, reads kept
2026-12-15 12:03:55.200 game 2560x1369
2026-12-15 12:04:02.471 I read 212 ms status 10/10 slots checked, pending amulet,boots,ring2
2026-12-15 12:04:09.102 Alt no read released after 90 ms, reads at 125 ms
2026-12-15 12:04:10.660 Alt no read pointer moved 9 px before the read
2026-12-15 12:04:12.218 Alt read 187 ms slot amulet, item amulet, outcome Not saved, detail Rolls unclear. Check the worn item., status Stats found • 4 matches, pending boots,ring2 crop 20261215-120412-218-alt
2026-12-15 12:04:14.930 Alt read 201 ms slot amulet, item amulet, outcome Not saved, detail Slot unclear. Reopen with I, retry Alt., status Stats found • 2 matches, pending boots,ring2 crop 20261215-120414-930-alt
2026-12-15 12:04:17.345 Alt read 179 ms slot amulet, item amulet, outcome Saved, status Stats found • 4 matches, pending boots,ring2 crop 20261215-120417-345-alt
2026-12-15 12:04:21.800 Alt no read key already down when the game came to the front
2026-12-15 12:04:25.117 Shift read dropped, key released, after 140 ms crop 20261215-120425-117-shift
2026-12-15 12:04:31.552 Shift read 240 ms item quiver, verdict keep, worn left, status Release Shift to clear, pending none crop 20261215-120431-552-shift
2026-12-15 12:04:33.000 Shift read 230 ms status Need two readable items of the same type, pending none
2026-12-15 12:04:40.000 Alt check failed InvalidOperationException after 50 ms
2026-12-15 12:04:41.000 Blocked no read blocked chord (Ctrl, Win, Tab, Esc, Space, Enter, F4, Print Screen, I with a modifier, or a click with Alt)
2026-12-15 12:05:00.000 exit
2026-12-16 09:00:00.000 start build 7777777, I on, Alt on, Shift on, tracking on, reads not kept
2026-12-16 09:00:05.000 Alt read 150 ms slot boots, item boots, outcome Saved, status Stats found • 3 matches, pending none
2026-12-16 09:00:09.000 Shift read 260 ms item helmet, verdict check, worn left, character asked, status Release Shift to clear, pending none
2026-12-16 09:00:09.000 Shift character not shown, the comparison closed first, answer after 6210 ms
2026-12-16 09:00:20.000 Shift read 250 ms item helmet, verdict check, worn left, character asked, status Release Shift to clear, pending none
2026-12-16 09:00:20.000 Shift character keep after 410 ms
2026-12-16 09:00:25.000 Shift character priorities, Path of Building didn't answer after 900 ms
2026-12-16 09:00:30.000 Shift read 240 ms item boots, verdict keep, worn left, character skipped, a roll on a card was unclear, status Release Shift to clear, pending none
2026-12-16 09:01:00.000 exit, 5 presses, 4 read, 1 missed
not a log line
'''


class PressReport(unittest.TestCase):
    def run_report(self, *extra):
        with tempfile.TemporaryDirectory() as tmp:
            log = Path(tmp) / 'presses.log'
            log.write_text(LOG, encoding='utf-8')
            r = subprocess.run([sys.executable, '-I', '-B', str(SCRIPT), str(log), *extra],
                               capture_output=True, text=True, encoding='utf-8')
            self.assertEqual(r.returncode, 0, r.stderr)
            return r.stdout

    def test_tally(self):
        out = self.run_report()
        lines = out.splitlines()
        self.assertIn('Build 4b05e02, 2026-12-15, 12 presses', lines)
        self.assertIn('Build 7777777, 2026-12-16, 4 presses', lines)
        # A bare "exit" from older builds is not a run summary; the new exit line is.
        self.assertEqual([l for l in lines if 'Runs that exited' in l], ['  Runs that exited: 1, 5 presses, 4 read, 1 missed'])
        # The character's answers are outcomes, never counted as presses.
        character = next(l for l in lines if l.strip().startswith('Shift character:'))
        self.assertIn('2 asked', character)
        self.assertIn('1 not shown, the comparison closed first, answer', character)
        self.assertIn('1 keep', character)
        self.assertIn('1 priorities, Path of Building didn\'t answer', character)
        self.assertIn('1 skipped, a roll on a card was unclear', character)
        amulet = next(l for l in lines if l.strip().startswith('Alt amulet'))
        self.assertIn('3 presses, 3 read, 1 saved', amulet)
        self.assertIn('1 Not saved: Rolls unclear. Check the worn item.', amulet)
        self.assertIn('1 Not saved: Slot unclear. Reopen with I, retry Alt.', amulet)
        alt = next(l for l in lines if l.strip().startswith('Alt ') and 'released' in l)
        self.assertIn('1 released before the delay', alt)
        self.assertIn('1 pointer moved', alt)
        self.assertIn('1 key already down when the game came to the front', alt)
        self.assertIn('1 check failed InvalidOperationException', alt)
        shift = next(l for l in lines if l.strip().startswith('Shift '))
        self.assertIn('3 presses, 2 read', shift)
        self.assertIn('1 dropped, key released', shift)
        self.assertIn('1 no answer: Need two readable items of the same type', shift)
        self.assertTrue(any(l.strip().startswith('Blocked') and '1 blocked chord' in l for l in lines))

    def test_crops_of_wrong_presses_only(self):
        out = self.run_report()
        crops = out.split('Crops of presses that went wrong:')[1].split('Build')[0]
        self.assertIn('20261215-120412-218-alt', crops)
        self.assertIn('20261215-120414-930-alt', crops)
        self.assertIn('20261215-120425-117-shift', crops)
        self.assertNotIn('20261215-120417-345-alt', crops)
        self.assertNotIn('20261215-120431-552-shift', crops)

    def test_since(self):
        out = self.run_report('--since', '2026-12-16')
        self.assertNotIn('4b05e02', out)
        self.assertIn('Build 7777777', out)


if __name__ == '__main__':
    unittest.main()
