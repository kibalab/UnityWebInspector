# Web Inspector Exporter

[한국어](#한국어) · [English](#english) · [日本語](#日本語)

## 한국어

1. Unity에서 GameObject, Material 또는 ScriptableObject를 선택합니다.
2. **Tools → Web Inspector → Export Web Inspector (Portable)** 메뉴에서 빈 폴더를 지정합니다.
3. 내보낸 폴더에서 `python -m http.server 8000 --bind 127.0.0.1`을 실행하고 [브라우저에서 엽니다](http://127.0.0.1:8000/). 폴더 전체를 정적 웹 서버에 올려도 됩니다.

Package Manager의 **Samples**에서 **Speed Limiter**를 가져와 GameObject에 추가한 뒤 내보냅니다. 웹에서 **Enable Speed**를 켜면 **Speed**가 나타나고, `120`을 입력하면 `100`으로 제한됩니다. 컴포넌트만 표시하려면 주소 뒤에 `?component=SpeedLimiter&panel=content`를 붙입니다.

브라우저에서 바꾼 값은 Unity에 저장되지 않습니다. 지원하지 않는 API 호출은 진단 정보에 표시됩니다. 공개 전 `inspector.json`의 직렬화 값, 에셋 경로, 메서드 명령을 확인하세요.

[사용 설명서](https://kibalab.github.io/UnityWebInspector/ko/)

## English

1. Select a GameObject, Material, or ScriptableObject in Unity.
2. Choose **Tools → Web Inspector → Export Web Inspector (Portable)** and select an empty folder.
3. Run `python -m http.server 8000 --bind 127.0.0.1` in the exported folder and [open the page](http://127.0.0.1:8000/). You can also host the entire folder on a static web server.

Import **Speed Limiter** from **Samples** in Package Manager, add it to a GameObject, and export it. In the browser, turn on **Enable Speed** to reveal **Speed**. Entering `120` sets the value to `100`. Append `?component=SpeedLimiter&panel=content` to the URL to show only that component.

Browser edits stay in the browser. Diagnostics list unsupported API calls. Before publishing, review the serialized values, asset paths, and method instructions in `inspector.json`.

[Documentation](https://kibalab.github.io/UnityWebInspector/)

## 日本語

1. Unity で GameObject、Material、ScriptableObject のいずれかを選択します。
2. **Tools → Web Inspector → Export Web Inspector (Portable)** で空のフォルダーを指定します。
3. 書き出したフォルダーで `python -m http.server 8000 --bind 127.0.0.1` を実行し、[ブラウザーで開きます](http://127.0.0.1:8000/)。フォルダー全体を静的 Web サーバーに配置することもできます。

Package Manager の **Samples** から **Speed Limiter** をインポートし、GameObject に追加して書き出します。ブラウザーで **Enable Speed** をオンにすると **Speed** が表示されます。`120` を入力すると上限の `100` に補正されます。コンポーネントだけを表示するには URL の末尾に `?component=SpeedLimiter&panel=content` を付けます。

ブラウザーでの変更は Unity に保存されません。未対応の API 呼び出しは診断情報に表示されます。公開前に `inspector.json` のシリアライズされた値、アセットのパス、メソッドの命令を確認してください。

[マニュアル](https://kibalab.github.io/UnityWebInspector/ja/)
