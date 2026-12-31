---
order: 2
description: Unity パッケージをインストールし、Speed Limiter のサンプルを静的サイトで公開します。
---

# インストールと書き出し

## Unity へのインストール {#install}

Unity 2022.3 以降で **Window → Package Manager** を開きます。**Add package from git URL** を選び、次の URL を貼り付けます。

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.0
```

Git を使わない場合は [0.6.0 のパッケージ](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.0/com.kibalab.web-inspector-0.6.0.tgz)をダウンロードし、**Add package from tarball** を選びます。

## サンプルの書き出し {#export}

1. Package Manager で **Web Inspector Exporter → Samples** を開き、**Speed Limiter** をインポートします。
2. GameObject に `SpeedLimiter` を追加し、Hierarchy でその GameObject を選択します。
3. **Tools → Web Inspector → Export Web Inspector (Portable)** を選び、空のフォルダーを指定します。

## プレビューと公開 {#publish}

Python 3 をインストールし、書き出したフォルダーで次のコマンドを実行します。

```sh
python -m http.server 8000 --bind 127.0.0.1
```

[ローカルプレビュー](http://127.0.0.1:8000/)を開き、[チェックボックス](./index.md#example)を操作します。ページは HTTP 経由で `inspector.json` を読み込みます。`index.html` を直接開くと、ブラウザーが読み込みをブロックする場合があります。

コンポーネントを 1 つだけ表示するには、ページの URL の末尾に `?component=SpeedLimiter&panel=content` を付けます。`SpeedLimiter` は表示するコンポーネントの型名に置き換えます。

フォルダー全体をアップロードする前に、`inspector.json` 内のシリアライズされた値、アセットのパス、メソッドの命令を確認してください。未対応の API 呼び出しはページの診断情報に表示されます。
