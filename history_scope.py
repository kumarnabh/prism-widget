"""Installation-local opaque scopes. Never return account identifiers or credentials."""
import hashlib, hmac, os, pathlib

def _salt(path):
    # Publish the salt atomically: concurrent first-run workers must never read a partial file.
    if not path.exists():
        temporary=path.with_name(f'history-scope.{os.getpid()}.{os.urandom(4).hex()}.tmp')
        try:
            temporary.write_bytes(os.urandom(32))
            try: os.link(temporary,path)
            except FileExistsError: pass
        finally: temporary.unlink(missing_ok=True)
    with path.open('rb') as source: return source.read(33)

def scope_id(directory, provider, identity):
    if not identity: return ''
    try:
        directory=pathlib.Path(directory);directory.mkdir(exist_ok=True)
        path=directory/'history-scope.keydata'
        salt=_salt(path)
        if not salt:
            # An empty file is left by a crash during the older non-atomic write; replace it once.
            # Any other malformed salt still fails closed.
            path.unlink(missing_ok=True);salt=_salt(path)
        if len(salt)!=32: return ''
        raw=identity.encode() if isinstance(identity,str) else identity
        return hmac.new(salt,provider.encode()+b'\0'+raw,hashlib.sha256).hexdigest()
    except (OSError,ValueError,TypeError): return ''

def codex_scope(directory):
    # A credential-file change splits the series conservatively, including token rotation.
    path=pathlib.Path(os.environ.get('CODEX_HOME',str(pathlib.Path.home()/'.codex')))/'auth.json'
    try:
        with path.open('rb') as source: raw=source.read(1_048_577)
        return scope_id(directory,'codex',raw) if 0<len(raw)<=1_048_576 else ''
    except OSError: return ''
