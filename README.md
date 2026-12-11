# DEADLOCK

한 화면에서 두 사람이 협력하는 연구소 좀비 탈출 게임이다. 가구를 조사해 퓨즈를 모으고, 두 사람이 발전기에 집결해 퓨즈를 장착한다. 담당자 한 명은 상호작용 키를 눌러 발전기를 가동하고 파트너는 좀비를 상대한다. 출구가 열리면 두 사람이 제한시간 안에 도착해야 한다.

| 기능 | P1 | P2 |
|---|---|---|
| 이동 | WASD | 방향키 |
| 사격 | F | Num1 |
| 상호작용 | E | Num2 |
| 회복 | Q | Num3 |
| 바리케이드 | R | Num4 |

F3으로 맵 버전과 좀비 경로를 표시한다. 색상은 좀비의 현재 추적 대상을 뜻한다.

## Unity 실행

1. Unity Hub에서 Unity 6000.3.29f1 LTS와 Windows Build Support가 설치된 에디터로 이 폴더를 연다.
2. `Assets/Laboratory.unity` 씬을 열고 Play를 누른 후 **Start game**을 선택한다.
3. Windows x64 Player는 **DEADLOCK → Build Windows x64** 메뉴에서 빌드한다. 프로젝트 폴더와 같은 상위 경로의 `player/DEADLOCK.exe`가 출력 대상이다.

Windows x64 DLL은 `Assets/Plugins/x86_64/Deadlock.dll`에 연결되어 있다. 코어 업데이트 시 서버 저장소의 Visual Studio 2022 CMake Release 빌드 결과를 `./Copy-Native.ps1 -DllPath <파일>`로 교체한다.

## 아키텍처와 검증

Universal Render Pipeline의 2D Renderer 설정과 공동 화면 씬을 사용한다. Unity 메인 스레드에서 네이티브 스냅샷에 맞춰 연구소 Tilemap을 생성하고 갱신한다. 물리 키 입력, 게임 스냅샷·이벤트 조회, IMGUI HUD 및 사운드도 메인 스레드에서 처리한다. 네이티브 DLL이 게임 규칙을 보유한다. 2개 이동 워커와 4개 A* 워커는 지속 실행되며 Mutex, Binary/Counting Semaphore 및 Atomic을 사용한다. A*는 4방향 이동과 Manhattan 휴리스틱을 사용한다. 실험 방법과 실제 CSV는 서버 저장소에 있다.

Unity 설치본의 Roslyn과 엔진 참조 어셈블리로 C# 런타임/에디터 코드를 컴파일했다. .NET 8에서 `Tools/AbiSmoke.cs`를 `Assets/Native.cs`와 함께 실행하여 DLL 구조체 크기, 워커 6개, 두 입력의 좌표 변화, 이벤트와 종료를 확인했다. 실제 Unity Editor 배치 실행은 라이선스 오류 198로 중단됐다. 따라서 Play Mode, Windows Player 빌드, 실물 키보드 동시 입력은 검증이 필요하다.

## 이슈 상태와 한계

- 구현 완료, Unity 검증 필요 #2, #4–#8, #10–#18
- 부분 구현 #9, #20. 맵은 런타임 Tilemap, HUD는 IMGUI를 사용하고 그래픽은 임시 도형이다.
- 미구현 또는 미검증 #3, #19. 전용 그래픽 규격 문서와 실제 공동 화면 플레이 검증이 남아 있다.

