# Web Inspector

Unity에서 선택한 GameObject, Material, ScriptableObject의 인스펙터를 정적 웹 페이지로 내보냅니다. 브라우저에서 값을 바꾸면 커스텀 에디터의 조건문과 값 제한이 다시 실행됩니다.

## 설치

Unity Package Manager에서 **Add package from git URL**을 선택하고 아래 주소를 입력합니다.

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.0
```

Git 없이 설치하려면 [0.6.0 설치 파일](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.0/com.kibalab.web-inspector-0.6.0.tgz)을 내려받아 **Add package from tarball**로 엽니다. 소스를 직접 수정할 때는 **Add package from disk**에서 [패키지의 package.json](unity/com.kibalab.web-inspector/package.json)을 선택합니다.

[내보내기와 예제 실행](unity/com.kibalab.web-inspector/README.md)

## 개발

- [Editor/Portable](unity/com.kibalab.web-inspector/Editor/Portable)에서 선택 항목의 직렬화 값, 에디터 스타일, 관련 메서드의 .NET 중간 언어(CIL) 명령을 수집합니다.
- [WebRuntime~](unity/com.kibalab.web-inspector/WebRuntime~)에서 명령을 실행하고 GUI 호출을 HTML 컨트롤로 그립니다.

Node.js 22 이상에서 `npm test`로 런타임을 검사합니다. `npm run release`는 테스트 후 저장소 루트에 UPM 설치 파일을 만듭니다. 별도의 npm 의존성은 없습니다.

Windows에서 PowerShell 7로 아래 명령을 실행하면 새 Unity 프로젝트에 패키지를 설치하고 커스텀 에디터, 프로젝트 에셋, Standard 머티리얼을 내보내 검증합니다.

```powershell
./scripts/pack-portable.ps1 -Verify -Version 2022.3.22f1
./scripts/pack-portable.ps1 -VerifyOnly -Version 6000.1.13f1
```

[MIT](LICENSE)
