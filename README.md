# UnityWebInspector

한국어 · [English](README.en.md) · [日本語](README.ja.md) · [사용 설명서](https://kibalab.github.io/UnityWebInspector/ko/)

Unity에서 선택한 GameObject, Material, ScriptableObject의 인스펙터를 정적 웹 페이지로 내보냅니다. 브라우저에서 값을 바꾸면 커스텀 에디터의 조건문과 값 제한이 다시 적용됩니다. 변경한 값은 Unity 프로젝트에 저장되지 않습니다.

## 설치

Unity 2022.3 이상에서 Package Manager를 열고 **Add package from git URL**에 다음 주소를 입력합니다.

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.0
```

Git 없이 설치하려면 [0.6.0 설치 파일](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.0/com.kibalab.web-inspector-0.6.0.tgz)을 내려받아 **Add package from tarball**로 엽니다. 패키지 소스를 수정하려면 **Add package from disk**에서 [package.json](unity/com.kibalab.web-inspector/package.json)을 선택합니다.

## Speed Limiter 예제

1. Package Manager의 **Samples**에서 **Speed Limiter**를 가져와 GameObject에 추가합니다.
2. 이 오브젝트를 선택하고 **Tools → Web Inspector → Export Web Inspector (Portable)** 메뉴에서 빈 폴더를 지정합니다.
3. [내보낸 폴더를 웹 서버로 열고](unity/com.kibalab.web-inspector/README.md#한국어) **Enable Speed**를 켜면 **Speed**가 나타납니다. `120`을 입력하면 값이 `100`으로 제한됩니다.

## 개발

[Editor/Portable](unity/com.kibalab.web-inspector/Editor/Portable)은 직렬화된 값과 에디터 스타일, 관련 메서드의 .NET 중간 언어(CIL) 명령을 수집합니다. [WebRuntime~](unity/com.kibalab.web-inspector/WebRuntime~)는 브라우저에서 이 명령을 실행하고 GUI 호출을 HTML 컨트롤로 그립니다.

Node.js 22 이상에서 `npm test`로 런타임을 검사합니다. `npm run release`는 테스트 후 저장소 루트에 UPM 설치 파일을 만듭니다. 별도의 npm 의존성은 없습니다.

Windows에서 PowerShell 7로 아래 명령을 실행하면 각 Unity 버전의 새 프로젝트에 같은 패키지를 설치하고 커스텀 에디터, 프로젝트 에셋, Standard 머티리얼의 내보내기를 검증합니다.

```powershell
./scripts/pack-portable.ps1 -Verify -Version 2022.3.22f1
./scripts/pack-portable.ps1 -VerifyOnly -Version 6000.1.13f1
```

문서는 [Tora](https://github.com/kibalab/Tora) CLI 0.15.0을 설치하고 `npm run docs`로 빌드합니다. 결과는 `build/`에 생성됩니다. CLI 경로는 `TORA_BIN`으로 지정할 수 있습니다.

[MIT 라이선스](LICENSE)
