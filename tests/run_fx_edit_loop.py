"""FX edit loop through real MCP and GPU rendering: edit an effect copy, reload_effects, export, then
compare_images / image_stats. Checks compile reports, kept parameters, techniques and undo history,
stale effect notes, and the image tools' guards. Requires Python 3 and Pillow; outputs stay in --work.
"""
import argparse, hashlib, json, queue, shutil, subprocess, threading, time
from pathlib import Path
from PIL import Image

ap = argparse.ArgumentParser(); ap.add_argument('--package', required=True); ap.add_argument('--work', required=True)
ap.add_argument('--mcp', help='MCP server executable; defaults to <package>/Mcp/OfflineReShade.Mcp.exe')
args = ap.parse_args(); package = Path(args.package).resolve(); work = Path(args.work).resolve(); work.mkdir(parents=True, exist_ok=True)
native = package / 'OfflineReShadePrototype.exe'; mcp = Path(args.mcp).resolve() if args.mcp else package / 'Mcp' / 'OfflineReShade.Mcp.exe'
effects = work / 'Effects'; shutil.rmtree(effects, ignore_errors=True); effects.mkdir(parents=True)
source = effects / 'EditLoop.fx'
ORIGINAL = '''texture2D OfflineColor : COLOR;
sampler2D ColorSampler { Texture = OfflineColor; };
uniform float Strength < ui_type = "slider"; ui_min = 0.0; ui_max = 1.0; > = 0.5;
static const float3 Target = float3(0.0, 0.0, 1.0);
void VS(uint id : SV_VertexID, out float4 position : SV_Position, out float2 uv : TEXCOORD) {
uv = float2((id << 1) & 2, id & 2); position = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}
float4 Look(float4 p : SV_Position, float2 uv : TEXCOORD) : SV_Target { return float4(lerp(tex2D(ColorSampler, uv).rgb, Target, Strength), 1); }
technique EditLoop { pass { VertexShader = VS; PixelShader = Look; } }
'''
LOOK_LINE = 8
source.write_text(ORIGINAL, encoding='utf-8')
color = work / 'halves.png'
image = Image.new('RGB', (64, 48), (200, 40, 40)); image.paste((40, 200, 40), (32, 0, 64, 48)); image.save(color)
preset = work / 'EditLoop.ini'; preset.write_text('Techniques=EditLoop@EditLoop.fx\nTechniqueSorting=EditLoop@EditLoop.fx\n', encoding='utf-8')
for old in work.glob('*.png'):
    if old != color: old.unlink()

store = work / 'Knowledge'; shutil.rmtree(store, ignore_errors=True)
proc = subprocess.Popen([str(mcp), '--native', str(native), '--knowledge-dir', str(store)], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding='utf-8', bufsize=1)
lines = queue.Queue(); logs = []
threading.Thread(target=lambda: [lines.put(line) for line in proc.stdout], daemon=True).start()
threading.Thread(target=lambda: [logs.append(line.rstrip()) for line in proc.stderr], daemon=True).start()
request_id = 0

def rpc(method, params):
    global request_id
    request_id += 1; ident = request_id
    proc.stdin.write(json.dumps({'jsonrpc': '2.0', 'id': ident, 'method': method, 'params': params}) + '\n'); proc.stdin.flush()
    deadline = time.time() + 120
    while time.time() < deadline:
        try: obj = json.loads(lines.get(timeout=1))
        except queue.Empty:
            assert proc.poll() is None, logs[-20:]; continue
        if obj.get('id') == ident:
            assert 'error' not in obj, obj; return obj['result']
    raise TimeoutError((method, logs[-20:]))

def call(name, **kw): return rpc('tools/call', {'name': name, 'arguments': kw})
def tool(name, **kw):
    r = call(name, **kw); assert not r.get('isError'), (name, r, logs[-15:]); return r
