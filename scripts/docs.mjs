import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {copyFileSync, mkdirSync, readFileSync, readdirSync, writeFileSync} from 'node:fs';
import {dirname, join, relative, sep} from 'node:path';
import {gzipSync, gunzipSync} from 'node:zlib';
import {createScene} from '../unity/com.kibalab.web-inspector/WebRuntime~/scene.js';

const pkg = 'unity/com.kibalab.web-inspector';
const runtime = pkg + '/WebRuntime~';
const examples = 'site/examples.json.gz';
const read = path => readFileSync(path, 'utf8');
const json = path => JSON.parse(read(path));
const out = 'build';
const panels = {
  index: {name: 'speed', title: 'Speed Limiter', query: '&amp;component=SpeedLimiter', height: 78},
  material: {name: 'standard', title: 'Standard · ShaderGUI', query: '', height: 650}
};

// Both scenes come from the same PackageProbe run. Keep one copy of the editor skin.
if (process.argv[2] === '--refresh') {
  const project = process.argv[3];
  const {skin, ...speed} = json(join(project, 'Export/inspector.json'));
  const {skin: other, ...standard} = json(join(project, 'MaterialExport/inspector.json'));
  assert.equal(speed.version, '2022.3.22f1');
  assert.equal(standard.version, speed.version);
  assert.deepEqual(skin, other);
  writeFileSync(examples, gzipSync(JSON.stringify({skin, speed, standard}), {level: 9}));
}
const {skin, speed, standard} = JSON.parse(gunzipSync(readFileSync(examples)));
const editor = createScene(speed).editor(speed.objects.find(o => o.type === 'SpeedLimiter').id);
editor.run();
const field = label => editor.commands.find(c => c.label === label);
assert.equal(field('Speed'), undefined);
editor.edit(field('Enable Speed'), true);
editor.edit(field('Speed'), 120);
assert.equal(editor.values.speed, 100);
const shader = standard.objects.find(o => o.id === standard.root).material;
assert.equal(shader.type, 'UnityEditor.StandardShaderGUI');
assert.ok(standard.il.methods[shader.onGUI].code.length);

// Tora snippet paths cannot contain the tilde in Unity's Samples~ folder.
mkdirSync('shared/snippets', {recursive: true});
copyFileSync(pkg + '/Samples~/SpeedLimiter/Editor/SpeedLimiterEditor.cs', 'shared/snippets/SpeedLimiterEditor.cs');
const tora = process.env.TORA_BIN || 'tora';
assert.match(execFileSync(tora, ['--version'], {encoding: 'utf8'}), /\b0\.15\.0\b/);
execFileSync(tora, ['check', '.'], {stdio: 'inherit'});
execFileSync(tora, ['build', '.', '--target', 'web', '--out', out], {stdio: 'inherit'});

const dir = join(out, 'examples');
mkdirSync(dir, {recursive: true});
copyFileSync('site/guide.css', join(out, 'assets/guide.css'));
for (const file of readdirSync(runtime).filter(f => /\.(css|js)$/.test(f))) {
  copyFileSync(join(runtime, file), join(dir, file));
}
const shell = read(join(runtime, 'index.html')).replaceAll('="./', '="../');
for (const [name, scene] of Object.entries({speed, standard})) {
  mkdirSync(join(dir, name), {recursive: true});
  writeFileSync(join(dir, name, 'index.html'), shell);
  writeFileSync(join(dir, name, 'inspector.json'), JSON.stringify({...scene, skin}));
}

const pages = json(join(out, 'pages.json'));
for (const locale of ['en', 'ko', 'ja']) {
  assert.deepEqual(pages.filter(p => p.locale === locale).map(p => p.id).sort(), ['export', 'index', 'material']);
}
for (const {id, url} of pages) {
  const panel = panels[id];
  const file = join(out, url);
  const base = relative(dirname(file), out).split(sep).join('/') || '.';
  const css = `<link rel="stylesheet" href="${base}/assets/guide.css">`;
  let html = read(file).replace('</head>', css + '</head>');
  if (panel) {
    const src = `${base}/examples/${panel.name}/?panel=content${panel.query}`;
    const frame = `<iframe class="inspector" title="${panel.title}" src="${src}" height="${panel.height}"></iframe>`;
    const intro = /<h2 id="example">[^<]+<\/h2>\s*<p>.*?<\/p>/;
    assert.match(html, intro, file);
    html = html.replace(intro, '$&\n' + frame);
  }
  writeFileSync(file, html);
}
