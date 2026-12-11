# DEADLOCK

한 화면에서 두 사람이 협력하는 연구소 좀비 탈출 게임이다. 가구를 조사해 퓨즈를 모으고, 두 사람이 발전기에 집결해 퓨즈를 장착한다. 담당자 한 명은 상호작용 키를 눌러 발전기를 가동하고 파트너는 좀비를 상대한다. 출구가 열리면 두 사람이 제한시간 안에 도착해야 한다.

| 기능 | P1 | P2 |
|---|---|---|
| 이동 | WASD | 방향키 |
| 사격 | F | Num1 |
| 상호작용 | E | Num2 |
| 회복 | Q | Num3 |
| 바리케이드 | R | Num4 |

F3으로 충돌 격자, 맵 버전, 좀비 A~D의 경로와 목표 타일 및 상태를 표시한다.

## Unity 실행

1. Unity Hub에서 Unity 6000.3.29f1 LTS와 Windows Build Support가 설치된 에디터로 이 폴더를 연다.
2. `Assets/Laboratory.unity` 씬을 열고 Play를 누른 후 **Start game**을 선택한다.
3. Windows x64 Player는 **DEADLOCK → Build Windows x64** 메뉴에서 빌드한다. 프로젝트 폴더와 같은 상위 경로의 `player/DEADLOCK.exe`가 출력 대상이다.

Windows x64 DLL은 `Assets/Plugins/x86_64/Deadlock.dll`에 연결되어 있다. 코어 업데이트 시 서버 저장소의 Visual Studio 2022 CMake Release 빌드 결과를 `./Copy-Native.ps1 -DllPath <파일>`로 교체한다.

48×36 연구소에는 다섯 방과 중앙 우회로, 1타일 출입구가 있다. 가구의 금색 표시로 조사 가능한 곳을 구분한다. 맵, 충돌 상태, 가구 유형은 네이티브 스냅샷을 따른다. DLL을 교체할 때는 Unity를 먼저 종료한다.

## 아키텍처와 검증

Unity? URP 2D Renderer? ????. ???? ???? ??? ?? ?? ??? ???, ??? ???? SpriteRenderer? ????. ?? ???? HUD ?? ????? ? Bounds? ????? ?? ???. ???? ???? ??? ??? ??? SpriteRenderer Bounds? ?? ???? ????. C++ ??? ???? ?? 2?? ?? A* ?? 4?? ????.

아틀라스는 스크립트에서 그린 도형을 768×768로 래스터화한 뒤 Lanczos로 256×256 프레임을 생성한다. 프레임당 사방에 4픽셀 패딩을 두고 Unity에서 Bilinear 및 무압축으로 가져온다. Pillow 설치 후 `python Tools/make_lab_art.py`로 재생성한다.

Unity 설치본의 Roslyn과 엔진 참조 어셈블리로 C#을 컴파일했다. .NET 8에서 `Tools/AbiSmoke.cs`와 `Assets/Native.cs`로 DLL ABI, 워커 6개, 두 입력의 좌표 및 이벤트 왕복을 확인했다. 이 환경의 Unity 배치 실행은 Licensing Client 연결 오류 199로 중단되어 Play Mode에서 해상도별 화면과 이름표 정합성 확인이 남았다.

## 이슈 상태와 한계

- 구현 완료, Unity 검증 필요 #2, #4–#8, #10–#18
- 구현 완료, Unity 검증 필요 #9, #20. 자체 제작 스프라이트, 연결된 벽·바닥 렌더링, IMGUI HUD를 사용한다.
- 미구현 또는 미검증 #3, #19. 전용 그래픽 규격 문서와 실제 공동 화면 플레이 검증이 남아 있다.
