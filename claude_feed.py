"""Claude Code status-line bridge: persist only validated numeric quota fields."""
import json, math, os, pathlib, sys, time

def configured(root):
    """Recognize only this installation's exact opt-in bridge command."""
    try:
        config=pathlib.Path.home()/'.claude/settings.json'
        if config.stat().st_size>1_000_000:return False
        status=json.loads(config.read_text(encoding='utf-8-sig')).get('statusLine',{})
        if not isinstance(status,dict) or status.get('type')!='command' or not isinstance(status.get('command'),str):return False
        # WPF writes the unresolved installation path; Windows paths compare case-insensitively.
        roots={pathlib.Path(root),pathlib.Path(os.path.dirname(os.path.abspath(__file__)))}
        commands={('"'+(r/'.venv/Scripts/python.exe').as_posix()+'" "'+(r/'claude_feed.py').as_posix()+'"').casefold() for r in roots}
        return status['command'].casefold() in commands
    except (OSError,ValueError,AttributeError):return False

def number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)

def normalize(data):
    rates=data.get('rate_limits', {}) if isinstance(data,dict) else {}
    if not isinstance(rates,dict): return {}
    clean={}
    for key in ('five_hour','seven_day','spend_limit'):
        value=rates.get(key)
        if not isinstance(value,dict): continue
        used=value.get('used_percentage');reset=value.get('resets_at')
        if not number(used) or not 0<=used<=100: continue
        if reset is not None and not number(reset): continue
        clean[key]={'used_percentage':used,'resets_at':reset}
    return clean

def main():
    root=pathlib.Path(__file__).resolve().parent/'data'
    try:
        rates=normalize(json.load(sys.stdin))
        # A status-line call without plan limits (new session, API key) must not erase the last valid reading.
        if rates:
            root.mkdir(exist_ok=True)
            target=root/'claude-feed.json';tmp=root/f'claude-feed-{time.time_ns()}.tmp'
            try:
                tmp.write_text(json.dumps({'at':time.time(),'rate_limits':rates}),encoding='utf-8');tmp.replace(target)
            finally:tmp.unlink(missing_ok=True)
        parts=[f'{label}: {100-rates[key]["used_percentage"]:.0f}% left' for key,label in [('five_hour','5h'),('seven_day','7d')] if key in rates]
        print('Prism | '+(' · '.join(parts) or 'Waiting for quota'))
    except Exception:
        print('Prism | quota unavailable')

if __name__=='__main__': main()
