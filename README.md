# OutPost

> 자원을 모으고, 보관하고, 제작하며 살아남는 Unity 서바이벌·크래프팅 게임 (대학교 졸업작품, 2026.12 개발 완료)

![Unity](https://img.shields.io/badge/Unity-6000.3.10f1-black)
![C#](https://img.shields.io/badge/C%23-239120)
![Status](https://img.shields.io/badge/status-completed-brightgreen)

---

## 게임 소개

플레이어는 안전구역에서 출발해 시드로 만들어지는 끝없는 맵을 탐험하며 자원을 모으고 생존합니다. 안전구역에서 멀어질수록 흙 → 돌·구리 → 은·금 구역으로 바뀌며 난이도가 올라가고, 맵 곳곳에서 만나는 NPC가 플레이어의 진행 상황을 보고 조언·퀘스트·물물교환·전투 지원을 해 줍니다.

## 개발 정보

| 항목 | 내용 |
|---|---|
| 기간 | 2026.03 ~ 2026.12 (개발 완료) |
| 팀 | 3인 |
| 엔진 | Unity 6 (6000.3.10f1) |
| 언어 | C# |
| 출시 | 출시 계획 없음 (졸업작품) |
| 그 외 | Python (scikit-learn · PyTorch → ONNX), Unity Inference Engine (로컬 추론) |

## 담당 파트 — 김경민

시드 기반 맵 생성과 청크 스트리밍, NPC 3종(조언·퀘스트 / 상점 / 전투 동료)과 NPC 난관 진단 팁, 상자 시스템을 맡았습니다.

### 1. MVP 구조로 나눈 맵 생성·청크

생성 규칙과 좌표 계산을 오브젝트 생성·플레이어 추적과 분리했습니다.

| 역할 | 클래스 | 하는 일 |
|---|---|---|
| Model | `SeedMapModel`, `ChunkModel` | 청크별 시드 계산, 거리별 구역·벽 종류, 공터 규칙, 월드·청크·칸 좌표 변환 |
| View | `SeedMapView`, `ChunkView` | 바닥·벽·나무 오브젝트 생성과 반납 (`GameObjectPool`) |
| Presenter | `SeedMapPresenter`, `ChunkPresenter` | 플레이어 위치로 필요한 청크를 판단하고, 생성·제거를 프레임에 나눠 진행 |

### 2. 시드 맵과 청크 스트리밍

- 월드 시드 하나와 청크 좌표를 해시해 청크마다 고유 시드(`GetChunkSeed`)를 만들어, 같은 시드면 언제 다시 불러와도 같은 지형이 생성
- 새로하기는 이전과 다른 랜덤 시드를 만들고, 이어하기는 저장된 시드를 그대로 사용 (`GlobalSeedManager`)
- 안전구역(16칸) 바깥을 시작점 기준 사각 거리 링으로 나눠 흙 → 돌·구리 → 은·금 구역으로 난이도가 오르도록 구성, 구역 범위는 모두 인스펙터 값
- 청크마다 확률로 나무 공터를 만들고, 플레이어 주변 `viewDistance` 청크만 유지
- 부순 벽·나무는 청크가 아닌 **월드 타일 좌표**로 저장해, 청크가 사라졌다 다시 생겨도 같은 칸으로 복구 (`ChunkModificationSaveManager`, 이전 저장 형식과도 호환)

### 3. 진행도를 보고 팁을 고르는 조언·퀘스트 NPC

```csharp
// Assets/Script/NpcTip/Ml/MLDiagnoser.cs (요약)
public DifficultyDiagnosis Diagnose(PlayLogEntry snapshot)
{
    // 1) 모델이 준비 안 됐으면                   → 규칙 기반 진단기(RuleBasedDiagnoser)
    // 2) ONNX 모델로 난관 유형별 확률 계산 (로컬 추론, 네트워크 호출 없음)
    // 3) 가장 높은 확률이 기준 확신도 미만이면    → 규칙 기반 진단기
    // 4) 추론 중 오류가 나도                     → 규칙 기반 진단기
    return new DifficultyDiagnosis(type, confidence);
}
```

플레이 기록(도구 등급, 사망·처치 횟수, 퀘스트 진행, 머문 구역과 시간)으로 플레이어가 장비 부족 / 전투 고전 / 길 잃음 / 자원 부족 중 어디에 막혔는지 진단하고, 그에 맞는 대사를 선택지형 대화로 보여 줍니다. ML 모델이 어떤 이유로든 답을 못 내면 항상 규칙 기반 결과로 돌아가도록 만들었습니다.

- **규칙 기반 판단:** `RuleBasedDiagnoser`가 기준값(`DifficultyRuleConfig`)으로 판단하고, 여러 규칙이 겹치면 전투 고전 > 장비 부족 > 길 잃음 > 자원 부족 순으로 우선
- **점수 계산:** 기준값을 얼마나 넘었는지로 확신도를 계산하고, 조언 팁은 조건을 모두 만족한 후보 중 우선순위(priority)가 가장 높은 것을 선택 (`AdviceTipSelector`)
- **FSM:** 대화 흐름을 Idle → ShowingLine → WaitingChoice → Ended 상태로 관리 (`NPCDialogueStateManager`)
- **ML 진단기:** Python에서 결정트리·MLP를 학습해 ONNX로 내보내고 Unity에서 로컬 추론 (`MLDiagnoser`), 현재 모델은 가짜(synthetic) 데이터로 학습
- 계속 죽는 플레이어에게는 숨겨진 전투 NPC의 위치를 "안전구역에서 북동쪽 꽤 먼 곳"처럼 방향과 거리 단계로만 알려 줌 (`CombatNpcHintBuilder`)
- 퀘스트는 `NPCData.questChain` 순서대로 하나의 NPC가 이어서 지급

### 4. 상점·전투 동료 NPC와 상자

안전구역 밖에 숨겨 둔 상점·전투 NPC를 탐색으로 발견하면 각자의 역할이 열립니다.

| NPC·시스템 | 하는 일 |
|---|---|
| 상점 NPC | 골드 대신 몬스터가 떨어뜨린 재료로 물물교환, 재료 보유량·지급 한도·최대 교환 횟수 중 가장 작은 값만큼 교환 (`ShopTradeRules`) |
| 전투 동료 NPC | 플레이어를 따라다니며 몬스터를 추적·공격, Idle / Follow / Chase / Attack 상태를 순수 함수 `CompanionDecision` 한 곳에서 결정 |
| 상자 | 슬롯 저장·정리·종류별 정렬, 설치한 상자는 칸 좌표로 저장 ID를 정해 상자마다 내용물을 따로 저장, 부수면 내용물을 바닥에 떨어뜨림 |

- 동료는 따라가기 시작 거리와 멈춤 거리를 따로 둬서, 경계에서 Idle↔Follow가 매 프레임 바뀌며 떨리지 않게 했습니다
- 상자 내용은 바뀔 때마다 임시 파일을 거쳐 즉시 저장해, 게임을 비정상 종료해도 마지막 상태가 남습니다 (`ChestSaveManager`)

### 5. 해결한 문제 — 청크 경계를 넘을 때마다 생기던 버벅임

플레이어가 청크 경계를 넘을 때마다 화면이 잠깐씩 멈췄습니다.

- **원인 구분:** 지형 계산 자체가 느린 것인지, 한 프레임에 오브젝트 생성·삭제가 몰리는 것인지부터 나눠 확인했습니다. 새 청크의 수백 칸을 한 번에 `Instantiate`하고 벗어난 청크를 한 번에 `Destroy`하는 것이 원인이었습니다.
- **해결:** 필요한 청크를 대기열에 넣고, 코루틴이 프레임당 시간 예산(`frameTimeBudgetMs`, 기본 2ms)만큼만 생성·제거하도록 나눴습니다. 플레이어가 서 있는 청크는 우선 처리하고, 오브젝트는 파괴 대신 `GameObjectPool`에 반납해 재사용합니다.
- **배운 점:** 한 번에 처리할 양보다, 한 프레임에 쓸 수 있는 시간을 기준으로 작업을 설계해야 합니다.

### 6. Python으로 학습하는 난관 진단 모델

플레이 로그 수집부터 모델 학습, Unity 적용까지 이어지는 파이프라인을 만들었습니다.

| 단계 | 하는 일 |
|---|---|
| 플레이 로그 (`PlayLogManager`) | 30초마다와 사망·퀘스트 완료·강화 시점에 진행 상황을 CSV로 기록 |
| 모델 학습 (`ml/`) | 규칙 기반 / 결정트리 / MLP 세 모델을 학습·비교하고 MLP를 ONNX로 내보냄 |
| Unity 추론 (`MLDiagnoser`) | ONNX 모델 + 전처리 정보(`preprocessing.json`)로 게임 안에서 로컬 추론 |
| 평가 (`TipFollowUpManager`) | 팁을 준 뒤 실제로 난관이 풀렸는지(장비 상승, 사망 감소 등) 추적해 기록 |

- Python과 Unity가 같은 입력에 같은 확률을 내는지 일치성 테스트(`MLDiagnoserParityTests`, 오차 0.02 이내)로 확인
- 피처 순서와 정규화 값을 JSON에서 읽어, 재학습으로 피처 순서·개수가 바뀌어도 C# 코드를 고치지 않아도 됩니다
- Compare 모드에서 규칙 기반과 ML 진단 결과를 함께 기록해 두 방식을 비교
- 팁 선택·물물교환 계산은 UI와 분리된 순수 함수라 EditMode 테스트로 검증 (`AdviceTipSelectorTests`, `ShopTradeRulesTests`)

코드: `Assets/Script/NpcTip/`, `Assets/Script/PlayLog/`, `ml/`

## 팀원 담당 파트

| 이름 | 담당 |
|---|---|
| 김경민 ([@kyungmin2322](https://github.com/kyungmin2322)) | 시드 맵·청크 스트리밍 · NPC 3종(조언·퀘스트 / 상점 / 전투 동료) · NPC 난관 진단 팁과 플레이 로그 · 상자 |
| 이건호 ([@Lee-GunHo](https://github.com/Lee-GunHo)) | 게임 기획 · 인벤토리 · 핫바 · 제작 시스템과 UI · Blender 3D 에셋 |
| 박민상 ([@minsang1119](https://github.com/minsang1119) | 몬스터 AI·웨이브 · 보스 · 플레이어 상태·스탯 · 넥서스 파괴 |

## 폴더 구조 (담당 부분)

```
Assets/Script/
├── map/
│   ├── Chunk/       ChunkModel, ChunkPresenter, ChunkView, GameObjectPool, GlobalSeedManager
│   └── SeedMap/     SeedMapModel, SeedMapPresenter, SeedMapView
├── npc/             NPCData, NPCModel, NPCPresenter, NPCInteractionUI
│   └── Shop/        ShopUI, ShopTradeRules, ShopItemData
├── NpcTip/          RuleBasedDiagnoser, NPCTipDialoguePresenter, 대화 FSM
│   ├── Advice/      AdviceTipSelector, CombatNpcHintBuilder
│   ├── Ml/          MLDiagnoser, DifficultyFeatureBuilder
│   └── FollowUp/    TipFollowUpManager, DifficultyResolutionChecker
├── companion/       CompanionDecision, CompanionPresenter, 동료 FSM
├── PlayLog/         PlayLogManager, PlayLogWriter
├── Progress/        ProgressTracker, ProgressSnapshot
└── gathering/Chest/ ChestModel, ChestPresenter, BreakableChest
ml/                  학습 파이프라인 (Python)
```

## 실행 방법

1. Unity Hub에서 **Unity 6000.3.10f1**로 프로젝트를 엽니다
2. Package Manager에서 `com.unity.ai.inference`(Inference Engine)가 설치되어 있는지 확인합니다
3. `Assets/Scenes/MainScene.unity`를 열고 Play 합니다 (메인 → `GameScene`)

## 이후 남은 과제

- 팀원 자체 테스트 로그로 진단 모델 재학습 (현재는 가짜 데이터로 학습한 모델)
- 규칙 기반과 ML 진단 결과 비교 정리
- 난관 유형별 조언 대사 보강
- 전투 동료 상태와 상점 교환 목록 확장
