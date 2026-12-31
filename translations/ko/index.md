---
order: 1
description: 브라우저에서 커스텀 인스펙터를 조작하고 동작을 결정하는 C# 코드를 확인합니다.
---

# UnityWebInspector

Unity에서 GameObject, Material, ScriptableObject의 인스펙터를 웹 페이지로 내보냅니다. 독자가 브라우저에서 값을 바꿔도 Unity 프로젝트에는 저장되지 않습니다.

## Speed Limiter {#example}

**Enable Speed**를 켜면 **Speed**가 나타납니다. `120`을 입력하고 Enter를 누르면 값이 `100`으로 바뀝니다. 체크를 해제하면 필드가 사라집니다.

## 필드가 바뀌는 원리 {#code}

아래는 예제의 `OnInspectorGUI`입니다. 브라우저는 값이 바뀔 때마다 내보낸 명령을 다시 실행합니다. `if`는 필드를 표시할지 결정하고, `Mathf.Clamp`는 입력값을 0~100으로 제한합니다.

:::snippet @shared/snippets/SpeedLimiterEditor.cs method=SpeedLimiterEditor.OnInspectorGUI

[설치와 내보내기](./export.md) · [커스텀 에디터](./custom.md) · [Odin Inspector](./odin.md) · [Standard 머티리얼](./material.md) · [GitHub](https://github.com/kibalab/UnityWebInspector)
