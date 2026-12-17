"""Read-only quota collectors. Credential reuse requires an explicit saved opt-in."""
import concurrent.futures, datetime, json, math, os, pathlib, queue, shutil, subprocess, sys, threading, time
import auto_sources
import claude_cli
from history_scope import codex_scope

ROOT = pathlib.Path(__file__).resolve().parent
DATA = ROOT / 'data'
HOME = pathlib.Path.home()

def number(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)

def window(used, reset, label):
    if not number(used) or not 0 <= used <= 100:
        return None
    if number(reset) and reset <= time.time():
        return None
    return {'remaining': round(100-used, 1), 'reset': reset if number(reset) else None, 'label': label}

def normalize_codex(result):
    buckets = result.get('rateLimitsByLimitId') or {'codex': result.get('rateLimits')}
    windows = []
    for key, bucket in buckets.items():
        if not isinstance(bucket, dict): continue
        for name in ('primary', 'secondary'):
            w = bucket.get(name)
            if not isinstance(w, dict): continue
            mins = w.get('windowDurationMins')
            label = ('7-day' if mins == 10080 else '5-hour' if mins == 300 else f'{mins:g} min' if number(mins) else name)
            if len(buckets) > 1: label = f'{bucket.get("limitName") or key} / {label}'
            item = window(w.get('usedPercent'), w.get('resetsAt'), label)
            if item: windows.append({**item,'id':f'{key}:{name}'})
    return windows

def codex_telemetry():
    root=pathlib.Path(os.environ.get('CODEX_HOME',str(HOME/'.codex')))/'sessions'
    files=[]
    for ago in range(8):
        day=datetime.datetime.now()-datetime.timedelta(days=ago)
        folder=root/day.strftime('%Y/%m/%d')
        files.extend(folder.glob('*.jsonl'))
    newest=None
    for path in sorted(files,key=lambda p:p.stat().st_mtime,reverse=True)[:12]:
        with path.open('rb') as f:
            f.seek(max(0,path.stat().st_size-512000))
            if f.tell(): f.readline()
            lines=f.readlines()
        for line in reversed(lines):
            try: data=json.loads(line)
            except ValueError: continue
            # One malformed or partially written line must not discard older valid readings.
            payload=data.get('payload') if isinstance(data,dict) else None
            if not isinstance(payload,dict) or payload.get('type')!='token_count' or not isinstance(payload.get('rate_limits'),dict): continue
            try: at=datetime.datetime.fromisoformat(str(data['timestamp']).replace('Z','+00:00')).timestamp()
            except (KeyError,ValueError): continue
            raw=payload['rate_limits']; bucket={}
            for key in ('primary','secondary'):
                w=raw.get(key)
                if isinstance(w,dict): bucket[key]={'usedPercent':w.get('used_percent'),'resetsAt':w.get('resets_at'),'windowDurationMins':w.get('window_minutes')}
            windows=normalize_codex({'rateLimits':bucket})
            if windows and (newest is None or at>newest['at']):
                newest={'status':'Recent' if time.time()-at<600 else 'Stale','source':'Codex local quota telemetry','at':at,'windows':windows}
            break
    return newest

def codex():
    try: return codex_api()
    except Exception:
        try:recent=codex_telemetry()
        except Exception:recent=None
        if recent:return {**recent,'status':'Stale','source':'Unverified historical Codex telemetry','detail':'Historical reading only; the active Codex account could not be verified.'}
        raise

def codex_api():
    exe = shutil.which('codex.exe') or shutil.which('codex')
    if not exe:
        candidates = list((HOME/'AppData/Local/OpenAI/Codex/bin').glob('*/codex.exe'))
        if candidates: exe = str(max(candidates, key=lambda x:x.stat().st_mtime))
    if not exe: return {'status':'Connect', 'detail':'Sign in to the Codex CLI to read your quota.'}
    scope_before=codex_scope(DATA)
    p = subprocess.Popen([exe,'app-server'], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                         stderr=subprocess.DEVNULL, text=True, encoding='utf-8', creationflags=0x08000000 if os.name=='nt' else 0)
    messages=queue.Queue()
    def read():
        for line in p.stdout:
            try: messages.put(json.loads(line))
            except ValueError: pass
    threading.Thread(target=read,daemon=True).start()
    def send(msg): p.stdin.write(json.dumps(msg)+'\n'); p.stdin.flush()
    def response(id):
        end=time.monotonic()+18
        while time.monotonic()<end:
            try: msg=messages.get(timeout=max(.1,end-time.monotonic()))
            except queue.Empty: break
            if msg.get('id')==id:
                if 'error' in msg: raise RuntimeError('Account usage unavailable; check Codex sign-in.')
                return msg.get('result',{})
        raise TimeoutError('Codex connection timed out.')
    try:
        send({'id':1,'method':'initialize','params':{'clientInfo':{'name':'prism_widget','title':'Prism Widget','version':'1.0.0'}}})
        response(1)
        send({'method':'initialized'})
        send({'id':2,'method':'account/rateLimits/read'})
        windows=normalize_codex(response(2))
        if not windows: return {'status':'Unavailable','detail':'This account returned no active quota windows.'}
        scope_after=codex_scope(DATA)
        if scope_before!=scope_after: return {'status':'Unavailable','detail':'Codex sign-in changed during collection. Refresh to read the current account.'}
        return {'status':'Live','source':'Codex account API','at':time.time(),'windows':windows,'scope':scope_after}
    finally:
        # npm installs resolve to a .cmd shim (cmd -> node -> app-server); end the whole tree.
        import opencode_cli
        try: opencode_cli._kill(p)
        except (OSError, subprocess.SubprocessError): p.kill()
        try: p.wait(timeout=3)
        except subprocess.TimeoutExpired: p.kill(); p.wait()

