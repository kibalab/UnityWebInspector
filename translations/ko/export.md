---
order: 2
description: Unity에 패키지를 설치하고 Speed Limiter 인스펙터를 웹에 게시합니다.
---

# 설치와 내보내기

## Unity에 설치하기 {#install}

Unity 2022.3 이상에서 **Window → Package Manager**를 엽니다. **Add package from git URL**을 선택하고 아래 주소를 붙여 넣습니다.

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.1
```

Git 없이 설치하려면 [0.6.1 패키지](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.1/com.kibalab.web-inspector-0.6.1.tgz)를 내려받아 **Add package from tarball**로 엽니다.

## 예제 내보내기 {#export}

1. Package Manager의 **Web Inspector Exporter → Samples**에서 **Speed Limiter**를 가져옵니다.
2. GameObject에 `SpeedLimiter` 컴포넌트를 추가하고 Hierarchy에서 해당 오브젝트를 선택합니다.
3. **Tools → Web Inspector → Export Web Inspector (Portable)** 메뉴에서 빈 폴더를 지정합니다.

## 미리 보고 게시하기 {#publish}

Python 3이 설치된 환경에서 내보낸 폴더를 열고 다음 명령을 실행합니다.

```sh
python -m http.server 8000 --bind 127.0.0.1
```

[로컬 미리보기](http://127.0.0.1:8000/)에서 [예제의 체크박스](./index.md#example)를 조작해 보세요. 페이지는 HTTP로 `inspector.json`을 읽기 때문에 `index.html`을 직접 열면 브라우저가 이 요청을 차단할 수 있습니다.

컴포넌트 하나만 표시하려면 주소 끝에 `?component=SpeedLimiter&panel=content`를 붙입니다. 다른 컴포넌트를 표시할 때는 `SpeedLimiter` 자리에 해당 타입 이름을 넣으세요.

폴더 전체를 웹 서버에 올리기 전에 `inspector.json`에 포함된 직렬화 값, 에셋 경로, 메서드 명령을 확인하세요. 지원하지 않는 API 호출은 페이지의 진단 정보에 표시됩니다.
