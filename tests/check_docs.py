"""Run python -I -B tests/check_docs.py: docs over 15 KB, missing files and #anchors that name no heading fail."""
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import check_docs


class CheckDocsTest(unittest.TestCase):
    def setUp(self):
        self.root = Path(tempfile.mkdtemp()).resolve()
        self.addCleanup(shutil.rmtree, self.root, ignore_errors=True)
        (self.root / 'docs').mkdir()
        check_docs._anchors.clear()
        for patch in (mock.patch.object(check_docs, 'ROOT', self.root),
                      mock.patch.object(check_docs, 'docs', lambda: sorted(self.root.rglob('*.md')))):
            patch.start()
            self.addCleanup(patch.stop)

    def write(self, name, text):
        (self.root / name).write_text(text, encoding='utf-8')

    def test_good_links_pass(self):
        self.write('README.md', '# Title\n\n## Run on Windows\n\nSee [setup](docs/setup.md#cloud-sessions).\n')
        self.write('docs/setup.md', '# Setup\n\n## Cloud sessions\n\nBack to [Run](../README.md#run-on-windows), '
                   'the [web](https://example.com/x.md) and [here](#setup).\n\n```\n[not a link](nowhere.md)\n```\n')
        self.assertEqual(list(check_docs.problems()), [])

    def test_missing_file_and_heading_fail(self):
        self.write('README.md', '# Title\n\n[gone](docs/gone.md) and [wrong](docs/setup.md#nope) `[code](x.md)`\n')
        self.write('docs/setup.md', '# Setup\n')
        found = list(check_docs.problems())
        self.assertEqual(len(found), 2)
        self.assertIn('README.md:3: docs/gone.md does not exist.', found)
        self.assertIn('README.md:3: docs/setup.md#nope names no heading in docs/setup.md.', found)

    def test_long_doc_fails_and_crlf_is_not_counted(self):
        self.write('README.md', '# Title\n\n' + 'x' * (15 * 1024))
        self.assertIn('over the 15 KB limit', ' '.join(check_docs.problems()))
        (self.root / 'README.md').write_bytes(b'# T\r\n' + b'x\r\n' * 6000)  # 18 KB with CR, 12 KB without
        self.assertEqual(list(check_docs.problems()), [])

    def test_slugs_follow_github(self):
        self.assertEqual(check_docs.slug("Reader's `fast` path"), 'readers-fast-path')
        self.assertEqual(check_docs.slug('[Link](x.md) and *more*'), 'link-and-more')
        self.write('a.md', '# A\n\n## Same\n\n## Same\n')
        self.assertEqual(check_docs.anchors(self.root / 'a.md'), {'a', 'same', 'same-1'})


if __name__ == '__main__':
    unittest.main()
