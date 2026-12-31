---
order: 3
description: 커스텀 에디터에서 파형과 색상을 바꾸면 그래프가 다시 그려집니다.
---

# 커스텀 에디터

## Pulse Scope {#example}

**Triangle**이나 **Square**를 선택하고 **Cycles**를 움직여 보세요. **Trace** 색상칸을 누르면 주 파형의 색을 바꿀 수 있습니다. **Echo**를 끄면 보라색 파형과 **Delay** 슬라이더가 함께 사라집니다.

## 파형을 그리는 코드 {#code}

`OnInspectorGUI`에서 `EditorGUI.DrawRect`로 격자를 그리고 `Handles.DrawAAPolyLine`으로 257개 점을 잇습니다. **Amplitude**를 조절하면 각 점의 높이와 그래프 위의 백분율이 함께 바뀝니다.

:::snippet @sample/Editor/PulseScopeEditor.cs method=PulseScopeEditor.OnInspectorGUI

이 예제의 그래프 그리기 기능은 0.6.1 이후에 추가됐습니다. [main 브랜치에서 PulseScope와 에디터 소스 보기](https://github.com/kibalab/UnityWebInspector/tree/main/site/samples)
