import base64, json, os, pathlib, tempfile, unittest
from unittest.mock import patch
from history_scope import codex_scope, scope_id, stable_identity

def jwt(claims):
    return 'e30.'+base64.urlsafe_b64encode(json.dumps(claims).encode()).decode().rstrip('=')+'.sig'

class ScopeTests(unittest.TestCase):
    def test_scopes_are_stable_isolated_and_not_identity(self):
        root=pathlib.Path(__file__).resolve().parents[1]/'build/test-tmp';root.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=root) as first, tempfile.TemporaryDirectory(dir=root) as second:
            a=scope_id(first,'test','synthetic-account')
            self.assertEqual(a,scope_id(first,'test','synthetic-account'))
            self.assertEqual(len(a),64)
            self.assertNotIn('synthetic',a)
            self.assertNotEqual(a,scope_id(first,'other','synthetic-account'))
            self.assertNotEqual(a,scope_id(first,'test','another-account'))
            self.assertNotEqual(a,scope_id(second,'test','synthetic-account'))
    def test_missing_or_corrupt_scope_fails_closed(self):
        root=pathlib.Path(__file__).resolve().parents[1]/'build/test-tmp';root.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=root) as folder:
            self.assertEqual(scope_id(folder,'test',''),'')
            (pathlib.Path(folder)/'history-scope.keydata').write_bytes(b'invalid')
            self.assertEqual(scope_id(folder,'test','synthetic-account'),'')
    def test_empty_salt_from_interrupted_write_recovers(self):
        root=pathlib.Path(__file__).resolve().parents[1]/'build/test-tmp';root.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=root) as folder:
            (pathlib.Path(folder)/'history-scope.keydata').write_bytes(b'')
            self.assertEqual(len(scope_id(folder,'test','synthetic-account')),64)
            self.assertEqual(len((pathlib.Path(folder)/'history-scope.keydata').read_bytes()),32)
            self.assertEqual(list(pathlib.Path(folder).glob('*.tmp')),[])
    def test_codex_token_rotation_keeps_one_scope_but_accounts_split(self):
        root=pathlib.Path(__file__).resolve().parents[1]/'build/test-tmp';root.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=root) as home, tempfile.TemporaryDirectory(dir=root) as data:
            auth=pathlib.Path(home)/'auth.json'
            def write(account,access,refresh):
                auth.write_text(json.dumps({'tokens':{'id_token':jwt({'sub':'user-1','exp':1}),'access_token':access,'refresh_token':refresh,'account_id':account},'last_refresh':refresh}))
            with patch.dict(os.environ,{'CODEX_HOME':home}):
                write('acct-a','access-1','r1');first=codex_scope(data)
                write('acct-a','access-2','r2');self.assertEqual(first,codex_scope(data))
                write('acct-b','access-3','r3');self.assertNotEqual(first,codex_scope(data))
                self.assertEqual(len(first),64)
    def test_stable_identity_ignores_tokens_and_falls_back_when_absent(self):
        a=stable_identity([{'type':'oauth','access':jwt({'sub':'u1','exp':1}),'refresh':'x','expires':1}])
        b=stable_identity([{'type':'oauth','access':jwt({'sub':'u1','exp':2}),'refresh':'y','expires':2}])
        self.assertEqual(a,b);self.assertNotEqual(a,'')
        self.assertEqual(stable_identity([{'type':'api','key':'secret','workspace':'shared'}]),'')
        self.assertNotIn('secret',stable_identity({'accountId':'abc','key':'secret'}))