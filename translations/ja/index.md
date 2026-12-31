---
order: 1
description: ブラウザーで Unity のカスタムインスペクターを操作し、表示や入力値を制御する C# コードを確認します。
---

# UnityWebInspector

Unity から GameObject、Material、ScriptableObject を書き出すと、静的サイト上で読者がインスペクターを操作できます。変更はブラウザー内でのみ有効です。

## Speed Limiter {#example}

**Enable Speed** をオンにし、**Speed** に `120` を入力して Enter キーを押します。値が上限の `100` に補正されます。チェックを外すとフィールドが非表示になります。

## フィールドの仕組み {#code}

サンプルの `OnInspectorGUI` が **Speed** の表示条件を判定します。値を編集するたびに、ブラウザーは `Mathf.Clamp` の呼び出しを含む書き出し済みの命令を実行します。

:::snippet @shared/snippets/SpeedLimiterEditor.cs method=SpeedLimiterEditor.OnInspectorGUI

[インストールと書き出し](./export.md) · [カスタムエディター](./custom.md) · [Odin Inspector](./odin.md) · [Standard マテリアル](./material.md) · [GitHub](https://github.com/kibalab/UnityWebInspector)
