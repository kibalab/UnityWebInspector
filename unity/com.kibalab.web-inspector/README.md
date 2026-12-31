# Web Inspector Exporter

1. Unity에서 GameObject, Material 또는 ScriptableObject를 선택합니다.
2. **Tools → Web Inspector → Export Web Inspector (Portable)** 메뉴에서 빈 폴더를 지정합니다.
3. 해당 폴더에서 `python -m http.server 8000 --bind 127.0.0.1`을 실행하고 [브라우저에서 엽니다](http://127.0.0.1:8000/). 같은 폴더를 정적 웹 서버에 올려도 됩니다.

Package Manager의 **Samples**에서 **Speed Limiter**를 가져와 GameObject에 추가하고 내보내 보세요. 웹에서 **Enable Speed**를 켜면 **Speed**가 표시됩니다. 120을 입력하면 100으로 제한됩니다. 컴포넌트만 표시하려면 주소 뒤에 `?component=SpeedLimiter&panel=content`를 붙입니다.

브라우저의 변경 사항은 Unity 프로젝트에 저장되지 않습니다. 지원하지 않는 API 호출은 진단 정보에 표시됩니다. 게시 전 `inspector.json`에 포함된 직렬화 값, 에셋 경로와 메서드 명령을 확인하세요.
