---
order: 5
description: マテリアルのインスペクターで Standard シェーダーを Cutout に切り替え、Alpha Cutoff を調整します。
---

# Standard マテリアル

## Rendering Mode {#example}

**Rendering Mode** を **Opaque** から **Cutout** に変更すると、**Main Maps** に **Alpha Cutoff** が表示されます。スライダーを動かした後、**Opaque** に戻すと非表示になります。

## マテリアルの書き出し {#export}

この例では Unity 2022.3 組み込みの Standard シェーダーを使います。表示される項目はシェーダーの `ShaderGUI` によって異なります。

Project ウィンドウで Material を選択し、**Tools → Web Inspector → Export Web Inspector (Portable)** を実行します。[書き出したフォルダーを Web サーバーで公開](./export.md#publish)すると、シーンを実行せずにインスペクターで設定を試せます。
