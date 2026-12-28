## 프로젝트 개요
- 프로젝트명: REC-VERIFY (`Assets/_Project/Scenes/02_Facility.unity`)
- 엔진: Unity 6 (`6000.0.85f1`), URP, DX11, New Input System, Shader Graph, TextMeshPro (`Pretendard`)
- 목표: 1인칭 바디캠 탐색 + 관리실 멀티 시점 허브 + 심리 설문 결합형 포트폴리오 빌드 및 지인 플레이테스트

## 주요 런타임 스크립트 구조
- `OfficeViewController`: `FieldRoam` / `DeskHub` / `SurveyMonitor` / `CCTVMonitor` / `LookBehind` 전환, 착석 시선 회전 및 책상 3m 이내 `[Q]` 착석
- `CamcorderController`: 조준·휠 줌·3초 녹화·`512×288` 스냅샷 캡처·근접 보정 판정(`DetectByCenterRay` + 동적 마진)
- `AnomalyTarget`: 이상현상 ID/감지 좌표, `hideWhenActiveObject`(소실/변형 연동), `disappearOnRecord`(형체 촬영 후 소멸)
- `ShiftManager` & `ShiftData`: `Day 1~5` 일차 전환 암전 브리핑(스킵 지원), 전 구역 문 닫기(`CloseDoor`) 및 잠금 해제, 공유 소품 `HashSet` 2패스 동기화, 과거 사진 1장 보관
- `DayAnswerLog`: 개인/일상 답변 딕셔너리 기록, `{KEY}` 플레이스홀더 치환, `[3]` 실제 뒤돌아보기 행동 추적, 엔딩 심리 로그 요약 생성
- `SurveyTerminal`: 관측 검증 / 일상·기억 콜백 / 행동 감지 3유형 + 선택지별 분기 꼬리질문(`SurveyFollowUp`), 마우스 휠 사진 탐색, 3D 등 뒤 사운드 및 손상 사진 연출
- `CCTVChannelSwitcher`: `CAM-01 ~ CAM-07` 단일 `RenderTexture` 공유 및 활성 1대 `12 FPS` 렌더링, 휠/방향키 전환 및 글리치 버스트
- `FacilityDoor`: 문 개폐·잠금 제어(`SetLocked`, `CloseDoor`, `DoorName`)
- `HorrorAudioManager`: 앰비언트/SFX 및 3D 공간 음향(`spatialBlend = 1f`) 재생
- `GameFlowController`: 라이브 타이틀, 2단 탭 일시정지(설정/조작법·블러·감도·FOV·흔들림), 엔딩 요약

## Editor 자동화 도구 분리 (`Assets/_Project/Scripts/Editor/`)
- **도입 목적**: 21종 이상현상, 7개 잠금 문, 5개 `ShiftData` 에셋, 7채널 CCTV 연결 시 수동 Inspector 드래그 앤 드롭에서 발생하는 ID 오타·참조 누락·중복 배치를 줄이기 위해 제작.
- **빌드 분리**: `#if UNITY_EDITOR` 및 `Editor/` 폴더 규약에 따라 실제 실행 빌드에는 포함되지 않음.
- **도구 구성**:
  1. `DayContentSetupTool.cs`: `[구조] 확장 맵 생성` / `[배치] 이상현상 21종·디코이 6종·형체 통일 등록` / `[데이터] Shift_01~05 초안 생성(덮어쓰기 경고창)` / `[검수] 읽기 전용 무결성 체크(Validator)` 4분할 메뉴
  2. `CCTVSetupTool.cs`: 기존 `RenderTexture`를 재사용해 `CAM-02~07` 카메라 및 오버레이 UI 자동 배치
- **협업 및 직접 기여 구분**: 반복적인 그레이박스 뼈대·초기 참조 연결·Validator 초안은 AI 협업으로 빠르게 구축했고, 생성 이후의 구역 조명 톤, 카메라 구도, 현장 표지판/벽면 문구 수정, 심리 설문·꼬리질문 연출(`LookBehindCheck` 안내 문구 제거 등), 플레이테스트 밸런싱은 직접 에디터와 Inspector에서 튜닝함.

## 주요 트러블슈팅 기록
- `FacilityDoor.cs` 내 `SetLocked` 중복 정의로 발생한 `CS0111` 컴파일 에러 해소
- `LiberationSans SDF` 한글 누락(`□□` 출력) → 씬 전체 `TextMeshProUGUI`에 `Pretendard` 일괄 적용
- `OfficeViewController.Update()`에서 `FieldRoam` 조기 `return`으로 `[Q]` 착석 분기에 도달하지 못하던 순서 오류 및 함수명(`SwitchToView`) 수정
- `CamcorderController`의 `distance + 0.2f` 레이캐스트 초과 검사로 벽/바닥/책상 흔적이 뒤쪽 오브젝트에 가려지던 문제 → `distance - 0.05f` 및 `QueryTriggerInteraction.Ignore` 적용

