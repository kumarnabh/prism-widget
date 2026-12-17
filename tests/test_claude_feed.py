import io, json, pathlib, sys, tempfile, unittest
from unittest.mock import patch

import claude_feed

ROOT = pathlib.Path(__file__).resolve().parents[1]
TMP = ROOT / 'build' / 'test-tmp'
TMP.mkdir(parents=True, exist_ok=True)


class FeedTests(unittest.TestCase):
    def run_feed(self, folder, payload):
        script = pathlib.Path(folder) / 'claude_feed.py'
        with patch.object(claude_feed, '__file__', str(script)), patch.object(sys, 'stdin', io.StringIO(json.dumps(payload))), patch('sys.stdout', new_callable=io.StringIO) as out:
            claude_feed.main()
        return out.getvalue()

    def test_payload_without_limits_keeps_previous_reading(self):
        with tempfile.TemporaryDirectory(dir=TMP) as folder:
            self.assertIn('5h: 60% left', self.run_feed(folder, {'rate_limits': {'five_hour': {'used_percentage': 40, 'resets_at': None}}}))
            target = pathlib.Path(folder) / 'data' / 'claude-feed.json'
            before = target.read_text(encoding='utf-8')
            self.assertIn('Waiting for quota', self.run_feed(folder, {'model': {'id': 'synthetic'}}))
            self.assertEqual(target.read_text(encoding='utf-8'), before)
            self.assertEqual(list((pathlib.Path(folder) / 'data').glob('*.tmp')), [])

    def test_configured_matches_case_insensitive_unresolved_path(self):
        with tempfile.TemporaryDirectory(dir=TMP) as home:
            root = pathlib.Path(home) / 'Prism'
            command = '"' + (root / '.venv/Scripts/python.exe').as_posix().upper() + '" "' + (root / 'claude_feed.py').as_posix() + '"'
            settings = pathlib.Path(home) / '.claude'
            settings.mkdir()
            (settings / 'settings.json').write_text(json.dumps({'statusLine': {'type': 'command', 'command': command}}), encoding='utf-8')
            with patch('pathlib.Path.home', return_value=pathlib.Path(home)):
                self.assertTrue(claude_feed.configured(root))
                self.assertFalse(claude_feed.configured(pathlib.Path(home) / 'Other'))


if __name__ == '__main__':
    unittest.main()
