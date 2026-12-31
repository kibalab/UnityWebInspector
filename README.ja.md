# UnityWebInspector

[한국어](README.md) · [English](README.en.md) · 日本語 · [マニュアル](https://kibalab.github.io/UnityWebInspector/ja/)

Unity で選択した GameObject、Material、ScriptableObject のインスペクターを静的な Web ページに書き出します。ブラウザーで値を変更すると、カスタムエディターの表示条件や入力値の制限が再適用されます。変更内容は Unity プロジェクトには保存されません。

## インストール

Unity 2022.3 以降の Package Manager で **Add package from git URL** を選び、次の URL を入力します。

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.0
```

Git を使わない場合は [0.6.0 のアーカイブ](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.0/com.kibalab.web-inspector-0.6.0.tgz)をダウンロードし、**Add package from tarball** で開きます。ソースを編集する場合は **Add package from disk** でパッケージの [package.json](unity/com.kibalab.web-inspector/package.json) を選びます。

## Speed Limiter の例

1. Package Manager の **Samples** から **Speed Limiter** をインポートし、GameObject に追加します。
2. その GameObject を選択し、**Tools → Web Inspector → Export Web Inspector (Portable)** で空のフォルダーを指定します。
3. [書き出したフォルダーを Web サーバーで開き](unity/com.kibalab.web-inspector/README.md#日本語)、**Enable Speed** をオンにすると **Speed** が表示されます。`120` を入力すると、上限の `100` に補正されます。

## 開発

[Editor/Portable](unity/com.kibalab.web-inspector/Editor/Portable) はシリアライズされた値、エディターのスタイル、関連するメソッドの .NET 共通中間言語（CIL）の命令を収集します。[WebRuntime~](unity/com.kibalab.web-inspector/WebRuntime~) はブラウザーで命令を実行し、GUI の呼び出しを HTML のコントロールとして描画します。

Node.js 22 以降で `npm test` を実行するとランタイムを検証できます。`npm run release` はテスト後にリポジトリのルートに UPM アーカイブを作成します。追加の npm パッケージは不要です。

Windows の PowerShell 7 で次のコマンドを実行すると、各 Unity バージョンの新規プロジェクトに同じアーカイブをインストールし、カスタムエディター、プロジェクト内のアセット、Standard マテリアルの書き出しを検証します。

```powershell
./scripts/pack-portable.ps1 -Verify -Version 2022.3.22f1
./scripts/pack-portable.ps1 -VerifyOnly -Version 6000.1.13f1
```

[Tora](https://github.com/kibalab/Tora) CLI 0.15.0 をインストールし、`npm run docs` を実行すると、`build/` にドキュメントが生成されます。実行ファイルのパスは `TORA_BIN` で指定できます。

[MIT ライセンス](LICENSE)
