"""Installation-local opaque scopes. Never return account identifiers or credentials."""
import base64, binascii, hashlib, hmac, json, os, pathlib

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

# Only identifier-shaped fields: loose names (workspace, user) may hold shared labels and merge accounts.
_STABLE_KEYS={'accountid','chatgptaccountid','userid','sub','email','workspaceid','orgid','organizationid','teamid'}
_TOKEN_KEYS={'idtoken','accesstoken','access','token'}

def _claims(token):
    # Read (never verify or use) a JWT payload only to find its stable subject/account claims.
    try:
        part=token.split('.')[1];part+='='*(-len(part)%4)
        value=json.loads(base64.urlsafe_b64decode(part.encode()))
        return value if isinstance(value,dict) else {}
    except (IndexError,ValueError,TypeError,binascii.Error): return {}

def stable_identity(credentials):
    """Account-level identifiers from a credential document, ignoring rotating tokens and expiry.

    Returns '' when no stable identifier exists; callers then fall back to the whole document."""
    found=set()
    def walk(value,depth=0):
        if depth>6: return
        if isinstance(value,dict):
            for key,item in value.items():
                name=''.join(c for c in str(key).lower() if c.isalnum())
                if isinstance(item,(str,int)) and not isinstance(item,bool) and name in _STABLE_KEYS and str(item): found.add((name,str(item)))
                elif isinstance(item,str) and name in _TOKEN_KEYS and item.count('.')==2: walk(_claims(item),depth+1)
                else: walk(item,depth+1)
        elif isinstance(value,list):
            for item in value: walk(item,depth+1)
    walk(credentials)
    return json.dumps(sorted(found)) if found else ''

def codex_scope(directory):
    # Token refreshes rewrite auth.json; scope on the account so rotation keeps one history series.
    path=pathlib.Path(os.environ.get('CODEX_HOME',str(pathlib.Path.home()/'.codex')))/'auth.json'
    try:
        with path.open('rb') as source: raw=source.read(1_048_577)
        if not 0<len(raw)<=1_048_576: return ''
        try: identity=stable_identity(json.loads(raw))
        except (ValueError,UnicodeDecodeError): identity=''
        return scope_id(directory,'codex',identity or raw)
    except OSError: return ''
