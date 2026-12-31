# Dice 290종 초안 가져오기

프로젝트 루트에서 Windows PowerShell 5.1로 실행한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/DiceDrafts/Import.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/DiceDrafts/Import.ps1 -Check
```

첫 명령은 `Document/GameContext/Dice20261224`의 최신 카드 목록·키워드 문서·ID 등록표를 읽어 `Document/GameContext/DiceDrafts.generated.json`을 다시 쓴다. 두 번째 명령은 같은 자료에서 재생성한 내용과 파일을 대조하며 차이나 오류가 있으면 실패한다. 검토 순번의 연속성, 빌드별 장수, 희귀도·주사위 수·사용 비용 분포, 잔향 열, 번호 충돌을 검사한다.

- `reviewNo`는 이 판본의 대조용 순번이다. `proposedId`는 등록표의 구성별 최종 발급 번호 다음부터 순서대로 계산한 후보로, 원본 등록표에 기록하지 않는다. 등록 전 원문 순서가 바뀌면 후보도 바뀔 수 있다.
- `sourceFields`는 각 표의 원래 열과 셀 문구를 보관한다. `cardEffect`, `slotEffect`, `echo`는 열 이름의 차이를 통일하며 해당 열 자체가 없으면 빈 문자열을 쓴다.
- `keywords`는 문구 검색용이다. 카드·슬롯·잔향 효과와 키워드 열의 명시적 용어를 수집하며 잔향 열이 있는 행에는 잔향을 추가한다. 조건으로 참조한 키워드도 포함한다. 실행 시점이나 대상, 수치는 별도로 판정해야 한다.
- `cost`는 절약·과소비 적용 전의 사용 비용이다. 미정인 이름·상점 구매가·정식 ID는 생성하지 않는다. 기본 공·수의 새 번호도 여기서 정하지 않는다.

## 게임 반영

검토 데이터 생성 후 아래 명령으로 시험용 상품 데이터를 갱신한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/DiceDrafts/ExportTrial.ps1
```

- 입력은 검토 데이터와 순번별 임시 이름 290줄(Names.txt)이다. 구매가와 희귀도별·주사위 개수별 가중치는 ExportTrial.ps1에서 설정한다. 카드별 추첨 가중치는 두 값의 곱이며, 현재는 모두 1이다.
- 출력은 Assets/3.Resources/Balance/Combat/Resources/CardCircus/DiceTrial.json이다. 실제 카드 처리는 Core/Combat의 DraftCombat, DiceCurse, DiceLater가 담당한다. 원문을 수정할 때 효과 코드와 테스트도 대조한다.
- Unity 검사 DiceTrialTests와 DraftBattleTests에서 시험 상품 전체의 사용과 비용, 더미 이동, 상태별 사례를 확인한다. 독립 예산 실험은 [개조 실험실](../DiceSimulation/README.md)을 참고한다.

## 첫 카드 측정

Unity 메뉴 CardCircus → Dice 290 → Measure opening plays에서 Logs/Dice290.csv를 다시 만든다. 3세트 × 290종 × 256전이며 시드 20261224부터 같은 순서로 각 조합을 측정한다. 카드 1장과 기본 6장으로 시작해 방어도 없는 연습 상대에게 첫 카드만 낸다. 분산은 표본 내 제곱 평균에서 평균의 제곱을 뺀 값이다. 후속 턴의 상태, 잔향 연계, 개조 이후 성장, 적 행동과 생존은 평가하지 않는다.
