"""Check committed package structure without requiring Unity or third party libraries."""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1] / 'plugins' / 'classlink.unity.auth'
guids = {}
count = 0
for path in root.rglob('*'):
    if path.suffix == '.meta':
        assert Path(str(path)[:-5]).exists(), f'Orphan meta: {path}'
        continue
    meta = Path(str(path) + '.meta')
    assert meta.exists(), f'Missing meta: {path}'
    match = re.search(r'^guid: ([a-f0-9]{32})$', meta.read_text(encoding='utf-8'), re.M)
    assert match, f'Invalid GUID: {meta}'
    guid = match.group(1)
    assert guid not in guids, f'Duplicate GUID: {meta}'
    guids[guid] = path
    count += 1
    if path.suffix in ('.json', '.asmdef'):
        json.loads(path.read_text(encoding='utf-8'))
package = json.loads((root / 'package.json').read_text())
assert package['name'] == 'classlink.unity.auth' and package['unity'] == '6000.3'
runtime = json.loads((root / 'Runtime/ClassLink.Unity.Auth.asmdef').read_text())
editor = json.loads((root / 'Editor/ClassLink.Unity.Auth.Editor.asmdef').read_text())
assert runtime['name'] == 'ClassLink.Unity.Auth'
assert runtime['rootNamespace'] == 'ClassLink.Unity.Auth'
assert editor['name'] == 'ClassLink.Unity.Auth.Editor'
assert not runtime.get('includePlatforms') and 'Editor' in editor['includePlatforms']
assert 'ClassLink.Unity.Auth' in editor['references']
for path in (root / 'Runtime').rglob('*.cs'):
    assert 'UnityEditor' not in path.read_text(encoding='utf-8'), f'Editor API in Runtime: {path}'
scene = root / 'Runtime/Scenes/AuthScene.unity'
scene_text = scene.read_text(encoding='utf-8')
script_guid = re.search(r'm_Script: .*guid: ([a-f0-9]{32})', scene_text).group(1)
assert guids[script_guid] == root / 'Runtime/AuthSceneController.cs'
scene_guid = re.search(r'^guid: (.+)$', Path(str(scene) + '.meta').read_text(), re.M).group(1)
assert scene_guid in (root / 'Editor/AuthSetup.cs').read_text(encoding='utf-8')
assert not list(root.rglob('*.asset')), 'Project settings must be outside package'
print(f'PASS: {count} package assets/folders, JSON/asmdef, unique GUIDs, scene references, Runtime separation.')