def data(r):
    if 'structuredContent' in r: return r['structuredContent']
    return json.loads(next(c['text'] for c in r['content'] if c['type'] == 'text'))
def text(r): return '\n'.join(c['text'] for c in r['content'] if c['type'] == 'text')
def strength(): return next(u for u in data(tool('list_effects', effectName='EditLoop.fx', limit=20))['uniforms'] if u['name'] == 'Strength')['value']
def technique_on(): return next(t for t in data(tool('list_effects', effectName='EditLoop.fx', limit=20))['techniques'] if t['name'] == 'EditLoop')['enabled']
def export(name):
    path = work / f'{name}.png'; tool('export_image', path=str(path), warmupFrames=3); return path
def compare(a, b, **kw): return data(tool('compare_images', a=str(a), b=str(b), **kw))['comparison']
def reload(**kw): return data(tool('reload_effects', **kw))
def edit(text_): source.write_text(text_, encoding='utf-8')
def digest(path): return hashlib.sha256(path.read_bytes()).hexdigest()

try:
    rpc('initialize', {'protocolVersion': '2025-11-25', 'capabilities': {}, 'clientInfo': {'name': 'fx-edit-loop', 'version': '1'}})
    proc.stdin.write(json.dumps({'jsonrpc': '2.0', 'method': 'notifications/initialized'}) + '\n'); proc.stdin.flush()
    listed = {t['name']: t for t in rpc('tools/list', {})['tools']}
    assert listed['image_stats'].get('annotations', {}).get('readOnlyHint') is True, listed['image_stats']
    assert all(listed[name].get('annotations', {}).get('destructiveHint') is False for name in ('reload_effects', 'compare_images')), listed
    early = call('reload_effects', effectName='EditLoop.fx')
    assert early.get('isError') and 'Open an image' in text(early), early
    stats = data(tool('image_stats', path=str(color), regions=[[0, 0, 0.5, 1], [0.5, 0, 1, 1]]))['regions']
    left, right = stats[0]['stats'], stats[1]['stats']
    assert left['red']['mean'] == 200 and left['green']['max'] == 40 and right['green']['p50'] == 200 and right['red']['min'] == 40, stats
    assert left['pixels'] == right['pixels'] == 32 * 48 and abs(left['luma']['mean'] - (0.2126 * 200 + 0.7152 * 40 + 0.0722 * 40)) < 0.01, left
    print('PASS: tools are advertised with read-only/non-destructive hints, reload needs an image, image_stats measures regions', flush=True)

    tool('open_input', colorPath=str(color), effectDir=str(effects), outputPath=str(work / 'out.png'), presetPath=str(preset), unsavedChanges='discard')
    for _ in range(150):
        status = data(tool('get_status'))
        if not status.get('loading') and not status.get('busy'): break
        time.sleep(.2)
    tool('set_parameters', updates=[{'id': 'EditLoop.fx::Strength', 'value': 0.25}])
    note = tool('record_effect_note', effectName='EditLoop.fx', kind='semantics', target='Strength', evidence=[f'EditLoop.fx:{LOOK_LINE}'],
                text='Strength blends the image toward the Target constant; 0 leaves it unchanged.')
    baseline = export('a-baseline')
    edit(ORIGINAL.replace('float3(0.0, 0.0, 1.0)', 'float3(1.0, 1.0, 0.0)'))
    result = reload(effectName='editloop.fx')
    assert result['reloaded'] == 'EditLoop.fx' and result['effects'][0]['status'] == 'ok' and result['effects'][0]['file'] == 'EditLoop.fx', result
    assert result['parameters'] == 'unchanged' and result['undoHistory'] == 'kept' and strength() == [0.25], result
    assert data(tool('get_edit_history'))['canUndo'] is True
    changed = export('b-yellow')
    before_a, before_b = digest(baseline), digest(changed)
    diff = compare(baseline, changed)
    assert not diff['identical'] and diff['changedShare'] == 1 and diff['channels']['blue']['meanDelta'] < -40 and diff['channels']['red']['meanDelta'] > 40, diff
    # Strength 0.25 moves every channel by 0.25 × 255 ≈ 64, so MSE = 64² and PSNR = 10·log10(255² / 64²) ≈ 12.0 dB.
    assert abs(diff['psnr'] - 12.0) < 0.1 and diff['channels']['green']['maxAbs'] == 64 and diff['changedBounds']['width'] == 64, diff
    heat = work / 'heat-left.png'
    half = compare(baseline, changed, region=[0, 0, 0.5, 1], threshold=10, diffPath=str(heat))
    assert half['pixels'] == 32 * 48 and Image.open(heat).size == (32, 48) and max(Image.open(heat).convert('L').getdata()) > 200, half
    again = call('compare_images', a=str(baseline), b=str(changed), diffPath=str(heat))
    assert again.get('isError') and 'already exists' in text(again), again
    assert digest(baseline) == before_a and digest(changed) == before_b, 'compare_images changed an input'
    print('PASS: an edited constant reloads alone, keeps Strength and undo history, and compare_images measures the change with a heat map', flush=True)

    edit(ORIGINAL)
    reload(effectName='EditLoop.fx')
    same = compare(baseline, export('c-reverted'))
    assert same['identical'] and same['psnr'] is None and same['changedPixels'] == 0 and same['changedBounds'] is None, same
    print('PASS: reverting the source and reloading reproduces the baseline pixels exactly', flush=True)

    broken = ORIGINAL.replace('static const float3', 'this is not valid FX;\nstatic const float3')
    edit(broken)
    result = reload(effectName='EditLoop.fx')
    effect = result['effects'][0]
    assert effect['status'] == 'errors' and result['summary']['errors'] == 1 and result['note'], result
    assert any(d['severity'] == 'error' and d['location'].startswith('EditLoop.fx:4') for d in effect['diagnostics']), effect
    assert data(tool('get_status')).get('connected', True) is not False
    failed = call('export_image', path=str(work / 'must-fail.png'), warmupFrames=3)
    assert failed.get('isError') and not (work / 'must-fail.png').exists(), failed
    edit(ORIGINAL)
    result = reload(effectName='EditLoop.fx')
    assert result['effects'][0]['status'] == 'ok' and technique_on() is True and strength() == [0.25], result
    assert compare(baseline, export('d-fixed'))['identical']
    print('PASS: a syntax error is reported with its file and line, export refuses the broken effect, and fixing it restores technique and parameters', flush=True)

    edit(ORIGINAL.replace('static const float3 Target', 'uniform float Extra < ui_type = "slider"; > = 0.5;\nstatic const float3 Target'))
    result = reload(effectName='EditLoop.fx')
    assert result['parameters'] == 'changed' and result['undoHistory'].startswith('restarted') and strength() == [0.25], result
    knowledge = text(tool('get_effect_knowledge', effectName='EditLoop.fx'))
    assert 'POSSIBLY STALE' in knowledge, knowledge
    everything = reload()
    assert everything['reloaded'] == 'all effects' and everything['summary']['ok'] >= 1 and everything['effects'] == [], everything
    unknown = call('reload_effects', effectName='Missing.fx')
    assert unknown.get('isError') and 'full reload' in text(unknown), unknown
    small = work / 'small.png'; Image.new('RGB', (32, 24)).save(small)
    mismatch = call('compare_images', a=str(baseline), b=str(small))
    assert mismatch.get('isError') and 'differ in size' in text(mismatch), mismatch
    print('PASS: a new uniform restarts undo history but keeps values, edited sources mark notes stale, full and unknown reloads and size mismatches are handled', flush=True)
finally:
    proc.stdin.close()
    try: proc.wait(timeout=15)
    except subprocess.TimeoutExpired: proc.terminate(); proc.wait(timeout=10)