def claude():
    candidates=[]
    for source in (claude_cli.collect,auto_sources.browser_claude,claude_statusline):
        try:
            reading=source()
            if not isinstance(reading,dict):continue
            if reading.get('windows') and reading.get('status') in ('CLI','Browser','Feed'):return reading
            candidates.append(reading)
        except Exception:continue
    stale=[reading for reading in candidates if reading.get('windows')]
    if stale:return max(stale,key=lambda reading:reading.get('at',0))
    waiting=next((reading for reading in candidates if reading.get('source')=='Claude Code status line' and reading.get('status')=='Waiting'),None)
    if waiting:return waiting
    return candidates[0] if candidates else {'status':'Connect','detail':'Connect Claude Code from Settings.'}

def claude_statusline():
    path=DATA/'claude-feed.json'
    if not path.exists():
        import claude_feed
        if claude_feed.configured(ROOT):
            return {'status':'Waiting','source':'Claude Code status line','detail':'Status line connected. Restart Claude Code and complete a normal turn to publish subscription limits.'}
        return None
    data=json.loads(path.read_text(encoding='utf-8-sig'))
    at=data.get('at')
    if not number(at) or at>time.time()+300: return {'status':'Unavailable','detail':'Claude feed has no valid timestamp.'}
    windows=[]
    for key,label in [('five_hour','5-hour'),('seven_day','7-day'),('spend_limit','Spend limit')]:
        w=(data.get('rate_limits') or {}).get(key) or {}
        item=window(w.get('used_percentage'),w.get('resets_at'),label)
        if item: windows.append(item)
    if not windows: return {'status':'Waiting','source':'Claude Code status line','detail':'Open Claude Code and complete a normal turn to refresh subscription limits.'}
    return {'status':'Feed' if time.time()-at<600 else 'Stale','source':'Claude Code status line','at':at,'windows':windows}

def opencode():
    import opencode_cli
    return opencode_cli.collect()


def manual(name):
    path=DATA/f'{name}-manual.json'
    if not path.exists(): return None
    data=json.loads(path.read_text(encoding='utf-8-sig'))
    remaining=data.get('remaining'); total=data.get('total'); at=data.get('at')
    if not all(number(v) for v in (remaining,total,at)) or total<=0 or not 0<=remaining<=total: return None
    return {'status':'Manual' if time.time()-at<86400 else 'Stale manual','source':'Your saved reading',
            'at':at,'windows':[{'remaining':round(100*remaining/total,1),'label':data.get('label') or 'Saved allowance','reset':None}],
            'detail':f'{remaining:g} / {total:g} {data.get("unit","units")} remaining'}

def collect(selected=None):
    from provider_registry import adapters
    registry=adapters()
    selected=list(registry) if selected is None else list(dict.fromkeys(selected))
    if set(selected)-registry.keys():raise ValueError('Unknown provider selection')
    def worker(name):
        try: raw=registry[name].collect()
        except Exception: raw={'status':'Unavailable','detail':'Usage source unavailable. Check its connection.'}
        try:return registry[name].normalize(raw)
        except Exception:return registry[name].normalize(None)
    # The native host owns one process tree/deadline per provider. Never abandon a
    # CLI-owning daemon thread: keep this parent alive until finally blocks finish.
    if len(selected)==1:return {selected[0]:worker(selected[0])}
    with concurrent.futures.ThreadPoolExecutor(max_workers=max(1,len(selected))) as pool:
        futures={name:pool.submit(worker,name) for name in selected}
        return {name:future.result() for name,future in futures.items()}

if __name__=='__main__':
    import argparse
    parser=argparse.ArgumentParser(description='Read selected provider quota without model prompts.')
    parser.add_argument('--providers',nargs='+',choices=[row['id'] for row in __import__('provider_registry').manifest()])
    args=parser.parse_args()
    print(json.dumps(collect(args.providers),ensure_ascii=True))
