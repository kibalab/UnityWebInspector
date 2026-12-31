---
order: 3
description: Pulse Scope のカスタムインスペクターで、波形の周期数や色、エコーの遅れを調整します。
---

# カスタムエディター

## Pulse Scope {#example}

**Echo** をオフにすると、紫色の波形と **Delay** が消えます。もう一度オンにして **Delay** を動かすと、紫色の波形が左右にずれます。**Cycles** で表示する周期数を、**Trace** で元の波形の色を変えられます。

## 波形と入力欄の描画 {#code}

`OnInspectorGUI` は `DrawScope` で波形を描き、その下に操作項目を並べます。`pulse.echo` が有効なときだけ **Delay** のスライダーを表示します。

:::snippet @sample/Editor/PulseScopeEditor.cs method=PulseScopeEditor.OnInspectorGUI

この例で使う波形の描画機能は、v0.6.1 のリリース後に [main ブランチ](https://github.com/kibalab/UnityWebInspector/tree/main/site/samples) に追加されました。
