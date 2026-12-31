---
order: 4
description: Odin Inspector 속성으로 묶은 게이지, 탭, 조건부 필드와 버튼을 조작합니다.
---

# Odin Inspector

## Drone Loadout {#example}

**Afterburner**를 켜고 **Multiplier**를 3으로 올려 보세요. **Test thrust**를 누르면 에너지가 줄고 발열이 늘어납니다. **Recharge**로 충전한 다음 **Lights** 탭에서 **Running lights**를 끄면 색상과 밝기 조절이 비활성화됩니다.

## 속성이 제어하는 항목 {#code}

`BoxGroup`은 `ProgressBar` 세 개를 한데 묶습니다. `TabGroup`은 **Flight**와 **Lights**를 나누고, `ShowIf`는 애프터버너가 켜졌을 때만 **Multiplier**를 표시합니다. 버튼을 누르면 드론에 작성한 C# 메서드가 실행됩니다.

:::snippet @sample/DroneLoadout.cs lines=6-22

Odin Inspector 3.3.1.12로 만든 예제입니다. 브라우저는 지원하는 속성 정보와 예제의 메서드 명령을 읽습니다. Odin 편집기 자체를 불러오지 않으며, 모든 커스텀 드로어를 지원하지는 않습니다.

이 예제의 속성 지원은 0.6.1 이후에 추가됐습니다. [main 브랜치에서 예제 소스 보기](https://github.com/kibalab/UnityWebInspector/tree/main/site/samples)