## 빌드 전 남은 점검 항목
- `AudioManager` 12개 사운드 클립 슬롯 할당 및 3D 노크/발소리 볼륨 밸런싱
- `FlashRevealAnomaly.cs`에서 자식 렌더러(`GetComponentsInChildren<Renderer>(true)`) 숨김 동작 확인
- Windows 테스트 빌드 후 마우스 감도·FOV·음량 기본값 및 CCTV 구도 최종 확인
```[cite: 7, 9, 10, 11]

---

## 3. Notion 기술 공부 노트 요약

Notion study 페이지에 표 그대로 옮겨 두시면 개발 회고 때 보기 좋습니다.

| 개념 | 핵심 원리 | 적용 위치 |
| :--- | :--- | :--- |
| **`HashSet` 2패스 상태 동기화** | 같은 정상 오브젝트를 여러 이상현상이 공유할 때, 먼저 "숨길 대상 집합"을 완성한 뒤 일괄 `SetActive`하면 순서 의존 버그가 사라진다. | `ShiftManager.LoadShift()` |
| **다중 조건 피사체 인식** | 물리 콜라이더가 있는 물체는 중앙 레이캐스트로 즉시 잡고, 콜라이더가 없는 벽면/바닥 흔적은 `distance - 0.05f` + 트리거 무시 + 근접 동적 마진으로 보완한다. | `CamcorderController` |
| **단일 `RenderTexture` 멀티 카메라** | 모든 CCTV 카메라를 켜지 않고 공유 RT 1장에 활성 카메라 1대만 `12 FPS` 수동 `Render()`하면 렌더링 비용을 크게 줄일 수 있다. | `CCTVChannelSwitcher` |
| **재귀적 데이터 분기 & 문자열 치환** | `Dictionary`에 저장한 응답을 `string.Replace("{" + key + "}", value)`로 후속 문항에 삽입하고, `SurveyFollowUp` 슬롯이 존재하면 다음 문항 대신 추가 질문을 띄운다. | `DayAnswerLog`, `SurveyTerminal` |
| **런타임 / Editor 파이프라인 분리** | 반복 배치·검수 스크립트는 `Editor/` 폴더(`#if UNITY_EDITOR`)로 격리해 빌드 용량과 의존성을 지키고, 읽기 전용 Validator로 참조 무결성을 보증한다. | `DayContentSetupTool`, `CCTVSetupTool` |

---

## 4. 친구들 플레이테스트 설문지 초안 (구글 폼 복붙용)

플레이 직후 기억이 생생할 때 3~5분 안에 응답할 수 있는 10문항 구성입니다.

**제목:** `REC-VERIFY` 플레이테스트 피드백  
**설명:** 끝까지 플레이해 주셔서 감사합니다! 느낀 점을 솔직하게 남겨주시면 완성도 개선과 밸런싱에 바로 반영하겠습니다.

1. **응답자 별명 (선택 · 단답형)**
2. **어디까지 플레이하셨나요? (객관식)**
   * DAY 01 / DAY 02 / DAY 03 / DAY 04 / DAY 05 완주 / 중간에 버그·이유로 중단
3. **전체적인 공포감과 분위기는 어땠나요? (1~5점 선형 배율)**
   * 1: 전혀 안 무서움 — 5: 꽤 긴장되고 소름 돋았음
4. **가장 인상적이었거나 소름 돋았던 순간은 언제였나요? (장문형)**
   * (예: 특정 구역, 이상현상, 벽면 표기, 등 뒤 소리, 설문 질문/꼬리질문 등)
5. **일상적인 질문과 선택지별 꼬리질문이 흐름상 자연스러웠나요? (객관식)**
   * 매우 자연스럽고 몰입됐다 / 괜찮은 편이다 / 너무 길거나 지루했다 / 뜬금없었다
6. **이상현상 촬영(`우클릭 + R 3초`)과 근접 인식은 편했나요? (1~5점 선형 배율)**
   * 1: 너무 안 잡혀서 불편함 — 5: 아주 잘 잡힘
7. **일차별 이상현상 수와 헷갈리는 소품(함정)의 난이도는 어땠나요? (객관식)**
   * 너무 쉽다 / 적당히 헷갈리고 재밌다 / 너무 어렵거나 찾기 힘들다
8. **불편했던 조작이나 헤맨 구간이 있었나요? (체크박스 · 복수 선택)**
   * 관리실 착석 및 시점 전환 (`Q / 1~4`) / 멀티 CCTV 채널 전환 (`휠 / A·D`) / 잠긴 문 · 길 찾기 / 단말기 증거 사진 확인 / 화면 어두움 · 노이즈 과함 / 특별한 불편 없음
9. **문항 수나 전체 플레이타임(DAY 1~5)은 어땠나요? (객관식)**
   * 더 길어도 좋겠다 / 딱 적당하다 / 조금 길어서 후반이 지루했다
10. **버그(화면 겹침, 안 찍히는 대상, 문 오작동, 글자 깨짐 등)나 개선 아이디어를 자유롭게 적어주세요! (장문형)**

---

## 5. GitHub Desktop 마무리 커밋 메시지

Unity에서 `Ctrl + S` 저장 후 `GitHub Desktop`에 올려두실 때 그대로 쓰시면 됩니다.

* **Summary:** `feat: Day 1~5 확장 맵, 21종 이상현상(형체 통일·디코이), 멀티 CCTV 및 꼬리질문 심리 설문 완성`
* **Description:**
  ```text
  - 북쪽 확장 맵(Hub_North, 구역 C~E) 및 일차별 잠금 문 4개/현장 표지판 추가
  - Day 전환 시 전 구역 문 자동 닫힘 및 공유 정상 소품 HashSet 2패스 동기화 적용
  - 이상현상 21종(소실·이동·변형·흔적·형체) + 혼동용 정상 디코이 6종 배치
  - 형체 6종 무광 칠흑 실루엣 통일 및 촬영 완료 시 즉시 소멸(disappearOnRecord) 구현
  - CamcorderController 근접 녹화 판정 안정화(중앙 레이캐스트·동적 마진·트리거 무시)
  - CCTVChannelSwitcher(CAM-01~07 단일 RT 공유, 12 FPS, 휠/방향키 전환) 구현
  - SurveyTerminal 분기형 꼬리질문(SurveyFollowUp), 기억 콜백, 휠 사진 탐색 추가
  - Editor 자동화 도구를 구조/배치/초안 데이터/읽기 전용 검수기 4분할로 분리
