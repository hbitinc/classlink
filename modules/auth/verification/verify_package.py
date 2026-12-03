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
    if path.suffix in ('.json', '.asmdef', '.inputactions'):
        json.loads(path.read_text(encoding='utf-8'))
package = json.loads((root / 'package.json').read_text())
assert package['name'] == 'classlink.unity.auth' and package['unity'] == '6000.3'
assert package['dependencies']['com.unity.modules.jsonserialize'] == '1.0.0', 'Declare the runtime JSON module'
assert package['dependencies']['com.unity.modules.unitywebrequest'] == '1.0.0', 'Declare the runtime web request module'
runtime = json.loads((root / 'Runtime/Scripts/ClassLink.Unity.Auth.asmdef').read_text())
editor = json.loads((root / 'Editor/Scripts/ClassLink.Unity.Auth.Editor.asmdef').read_text())
assert runtime['name'] == 'ClassLink.Unity.Auth'
assert runtime['rootNamespace'] == 'ClassLink.Unity.Auth'
assert editor['name'] == 'ClassLink.Unity.Auth.Editor'
assert not runtime.get('includePlatforms') and 'Editor' in editor['includePlatforms']
assert 'ClassLink.Unity.Auth' in editor['references']
for path in (root / 'Runtime').rglob('*.cs'):
    assert 'UnityEditor' not in path.read_text(encoding='utf-8'), f'Editor API in Runtime: {path}'
scene = root / 'Runtime/Data/Scenes/AuthScene.unity'
scene_text = scene.read_text(encoding='utf-8')
def guid_of(path):
    return re.search(r'^guid: ([a-f0-9]{32})$', Path(str(path) + '.meta').read_text(encoding='utf-8'), re.M).group(1)

controller_guid = guid_of(root / 'Runtime/Scripts/Core/AuthSceneController.cs')
assert scene_text.count(f'guid: {controller_guid},') == 1, 'AuthScene requires one controller'
ui = root / 'Runtime/Data'
scripts = root / 'Runtime/Scripts/UGUI'
prefab = (ui / 'Prefabs/AuthUI.prefab').read_text(encoding='utf-8')
assert guid_of(ui / 'Prefabs/AuthUI.prefab') in scene_text, 'Auth UI is not included by the scene'
for resource in ('AuthUGUIView.cs', 'AuthRoundedGraphic.cs', 'AuthVRCanvasPlacement.cs'):
    assert guid_of(scripts / resource) in prefab, f'Unreferenced UI script: {resource}'
for resource in ('Images/ClassLinkMark.png', 'Fonts/NotoSansKR-Regular.otf', 'Fonts/NotoSansKR-Bold.otf'):
    assert guid_of(ui / resource) in prefab, f'Unreferenced runtime UI resource: {resource}'
assert guid_of(scripts / 'AuthXRPointerRig.cs') in scene_text, 'Scene pointer rig is missing'
assert guid_of(ui / 'Input/AuthUI.inputactions') in scene_text, 'Scene input actions are missing'
assert guid_of(ui / 'Materials/XRPointer.mat') in scene_text, 'Scene pointer material is missing'
assert 'backend: {fileID: 0}' in scene_text, 'Use the built-in backend without a provider asset'
assert (ui / 'Images/ClassLinkMark.png').read_bytes().startswith(b'\x89PNG\r\n\x1a\n'), 'Fetch the LFS PNG'
for font in ('NotoSansKR-Regular.otf', 'NotoSansKR-Bold.otf'):
    assert (ui / 'Fonts' / font).read_bytes().startswith(b'OTTO'), 'Fetch the LFS fonts'
ui_assembly = json.loads((scripts / 'ClassLink.Unity.Auth.UGUI.asmdef').read_text())
assert ui_assembly['name'] == 'ClassLink.Unity.Auth.UGUI'
assert 'ClassLink.Unity.Auth' in ui_assembly['references'] and 'UnityEngine.UI' in ui_assembly['references']
scene_guid = re.search(r'^guid: (.+)$', Path(str(scene) + '.meta').read_text(), re.M).group(1)
assert scene_guid in (root / 'Editor/Scripts/AuthSetup.cs').read_text(encoding='utf-8')
assert not list((root / 'Runtime/Data').rglob('*.cs')), 'Data contains code'
assert not any(p.suffix in ('.png', '.otf', '.prefab', '.unity', '.mat', '.inputactions') for p in (root / 'Runtime/Scripts').rglob('*')), 'Scripts contains resources'
assert not list(root.rglob('*.asset')), 'Project settings must be outside package'
print(f'PASS: {count} package assets/folders, JSON/asmdef, unique GUIDs, scene references, Runtime separation.')
