# 카드 서커스 코드 계층

Unity 6000.7.0f1의 3D URP 템플릿을 바탕으로 시작한다. `Assets/0.Scenes/Bootstrap.unity`는 카메라, 조명, 볼륨을 포함하는 시작 씬이다. Windows 플레이어의 기본 창 크기는 1920×1080이다.

## 어셈블리

| 어셈블리 | 코드 위치 | 프로젝트 내부 참조 | 책임 |
| --- | --- | --- | --- |
| `Game.Core` | `Assets/1.Scripts/Core` | 없음 | 주사위·개조·상품 생성 등 순수 C# 규칙 |
| `Game.App` | `Assets/1.Scripts/App` | Core | 런 진행, 구매 명령, 게임의 체력 자원 갱신 |
| `Game.Data` | `Assets/1.Scripts/Data` | Core | Unity 콘텐츠 에셋을 읽고 규칙 입력값으로 변환 |
| `Game.Presentation` | `Assets/1.Scripts/Presentation` | App, Core, Data | Unity 진입점, 화면·입력, 문자열 조회와 아트 연결 |
| `Game.Editor` | `Assets/1.Scripts/Editor` | Core, Data | Editor 전용 콘텐츠 편집·검증 도구 |
| `Game.Project.Tests.EditMode` | `Assets/1.Scripts/Tests/EditMode` | 없음 | Editor 전용 프로젝트 설정 검증. Unity Localization과 Test Framework를 참조 |

`Game.Core`와 `Game.App`의 asmdef는 Unity 엔진 참조를 차단한다. 프로젝트 뼈대에는 각 계층의 asmdef와 프로젝트 검증 테스트가 들어 있다. Core 규칙이 추가될 때 엔진 비의존 규칙 테스트를 분리한다.

프리팹은 `Assets/2.Prefabs`, 렌더링·문자열 등 프로젝트 콘텐츠는 `Assets/3.Resources`, 외부 에셋은 `Assets/4.ThirdParty`에 둔다. Unity Localization 설정, `en`과 `ko` Locale 및 `UI` 문자열 표는 `Assets/3.Resources/Localization`에 있다. OS 언어로 시작 언어를 고르고 일치하는 Locale이 없으면 영어를 사용한다. Unity Product Name과 두 언어의 `game.title`에 임시 제목 `Cardice Circus`를 둔다. 타이틀 화면을 만들 때는 이 문자열 키로 읽는다.

TMP 기본 글꼴과 전역 한글 폴백은 Noto Sans KR Regular SDF다. Bold에는 Noto Sans KR Bold SDF를 연결한다. TMP 설정은 `Assets/TextMesh Pro/Resources`, SDF 에셋은 `Assets/3.Resources/Fonts`에 있다. [원본 글꼴과 라이선스](../../Assets/4.ThirdParty/Fonts/NotoSansKR/README.md)

## 규칙 구현 시 적용할 경계

- Core가 [DiceDB](../GameContext/DiceDB.md)의 개조와 [시뮬레이션 명세](../GameContext/simulation-spec.md)의 상품 생성 규칙을 맡는다. 개조 전 상태를 기준으로 계산하고 변경을 함께 적용한 뒤 면을 정렬한다. 고정 대상은 주사위 ID로 보관하고 구매 직전에 유효성을 다시 확인한다. 무작위 효과는 구매 확정 이후에 추첨하며, 시드와 규칙·설정 버전, 명령 순서로 실행을 재현할 수 있게 한다.
- 실제 게임의 App은 노드 일반·엘리트 전투 뒤 상점에 진입하며 한 판에 18회 상점을 연다. 실제 게임의 자원은 체력이다. 현재 시뮬레이션의 15회 방문과 독립 예산은 시뮬레이션 실행기가 공급한다. 18회 일정의 가격대 구간과 실제 경제 수치는 기획 협의 대상이다. [결정 로그](../GameContext/DESIGN_DECISIONS.md)
- 카드 효과는 규칙 코어에 조건·결과 조합과 전용 효과를 추가할 수 있도록 설계한다. 적의 단계별 실제 스탯과 조정 가능한 오버킬 보상값은 Data로 공급한다. 구현은 기획 수치 표와 협의 이후에 진행한다. [게임 기획서](../GameContext/GAME_CONTEXT.md)
