# 카드 서커스 코드 계층

Unity 6000.7.0f1의 3D URP 템플릿을 바탕으로 시작한다. `Assets/0.Scenes/Bootstrap.unity`는 카메라, 조명, 볼륨을 포함하는 시작 씬이다. Windows 플레이어의 기본 창 크기는 1920×1080이다.

## 어셈블리

| 어셈블리 | 코드 위치 | 프로젝트 내부 참조 | 책임 |
| --- | --- | --- | --- |
| `Game.Core` | `Assets/1.Scripts/Core` | 없음 | 주사위·개조·상품 생성 등 순수 C# 규칙 |
| `Game.App` | `Assets/1.Scripts/App` | Core | 런 진행, 구매 명령, 게임의 체력 자원 갱신 |
| `Game.Data` | `Assets/1.Scripts/Data` | Core | Unity 콘텐츠 에셋을 읽고 규칙 입력값으로 변환 |
| `Game.Presentation` | `Assets/1.Scripts/Presentation` | App, Core, Data | Unity 진입점, 화면·입력, 문자열 조회와 아트 연결 |
| `Game.Editor` | `Assets/1.Scripts/Editor` | App, Core, Data | Editor 전용 콘텐츠 편집·검증과 시뮬레이션 실행 |
| `Game.Project.Tests.EditMode` | `Assets/1.Scripts/Tests/EditMode` | 없음 | Editor 전용 프로젝트 설정 검증. Unity Localization과 Test Framework를 참조 |
| `Game.Rules.Tests.EditMode` | `Assets/1.Scripts/Tests/EditMode/Rules` | App, Core, Data | 주사위, 상점, 전투 설정과 시뮬레이션 검증 |

`Game.Core`와 `Game.App`의 asmdef는 Unity 엔진 참조를 차단한다. 프로젝트 설정 검증과 게임 규칙 검증은 각 EditMode 어셈블리에 둔다.

프리팹은 `Assets/2.Prefabs`, 렌더링·문자열 등 프로젝트 콘텐츠는 `Assets/3.Resources`, 외부 에셋은 `Assets/4.ThirdParty`에 둔다. Unity Localization 설정, `en`과 `ko` Locale 및 `UI` 문자열 표는 `Assets/3.Resources/Localization`에 있다. OS 언어로 시작 언어를 고르고 일치하는 Locale이 없으면 영어를 사용한다. Unity Product Name과 두 언어의 `game.title`에 임시 제목 `Cardice Circus`를 둔다. 타이틀 화면을 만들 때는 이 문자열 키로 읽는다.

TMP 기본 글꼴과 전역 한글 폴백은 Noto Sans KR Regular SDF다. Bold에는 Noto Sans KR Bold SDF를 연결한다. TMP 설정은 `Assets/TextMesh Pro/Resources`, SDF 에셋은 `Assets/3.Resources/Fonts`에 있다. [원본 글꼴과 라이선스](../../Assets/4.ThirdParty/Fonts/NotoSansKR/README.md)

## 전투·개조·상점 규칙

