import assert from 'node:assert/strict';
import test from 'node:test';
import {createScene} from '../unity/com.kibalab.web-inspector/WebRuntime~/scene.js';

function open(fields, code, calls = []) {
  const methods = code ? [
    {owner:'ExampleEditor', name:'OnInspectorGUI', hasThis:true, args:[], returns:'System.Void', code},
    ...calls
  ] : [];
  const scene = createScene({
    objects:[{id:1, type:'Example', fields, editor:'ExampleEditor', onGUI:code ? 0 : -1}],
    il:{types:[], methods, fields:fields.map(({name,type}) => ({owner:'Example', name, type}))}
  });
  const editor = scene.editor(1);
  editor.run();
  return {scene, editor};
}

test('a custom inspector writes a toggle to its target and redraws the guarded label', () => {
  const {scene, editor} = open([
    {name:'expanded', type:'System.Boolean', kind:'Boolean', value:'false'}
  ], [
    // target.expanded = EditorGUILayout.Toggle("Expanded", target.expanded)
    'ldarg.0', 'call 1', 'dup', 'ldstr Expanded', 'ldarg.0', 'call 1', 'ldfld 0', 'call 2', 'stfld 0',
    'ldfld 0', 'brfalse 13', 'ldstr Details', 'call 3', 'ret'
  ], [
    {owner:'UnityEditor.Editor', name:'get_target', hasThis:true, args:[], returns:'UnityEngine.Object'},
    {owner:'UnityEditor.EditorGUILayout', name:'Toggle', args:['System.String','System.Boolean'], returns:'System.Boolean'},
    {owner:'UnityEditor.EditorGUILayout', name:'LabelField', args:['System.String'], returns:'System.Void'}
  ]);
  const labels = () => editor.commands.map(c => c.label);
  assert.deepEqual(labels(), ['Expanded']);
  editor.edit(editor.commands[0], true);
  assert.equal(editor.values.expanded, true);
  assert.deepEqual(labels(), ['Expanded','Details']);
  editor.edit(editor.commands[0], false);
  assert.deepEqual(labels(), ['Expanded']);
  assert.deepEqual(scene.diagnostics, []);
});

test('a range clamps edits, ignores stale commands and restores the exported value', () => {
  const {editor} = open([{name:'weight', type:'System.Single', kind:'Float', value:'0.5', min:'0', max:'1'}]);
  const original = editor.commands[0];
  assert.equal(original.kind, 'slider');
  editor.edit(original, 2);
  assert.equal(editor.values.weight, 1);
  editor.edit(original, 0);
  assert.equal(editor.values.weight, 1);
  editor.edit(editor.commands[0], -1);
  assert.equal(editor.values.weight, 0);
  editor.reset();
  assert.equal(editor.commands[0].value, 0.5);
});

test('an unsupported editor call reports one diagnostic and falls back to editable fields', () => {
  const {scene, editor} = open(
    [{name:'count', type:'System.Int32', kind:'Integer', value:'3'}],
    ['call 1', 'ret'],
    [{owner:'Example.Native', name:'OpenPanel', args:[], returns:'System.Void'}]
  );
  editor.run();
  const warning = editor.commands.find(c => c.kind === 'help');
  assert.equal(warning.style, 'warning');
  assert.match(warning.label, /Unsupported API Example\.Native\.OpenPanel/);
  editor.edit(editor.commands.find(c => c.key === 'count'), 7);
  assert.equal(editor.values.count, 7);
  assert.deepEqual(scene.diagnostics, [warning.label]);
});
