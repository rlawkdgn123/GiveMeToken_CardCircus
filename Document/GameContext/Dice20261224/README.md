# Dice 인수인계

## 먼저 볼 파일

| 작업 | 기준 문서 |
|---|---|
| 전투·칩·손패·주사위 슬롯 | [전투·카드 명세](docs/combat-card-spec.md) |
| 상태 효과와 발동 순서 | [전투 키워드 명세](docs/combat-keywords.md) |
| 개조 규칙·상점·실험 설정 | [시뮬레이션 명세](docs/simulation-spec.md) |
| 개조 상품 01~64 | [상품 명세](docs/products.md), [상품 데이터](data/products.json) |
| 최신 카드 효과·희귀도·기본 사용 비용 | [290장 카드 목록](docs/card-build-drafts.md) |
| 카드 설계와 비용 검토 | [제작 가이드](docs/card-production-guide.md), [성장 참고값](docs/card-design-baseline.md), [290장 검토 보고서](docs/card-balance-290.md) |
| 카드 등록 | [카드 ID 명세](docs/card-id-spec.md), [ID 등록표](data/card-id-registry.json), [카드 초안 양식](docs/card-draft-template.md) |

## 카드 등록 인계

- 활성 카드 0종이다. 290장은 설계 초안이며 효과·희귀도·1차 사용 비용이 기입돼 있다. 구매 가격과 정식 ID는 미정이다. 설정 및 비용은 문서의 확정 여부 표시를 따른다.
- 검토 순번은 목록 대조용이다. 등록 시 ID 명세의 5자리 형식과 등록표의 발급 기록을 따른다. 폐기된 번호는 재사용하지 않으며 등록 후 비용이나 효과를 바꿔도 ID는 유지한다.
- 효과와 희귀도는 최신 290장 목록을 기준으로 한다. 검토 보고서는 조정 전 비교도 포함한다. 미정인 효과 판정은 검토 후 등록한다.
- 기존 103종은 폐기됐다. 원본 프로젝트의 `data/archive/2026-12-18/`과 `docs/sources/`의 예전 카드 목록은 이력이다.

이 폴더는 문서와 등록 자료 사본이다. 실행 코드와 과거 실험 결과는 원본 프로젝트에서 확인한다.
