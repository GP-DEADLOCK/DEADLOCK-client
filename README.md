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

48×36 연구소에는 다섯 방과 중앙 차폐물을 도는 순환 복도가 있다. 바닥의 황색 표시선은 1타일 통로를 표시한다. 모든 미탐색 가구의 금색 반짝임은 가구가 조사 가능하다는 뜻이다. 퓨즈를 발견하면 팀 HUD와 획득 메시지에 표시한다. 5초의 시작 안전시간 이후 좀비가 움직인다. 맵과 가구 유형은 네이티브 스냅샷을 따른다. 41,796바이트 스냅샷을 제공하는 48×36용 DLL을 사용해야 한다. DLL을 교체할 때는 Unity를 먼저 종료한다.

## 아키텍처와 검증

Universal Render Pipeline의 2D Renderer 설정과 공동 화면 씬을 사용한다. Unity 메인 스레드에서 네이티브 스냅샷에 맞춰 금속 바닥과 벽 Tilemap을 갱신하고, 캐릭터와 가구·장비는 독립적인 SpriteRenderer로 표시한다. 이동량과 바라보는 방향, AI 상태, 네이티브 이벤트에서 걷기·발사·피격·기절·문 개방 애니메이션을 구동한다. 장식 레이어는 충돌체를 생성하지 않는다. 물리 키 입력, 해상도에 맞춰 스케일하는 IMGUI HUD 및 사운드도 메인 스레드에서 처리한다. 네이티브 DLL이 게임 규칙을 보유한다. 2개 이동 워커와 4개 A* 워커는 지속 실행되며 Mutex, Binary/Counting Semaphore 및 Atomic을 사용한다. A*는 4방향 이동과 Manhattan 휴리스틱을 사용한다. 실험 방법과 실제 CSV는 서버 저장소에 있다.

카툰 그래픽은 프로젝트용으로 그린 투명 PNG 아틀라스다. 수정하려면 Pillow를 설치하고 `python Tools/make_lab_art.py`를 실행한다. Unity가 `Assets/Resources/LabAtlas.png`를 가져오면 런타임 렌더러와 HUD에서 자동 사용한다.

Unity 설치본의 Roslyn과 엔진 참조 어셈블리로 C# 런타임/에디터 코드를 컴파일했다. .NET 8에서 `Tools/AbiSmoke.cs`를 `Assets/Native.cs`와 함께 실행하여 DLL 구조체 크기, 워커 6개, 두 입력의 좌표 변화, 이벤트와 종료를 확인했다. 실제 Unity Editor 배치 실행은 라이선스 오류 198로 중단됐다. 따라서 Play Mode, Windows Player 빌드, 실물 키보드 동시 입력은 검증이 필요하다.

## 이슈 상태와 한계

- 구현 완료, Unity 검증 필요 #2, #4–#8, #10–#18
- 구현 완료, Unity 검증 필요 #9, #20. 원본 스프라이트, Tilemap 및 스타일을 적용한 IMGUI 화면을 사용한다.
- 미구현 또는 미검증 #3, #19. 전용 그래픽 규격 문서와 실제 공동 화면 플레이 검증이 남아 있다.
