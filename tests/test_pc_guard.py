"""The PC guard hook (tools/pc_guard.py) with a made-up program list. Runs anywhere:
python -I -B tests/test_pc_guard.py"""
from pathlib import Path
import importlib.util
import json
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('pc_guard', ROOT / 'tools' / 'pc_guard.py')
guard = importlib.util.module_from_spec(spec)
spec.loader.exec_module(guard)


def never(path):
    return False


class GuardTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.live = Path(folder.name) / 'live'      # the checkout the installed app runs from
        self.clean = Path(folder.name) / 'clean'    # a clean checkout with its own build
        for checkout in (self.live, self.clean):
            (checkout / 'bin').mkdir(parents=True)
            (checkout / 'bin' / 'FrostLens.exe').write_bytes(b'')
        self.running = self.live / 'bin' / 'FrostLens.exe'

    def used(self, path):
        return Path(path).resolve() == self.running.resolve()

    def run_hook(self, command, game=True, cwd=None, tool='Bash'):
        event = {'tool_name': tool, 'tool_input': {'command': command}, 'cwd': str(cwd or self.clean)}
        return guard.main(json.dumps(event), open_check=lambda: game, used=self.used)

    def refused(self, command, holds, **how):
        code, message = self.run_hook(command, **how)
        self.assertEqual(code, 2, command)
        self.assertIn(holds, message, command)
        self.assertTrue(message.startswith('PC guard refused this command: '), message)

    def allowed(self, command, **how):
        self.assertEqual(self.run_hook(command, **how), (0, ''), command)

    def test_game_open_by_name(self):
        self.assertTrue(guard.game_open({'explorer.exe', 'pathofexilesteam.exe'}))
        self.assertTrue(guard.game_open({'PathOfExile.exe'}))
        self.assertTrue(guard.game_open({'pathofexile_x64.exe'}))
        self.assertFalse(guard.game_open({'explorer.exe', 'frostlens.exe', 'pathofbuilding.exe'}))

    def test_unreadable_program_list_counts_as_open(self):
        original = guard.running_names
        self.addCleanup(setattr, guard, 'running_names', original)
        guard.running_names = lambda: None
        self.assertTrue(guard.game_open())

        def broken():
            raise OSError('no snapshot')
        guard.running_names = broken
        self.assertTrue(guard.game_open())

    def test_second_copy_refused_beside_game(self):
        for command in ('./bin/FrostLens.exe', 'bin/FrostLens.exe &', 'start bin\\FrostLens.exe',
                        '& "C:\\Apps\\FrostLens\\bin\\FrostLens.exe"',
                        'Start-Process -WindowStyle Hidden C:\\work\\bin\\FrostLens.exe',
                        'cmd /c bin\\FrostLens.exe', 'cd bin && ./FrostLens',
                        'powershell -Command "& \'C:\\work\\bin\\FrostLens.exe\'"',
                        'bash build.sh && ./bin/FrostLens.exe', 'DEBUG=1 ./bin/FrostLens.exe',
                        'timeout 5 ./bin/FrostLens.exe', 'bash -c "./bin/FrostLens.exe"', '"./bin/FrostLens.exe"'):
            self.refused(command, 'starts FrostLens.exe')
            self.allowed(command, game=False)

    def test_stopping_the_app_refused_beside_game(self):
        for command in ('taskkill /IM FrostLens.exe /F', 'Stop-Process -Name FrostLens',
                        'Get-Process FrostLens | Stop-Process -Name FrostLens',
                        '"C:\\Apps\\FrostLens\\bin\\FrostLens.exe" --exit', './bin/FrostLens.exe --exit',
                        'cd bin && ./FrostLens --exit'):
            self.refused(command, 'stops FrostLens')
            self.allowed(command, game=False)

    def test_window_checks_refused_and_offline_checks_allowed(self):
        for mode in ('picker', 'stage', 'guide-stage out.png', 'motion-stage', 'live', 'shift-pick frames', ''):
            self.refused(f'./bin/Check.exe {mode}'.strip(), 'not one of the offline checks')
            self.allowed(f'./bin/Check.exe {mode}'.strip(), game=False)
        self.refused('(cd bin && ./Check.exe picker)', 'Check.exe picker,')
        for command in ('./bin/Check.exe gear-store', './bin/Check.exe background',
                        '(cd bin && ./Check.exe background)', './bin/Check.exe gear-store > out.txt 2>&1',
                        './bin/Check.exe gear-lab integration', 'bin\\Check.exe background',
                        './bin/Check.exe gear-store && ./bin/Check.exe background',
                        './bin/Check.exe replay ~/Documents/FrostLensReplay',
                        'bin\\Check.exe replay "%USERPROFILE%\\Documents\\FrostLensReplay"',
                        'python -B tests/new_candidate.py', 'python -I -B tests/greatbow.py',
                        'python -I -B tests/test_pc_guard.py'):
            self.allowed(command)

    def test_game_lookups_refused(self):
        for command in ('Get-Process PathOfExile*', 'tasklist | findstr /i PathOfExile',
                        'Get-Process | Where-Object { $_.Name -like "PathOfExile*" }',
                        'powershell -Command "Get-Process PathOfExileSteam"',
                        'wmic process where "name=\'PathOfExile.exe\'" get ProcessId',
                        'taskkill /IM PathOfExileSteam.exe', 'Get-CimInstance Win32_Process -Filter "Name like \'Path of Exile%\'"'):
            self.refused(command, 'looks up Path of Exile', tool='PowerShell')
            self.allowed(command, game=False, tool='PowerShell')
        self.allowed('Get-Process FrostLens | Select-Object Path', tool='PowerShell')

    def test_capture_input_and_memory_calls_refused(self):
        for command in ('python -c "import pyautogui; pyautogui.screenshot()"',
                        'powershell -Command "[System.Windows.Forms.SendKeys]::SendWait(\'i\')"',
                        'ffmpeg -f gdigrab -i desktop out.mp4', 'python grab.py --api ReadProcessMemory',
                        'python -c "from PIL import ImageGrab"'):
            self.refused(command, 'a screen capture, input or memory call')
            self.allowed(command, game=False)

    def test_record_script_allowed_beside_game(self):
        recorder = ROOT / 'tools' / 'record.sh'
        for command in ('bash tools/record.sh start', 'bash tools/record.sh start 1', 'bash tools/record.sh start 30',
                        './tools/record.sh stop', 'bash tools/record.sh status', f'bash {recorder} start 10',
                        f'cd {ROOT} && bash tools/record.sh start 5', 'bash -c "bash tools/record.sh stop"',
                        'grep FROSTLENS_FFMPEG tools/record.sh', 'cat tools/record.sh'):
            self.allowed(command, cwd=ROOT)
        self.allowed('bash record.sh status', cwd=ROOT / 'tools')

    def test_record_script_refused_beside_game_unless_exact(self):
        copy = self.clean / 'tools' / 'record.sh'
        copy.parent.mkdir()
        copy.write_text('')
        for command, holds in (
                ('bash tools/record.sh start 31', 'arguments other than'),
                ('bash tools/record.sh start 0', 'arguments other than'),
                ('bash tools/record.sh start 10 --fps 60', 'arguments other than'),
                ('bash tools/record.sh', 'arguments other than'),
                ('bash tools/record.sh begin', 'arguments other than'),
                ('bash tools/record.sh stop --force', 'arguments other than'),
                ('FROSTLENS_FFMPEG=/tmp/x bash tools/record.sh start', 'NAME=value'),
                ('env FROSTLENS_RECORD_OUT=. bash tools/record.sh start', 'NAME=value'),
                ('export FROSTLENS_RECORD_OUT=.; bash tools/record.sh start', "record.sh's settings"),
                # Test-only settings from issue 75: a fake grabber and a shorter wait before a forced stop.
                ('FROSTLENS_RECORD_GRAB=testsrc bash tools/record.sh start', 'NAME=value'),
                ('export FROSTLENS_RECORD_STOP_WAIT=0; bash tools/record.sh stop', "record.sh's settings"),
                (f'bash {copy} start', "not this checkout's tools/record.sh"),
                ('bash "$X/record.sh" start', "not this checkout's tools/record.sh")):
            self.refused(command, holds, cwd=ROOT)
            self.allowed(command, game=False, cwd=ROOT)
        self.refused('bash tools/record.sh start', "not this checkout's tools/record.sh", cwd=self.clean)
        self.refused('ffmpeg -f lavfi -i ddagrab=output_idx=0 out.mkv', 'a screen capture', cwd=ROOT)

    def test_reading_stays_allowed(self):
        for command in ('git status -sb', 'git log --oneline -5', 'grep -n CopyFromScreen Reader.cs',
                        'grep -rn "PathOfExile" *.cs', 'cat Reader.cs | grep OpenProcess',
                        'git commit -m "guard: refuse FrostLens.exe and Get-Process PathOfExile"',
                        'sha256sum bin/FrostLens.exe', 'Get-FileHash bin\\FrostLens.exe', 'ls bin',
                        'powershell -Command "Get-FileHash C:\\work\\bin\\FrostLens.exe"',
                        'if [ -f bin/FrostLens.exe ]; then echo built; fi', 'cd FrostLens', 'ls 2>&1',
                        'gh api repos/gagandeepgill/frostlens/pulls'):
            self.allowed(command)

    def test_build_refused_in_the_running_checkout_game_or_not(self):
        for game in (True, False):
            for command in ('bash build.sh', 'bash build.sh test', './build.sh', 'bash -x ./build.sh',
                            f'bash {self.live}/build.sh', 'csc.exe -out:bin/Check.exe Check.cs',
                            f'csc -out:{self.running} Lens.cs'):
                self.refused(command, 'build in a clean checkout', game=game, cwd=self.live)
            self.refused(f'cd {self.live} && bash build.sh test', 'build in a clean checkout', game=game)
            self.refused(f'bash {self.live}/build.sh', 'build in a clean checkout', game=game)
            self.refused(f'pushd {self.live}; bash build.sh', 'build in a clean checkout', game=game)

    def test_build_allowed_in_a_clean_checkout(self):
        for game in (True, False):
            for command in ('bash build.sh', 'bash build.sh test', 'bash build.sh && bash build.sh test',
                            f'cd {self.clean} && bash build.sh', 'cat build.sh', 'git diff build.sh'):
                self.allowed(command, game=game)
            self.allowed(f'cd {self.clean} && bash build.sh test', game=game, cwd=self.live)
            self.allowed('cat build.sh', game=game, cwd=self.live)

    def test_build_it_cannot_place_is_refused(self):
        for command in ('cd "$WORK" && bash build.sh', 'cd - && bash build.sh', 'popd; bash build.sh'):
            self.refused(command, "can't tell which checkout")

    def test_in_use(self):
        self.assertFalse(guard.in_use(self.clean / 'bin' / 'missing.exe'))
        self.assertFalse(guard.in_use(self.clean / 'bin' / 'FrostLens.exe'))
        self.assertEqual((self.clean / 'bin' / 'FrostLens.exe').read_bytes(), b'')

    def test_other_tools_and_bad_input_pass(self):
        self.allowed('./bin/FrostLens.exe', tool='Read')
        self.allowed('   ')
        for text in ('', 'not json', '[]', '{"tool_name": "Bash"}'):
            self.assertEqual(guard.main(text, open_check=lambda: True, used=never), (0, ''))

    def test_script_does_nothing_off_windows(self):
        if sys.platform == 'win32':
            self.skipTest('off Windows only')
        event = json.dumps({'tool_name': 'Bash', 'tool_input': {'command': './bin/FrostLens.exe'}})
        done = subprocess.run([sys.executable, '-I', '-B', str(ROOT / 'tools' / 'pc_guard.py')],
                              input=event, capture_output=True, text=True)
        self.assertEqual((done.returncode, done.stderr), (0, ''))
        done = subprocess.run(['bash', str(ROOT / 'tools' / 'pc_guard.sh')], input=event,
                              capture_output=True, text=True, env={'PATH': '/usr/bin:/bin'})
        self.assertEqual((done.returncode, done.stderr), (0, ''))


if __name__ == '__main__':
    unittest.main()
