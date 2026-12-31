import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import test from 'node:test';
import {gunzipSync} from 'node:zlib';
import {createScene} from '../unity/com.kibalab.web-inspector/WebRuntime~/scene.js';

const data = gunzipSync(readFileSync(new URL('../site/showcase.json.gz', import.meta.url))).toString();
const {pulse, drone} = JSON.parse(data);

function open(sample, type) {
  const scene = createScene(sample);
  const editor = scene.editor(sample.objects.find(o => o.type === type).id);
  editor.run();
  const field = label => editor.commands.find(c => c.label === label);
  const edit = (label, value) => editor.edit(field(label), value);
  const tab = index => editor.edit(editor.commands.find(c => c.kind === 'tabs'), index);
  return {scene, editor, field, edit, tab};
}

test('the published examples contain only sample-owned method bodies', () => {
  assert.doesNotMatch(data, /Sirenix\.|[a-z]:[\\/]/i);
  for (const [sample, owners] of [[pulse, ['PulseScope', 'PulseScopeEditor']], [drone, ['DroneLoadout']]]) {
    const bodies = sample.il.methods.filter(m => m.code?.length);
    assert.deepEqual([...new Set(bodies.map(m => m.owner))].sort(), owners);
    assert.deepEqual(sample.il.diagnostics, []);
    assert.deepEqual(sample.warnings, []);
  }
});

test('Pulse Scope redraws the graph and hides the echo and delay together', () => {
  const {scene, editor, field, edit, tab} = open(pulse, 'PulseScope');
  const ops = () => editor.commands.find(c => c.kind === 'drawing').ops;
  const lines = () => ops().filter(op => op.kind === 'line');
  assert.equal(lines().length, 4);
  const sine = lines().at(-1).points;
  assert.equal(sine.length, 257);
  tab(1);
  assert.notDeepEqual(lines().at(-1).points, sine);
  edit('Cycles', 5);
  edit('Amplitude', 0.5);
  assert.ok(ops().some(op => /5 CYCLES.*50%/.test(op.text)));
  assert.ok(field('Delay'));
  edit('Echo', false);
  assert.equal(lines().length, 2);
  assert.equal(field('Delay'), undefined);
  assert.deepEqual(scene.diagnostics, []);
});

test('Drone Loadout applies Odin conditions and reproduces the two Unity thrust readings', () => {
  const {scene, field, edit, tab} = open(drone, 'DroneLoadout');
  const readings = () => [field('Energy').value, field('Heat').value];
  assert.equal(field('Energy').kind, 'progress');
  assert.equal(field('Multiplier'), undefined);
  edit('Test thrust', true);
  assert.deepEqual(readings(), [59, 34]);
  edit('Afterburner', true);
  assert.equal(field('Multiplier').value, 2);
  edit('Test thrust', true);
  assert.deepEqual(readings(), [47, 46]);
  edit('Multiplier', 9);
  assert.equal(field('Multiplier').value, 3);
  edit('Recharge', true);
  assert.deepEqual(readings(), [100, 0]);
  tab(1);
  assert.equal(field('Multiplier'), undefined);
  assert.equal(field('Intensity').disabled, false);
  edit('Running lights', false);
  assert.equal(field('Tint').disabled, true);
  assert.equal(field('Intensity').disabled, true);
  assert.deepEqual(scene.diagnostics, []);
});
