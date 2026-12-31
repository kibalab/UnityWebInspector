import assert from 'node:assert/strict';
import {readFileSync, readdirSync} from 'node:fs';
import {join} from 'node:path';
import {createScene} from '../unity/com.kibalab.web-inspector/WebRuntime~/scene.js';

const [project, version] = process.argv.slice(2);
const runtime = new URL('../unity/com.kibalab.web-inspector/WebRuntime~/', import.meta.url);
const files = readdirSync(runtime).filter(name => /\.(js|css|html)$/.test(name));

function load(folder) {
  const dir = join(project, folder);
  assert.deepEqual(readdirSync(dir).sort(), [...files, 'inspector.json'].sort());
  for (const file of files) {
    assert.deepEqual(readFileSync(join(dir, file)), readFileSync(new URL(file, runtime)), file);
  }
  const data = JSON.parse(readFileSync(join(dir, 'inspector.json'), 'utf8'));
  assert.equal(data.version, version);
  assert.deepEqual(data.il.diagnostics, []);
  assert.deepEqual(data.warnings, []);
  assert.ok(data.skin.textures[data.skin.icons['GameObject Icon']]);
  return data;
}

const data = load('Export');
const component = data.objects.find(o => o.type === 'SpeedLimiter');
assert.equal(component.editor, 'SpeedLimiterEditor');
const scene = createScene(data);
const editor = scene.editor(component.id);
editor.run();
const field = name => editor.commands.find(c => c.label === name);
assert.equal(field('Speed'), undefined);
editor.edit(field('Enable Speed'), true);
for (const [input, expected] of [[120, 100], [-1, 0], [43, 43]]) {
  editor.edit(field('Speed'), input);
  assert.equal(editor.values.speed, expected);
}
editor.edit(field('Enable Speed'), false);
assert.equal(field('Speed'), undefined);
assert.deepEqual(scene.diagnostics, []);

const assets = load('ProjectExport');
assert.equal(assets.objects.find(o => o.type === 'InspectorProject').contextMenu[0].label, 'Surface/Boost');
assert.ok(assets.objects.find(o => o.type === 'SurfaceProfile').labels.includes('Finish'));
assert.ok(assets.templates['InspectorProject+Band']);
assert.ok(assets.templates.SurfaceProfile.fields.some(f => f.name === 'tint'));

const material = load('MaterialExport');
const shader = material.objects.find(o => o.id === material.root).material;
assert.equal(shader.type, 'UnityEditor.StandardShaderGUI');
const onGUI = material.il.methods[shader.onGUI];
assert.equal(onGUI.name, 'OnGUI');
assert.ok(onGUI.code.length);
console.log(`Unity ${version}: sample, assets, Standard ShaderGUI and ${files.length} web files verified`);
