"""Framing checks for pob_swap.py --session with a stand-in engine: python -B tests/session_input.py"""
from pathlib import Path
import base64
import hashlib
import io
import sys
import tempfile
import unittest
import uuid
from contextlib import redirect_stdout
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import pob_swap as swap


class SessionInput(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.path = Path(directory.name) / "build.xml"
        self.path.write_bytes(b"<PathOfBuilding2><Build/></PathOfBuilding2>")
        self.revision = base64.b64encode(hashlib.sha256(self.path.read_bytes()).digest()).decode("ascii")

    def request(self):
        tag = uuid.uuid4().hex
        payload = base64.b64encode(str(self.path).encode("utf-8")).decode("ascii")
        return tag, f"{tag} {self.revision} {payload}\n".encode("ascii")

    def serve(self, data):
        engine = MagicMock()
        engine.__enter__.return_value = engine
        engine.loaded_source.data = self.path.read_bytes()
        stdin = MagicMock()
        stdin.buffer = io.BytesIO(data)
        out = io.StringIO()
        with patch.object(swap, "create_engine", return_value=engine), patch.object(sys, "stdin", stdin), redirect_stdout(out):
            swap.serve()
        return out.getvalue()

    def test_plain_first_request(self):
        tag, line = self.request()
        self.assertIn(f"FROST_REPLY {tag} \"ready\"", self.serve(line))

    def test_byte_order_mark_before_first_request(self):
        tag, line = self.request()
        self.assertIn(f"FROST_REPLY {tag} \"ready\"", self.serve(b"\xef\xbb\xbf" + line))

    def test_byte_order_mark_only_accepted_first(self):
        first, line = self.request()
        second, again = self.request()
        with self.assertRaises(UnicodeDecodeError):
            self.serve(line + b"\xef\xbb\xbf" + again)

    def test_other_leading_bytes_still_rejected(self):
        _, line = self.request()
        with self.assertRaises(UnicodeDecodeError):
            self.serve(b"\xff\xfe" + line)

    def test_clean_up_after_each_reply(self):
        # The Lua clean-up runs once per request, after that request's reply is out.
        first, line = self.request()
        second, again = self.request()
        engine = MagicMock()
        engine.__enter__.return_value = engine
        engine.loaded_source.data = self.path.read_bytes()
        stdin = MagicMock()
        stdin.buffer = io.BytesIO(line + again)
        out = io.StringIO()
        seen = []
        with (patch.object(swap, "create_engine", return_value=engine), patch.object(sys, "stdin", stdin),
              patch.object(swap, "tidy", side_effect=lambda e: seen.append(out.getvalue())), redirect_stdout(out)):
            swap.serve()
        self.assertEqual(len(seen), 2)
        self.assertIn(f"FROST_REPLY {first} ", seen[0])
        self.assertNotIn(f"FROST_REPLY {second} ", seen[0])
        self.assertIn(f"FROST_REPLY {second} ", seen[1])

    def test_clean_up_frees_lua_stack(self):
        engine = MagicMock()
        swap.tidy(engine)
        host = engine._session.host
        host._dostring.assert_called_once_with('collectgarbage("collect")', "tidy")
        host.lua.lua_settop.assert_called_once_with(host.state, 0)


if __name__ == "__main__":
    unittest.main()