- `Game.Core.Dice`가 [DiceDB](../GameContext/DiceDB.md)의 개조 64종을 맡는다. 개조 전 상태로 계산한 변경을 함께 적용하고 면을 오름차순 정렬한다. 면 값은 `BigInteger`다. `Game.Core.Shop`은 고정 순서에 따른 주사위 인덱스로 상품의 대상을 보관하고, 구매 직전 유효성과 잔액을 재확인한다. 미리보기는 난수를 소비하지 않는다. 구매 확정 이후 무작위 개조를 추첨한다. [시뮬레이션 원본 명세](../GameContext/simulation-spec.md)
- 시작 체력, 레버리지 범위·단위, 오버킬, 기본 카드 비용, 보스 강화·재굴림 수치, 적 15행과 일반전 A안은 [CombatBalance.json](../../Assets/3.Resources/Balance/Combat/Resources/CardCircus/CombatBalance.json)에 있다. 보스의 단계 전환은 선택 설정이다. 전환 시 남은 카운트를 새 K 이하로 줄이고 그 카드의 카운트를 차감한다. 카드와 적 데이터에 표시용 `ArtKey`를 둘 수 있다. [2차 수치 표](../GameContext/NUMBERS_DRAFT_1.md)
- `Game.Core.Combat.BattleState`에서 시작 덱과 손패, 체력 비용, 네 주사위 순차 굴림, 기본 카드 피해, 버림·드로우, 패스와 적 공격, 승패·오버킬 보상을 처리한다. 손패 크기와 기본 카드 시작 수는 전투 설정에서 읽는다. 적 인력·카운트·공격 면과 수는 표의 상수를 사용한다. [전투 규칙](../GameContext/GAME_CONTEXT.md#5-전투)
- 상점 가격·확률·방문 구간과 시뮬레이션 기본 설정은 [ShopSimulation.json](../../Assets/3.Resources/Balance/Shop/Resources/CardCircus/ShopSimulation.json)에 있다. 모드 A는 18회 방문의 예산을 독립 지급한다. 모드 B는 순이익과 상점 지출을 체력에 반영하고 단계별 예비 체력을 남긴다. 기본 순이익 프로필은 수치 표 4-2절의 기대값이며, 단계 내 방문 순서는 수치 표의 근사 모델을 따른다. 호출자가 방문별 순이익을 공급할 수도 있다.
- 첫 판매 카드 10종은 [CardSet1.json](../../Assets/3.Resources/Balance/Combat/Resources/CardCircus/CardSet1.json)에서 읽는다. `CardEvaluator`는 주사위 1→4번을 굴리며 예약 보정과 같은 출처의 규칙을 순서대로 적용한다. `after_all`은 출처보다 뒤의 주사위를 뜻한다. 피해 배율은 JSON의 소수 문자열을 유리수로 읽어 합에 한 번 곱한 뒤 내림한다. 조건·연산은 `CardRuleRegistry`에 추가할 수 있다. 시작 덱에는 기본 카드만 들어간다. [카드 첫 세트 명세](../GameContext/CARD_SET_1.md)
- 상점에는 주사위 6칸과 카드 3칸이 있으며 한 번의 리롤로 두 줄을 갱신한다. 카드 칸마다 일반 80·강한 20 가중치로 등급을 뽑고 등급 안에서 균등 추첨한다. 가격은 일반 6, 강한 10이며 상점 설정에 둔다. 기본 카드는 상품 풀에서 제외한다. 시뮬레이션은 별도 카드 난수로 진열·리롤 기록을 남기고 구매 전략은 주사위 개조를 평가한다.

`Game.App.Runs.RunState`는 시작 덱, 체력, 주사위를 보관한다. 카드 구매 결제 후 생존하면 카드를 덱 끝에 추가한다. 다음 전투는 덱 전체를 기존 순서로 드로우 더미에 넣는다. 전투 중 버린 더미를 재사용할 때 셔플한다.

`RunProgression`은 챕터 카드와 노드 공개, 레버리지 선택, 전투·상점·이벤트 및 보상 명령을 관리한다. Presentation은 `RunPhase`를 읽어 전환 가능 여부를 판단하고 Unity 씬 로드를 맡는다. `BattleActionResult.Rerolls`와 `PhaseTransition`은 재굴림 전후 눈·스택과 보스 단계 신호를 전달한다. 이벤트 전투의 승리는 진입 체력을 복원하고 달성한 목표에 따라 보상을 준다. 혁신 데이터가 비어 있으면 선택을 건너뛴다. [노드·보스·이벤트 규칙](../GameContext/BOSS_EVENT_1.md)

T56 체력 결제는 `HealthPaymentPreview`의 결제 후 체력과 사망 판정을 공유한다. 화면은 `RunProgression`의 상점·교환 조회 값을 표시한다. 결제 후 체력이 0 이하이면 그 값을 보존하고 런은 `Dead`로 전환한다. 결제에 이어지는 카드 지급·주사위 개조·상품 재추첨·교환 보상은 생존 시에 적용한다. 상점 밸런스 시뮬레이션은 독립 예산 정책을 사용한다.

T60 카드 이름과 효과는 UI 표의 `card.{id}.name`, `card.{id}.text`를 읽는다. 기본 카드의 강화 문구 `card.basic.text.bonus`에는 런의 기본 카드 강화값을 넣는다. 이벤트 이름은 `event.{id}.name`에서 읽고, 목표·보상·교환·결과 조각의 숫자는 `EventTextSource`가 챕터별 이벤트 설정과 보상 선택지 수로 채운다.

Editor 메뉴 `CardCircus/Simulate Shop Baseline` 또는 배치 모드의 `-executeMethod Game.Editor.BalanceSimulationMenu.RunBaseline`으로 기본 두 모드와 네 가지 구매 전략을 돌릴 수 있다. `BalanceSimulation.Run`은 시드, 구매·리롤 기록, 방문별 지출·체력·주사위 상태와 최종 분포를 반환한다.

Editor 메뉴 `CardCircus/Run Combat Balance Benchmark` 또는 배치 모드의 `-executeMethod Game.Editor.CombatBenchmarkMenu.Run`은 상점 경로별 덱·주사위 스냅샷을 만들고 실제 `BattleState` 전투를 반복 실행한다. 시작 체력·레버리지·적 수치는 전투 설정을 읽는다. [실험 조건과 전체 결과](COMBAT_BALANCE_REPORT.md)

`-executeMethod Game.Editor.BossEventBenchmarkMenu.Run`은 챕터별 보스 시작 체력 풀과 단계 전환, 이벤트 전투에서 실제로 달성한 목표를 집계한다. [보스·이벤트 검증 결과](BOSS_EVENT_BALANCE_REPORT.md)
