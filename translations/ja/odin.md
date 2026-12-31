---
order: 4
description: Drone Loadout で、Odin Inspector の属性によるタブや条件付きの入力欄、ボタンの動作を確認します。
---

# Odin Inspector

## Drone Loadout {#example}

**Flight** タブで **Afterburner** をオンにし、**Multiplier** を 3 にして **Test thrust** を押すと、**Energy** が減り、**Heat** が増えます。**Recharge** で充電できます。**Lights** タブで **Running lights** をオフにすると、**Tint** と **Intensity** が編集できなくなります。

## 属性とボタンの書き出し {#code}

Unity で Odin Inspector 3.3.1.12 の属性と、`DroneLoadout` に定義したボタンの処理を読み取って書き出します。ブラウザーではこのデータを使い、Sirenix のプラグイン本体は実行しません。

:::snippet @sample/DroneLoadout.cs lines=6-22

Odin Inspector の属性への対応は、v0.6.1 のリリース後に [main ブランチ](https://github.com/kibalab/UnityWebInspector/tree/main/site/samples) に追加されました。
