"""Peak memory of the PoB worker over repeated compares.

Run python -I -B tests/pob_memory.py after both builds and setup-pob.sh.
It starts bin/pob_swap.py --session the way PobSession.Start does, sends the
warm-up and then 12 distinct compares of the same Greatbow one second apart,
and prints the worker's peak
memory and the time of each reply. Without the clean-up after each reply the
worker climbs to about 1 GB on this build; with it, it stays near 400 MB.
"""
from pathlib import Path
import base64
import ctypes
import hashlib
import json
import os
import subprocess
import sys
import tempfile
import time
import unittest
import uuid

BIN = Path(__file__).resolve().parents[1] / "bin"
sys.path.insert(0, str(BIN))
sys.path.insert(0, str(Path(__file__).resolve().parent))
import pob_swap as swap
from greatbow import G, O, fixture

COMPARES = 12
LIMIT_MB = 650
PAUSE_S = 1.0


def peak_mb(pid):
    """The process's peak working set (Windows) or peak resident size (Linux), in MB."""
    if os.name == "nt":
        class Counters(ctypes.Structure):
            _fields_ = [("cb", ctypes.c_ulong), ("PageFaultCount", ctypes.c_ulong),
                        ("PeakWorkingSetSize", ctypes.c_size_t), ("WorkingSetSize", ctypes.c_size_t),
                        ("QuotaPeakPagedPoolUsage", ctypes.c_size_t), ("QuotaPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t), ("QuotaNonPagedPoolUsage", ctypes.c_size_t),
                        ("PagefileUsage", ctypes.c_size_t), ("PeakPagefileUsage", ctypes.c_size_t)]
        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        psapi = ctypes.WinDLL("psapi", use_last_error=True)
        kernel.OpenProcess.restype = ctypes.c_void_p
        kernel.OpenProcess.argtypes = [ctypes.c_ulong, ctypes.c_int, ctypes.c_ulong]
        psapi.GetProcessMemoryInfo.argtypes = [ctypes.c_void_p, ctypes.POINTER(Counters), ctypes.c_ulong]
        kernel.CloseHandle.argtypes = [ctypes.c_void_p]
        handle = kernel.OpenProcess(0x1000 | 0x0010, False, pid)  # QUERY_LIMITED_INFORMATION | VM_READ
        if not handle:
            raise OSError(ctypes.get_last_error(), "OpenProcess")
        try:
            counters = Counters(cb=ctypes.sizeof(Counters))
            if not psapi.GetProcessMemoryInfo(handle, ctypes.byref(counters), counters.cb):
                raise OSError(ctypes.get_last_error(), "GetProcessMemoryInfo")
            return counters.PeakWorkingSetSize // 1048576
        finally:
            kernel.CloseHandle(handle)
    for line in Path(f"/proc/{pid}/status").read_text().splitlines():
        if line.startswith("VmHWM:"):
            return int(line.split()[1]) // 1024
    raise OSError("no VmHWM")


class Worker:
    def __init__(self, path):
        self.path = path
        self.revision = base64.b64encode(hashlib.sha256(path.read_bytes()).digest()).decode("ascii")
        self.scratch = tempfile.TemporaryDirectory()
        env = dict(os.environ, TMPDIR=self.scratch.name, TEMP=self.scratch.name, TMP=self.scratch.name)
        self.proc = subprocess.Popen([sys.executable, "-I", "-B", "-u", "pob_swap.py", "--session"], cwd=BIN, env=env,
                                     stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)

    def ask(self, text):
        tag = uuid.uuid4().hex
        payload = base64.b64encode(text.encode("utf-8")).decode("ascii")
        self.proc.stdin.write(f"{tag} {self.revision} {payload}\n".encode("ascii"))
        self.proc.stdin.flush()
        prefix = f"FROST_REPLY {tag} ".encode("ascii")
        for line in self.proc.stdout:
            if line.startswith(prefix):
                return json.loads(line[len(prefix):].decode("utf-8"))
        raise IOError("worker closed without a reply")

    def close(self):
        self.proc.stdin.close()
        self.proc.wait(60)
        self.scratch.cleanup()


class Memory(unittest.TestCase):
    def test_peak_over_repeated_compares(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "bow.xml"
            fixture(path)
            worker = Worker(path)
            try:
                start = time.perf_counter()
                self.assertEqual(worker.ask(str(path)), "ready")
                ready = time.perf_counter() - start
                answers, times = [], []
                for i in range(COMPARES):
                    # Presses come at human pace: give the clean-up after the
                    # last reply time to finish, as it would between presses.
                    time.sleep(PAUSE_S)
                    # The fixture wears the Adherent Bow. Trailing spaces give each
                    # request its own cache key, so every one is a real swap; json ignores them.
                    rows = json.dumps([O, G]) + " " * i
                    start = time.perf_counter()
                    answers.append(worker.ask(str(path) + "\n" + rows))
                    times.append(round((time.perf_counter() - start) * 1000))
                peak = peak_mb(worker.proc.pid)
            finally:
                worker.close()
        print(f"ready {ready:.2f} s · compare ms {times} · peak {peak} MB")
        self.assertTrue(answers[0].startswith("PoB map · "), answers[0])
        self.assertEqual(set(answers), {answers[0]})
        self.assertLess(peak, LIMIT_MB)


if __name__ == "__main__":
    unittest.main()
