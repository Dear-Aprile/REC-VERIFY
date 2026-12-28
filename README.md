<div align="center">

```text
+------------------------------------------------------------------+
|  [REC]  REC-VERIFY                           SHIFT : DAY 01 - 05 |
|                                                                  |
|   CAM-01..07 (12 FPS)   |   SNAPSHOT 512x288   |   URP / DX11    |
+------------------------------------------------------------------+
```

# REC-VERIFY

**Unity 6(URP) 기반 1인칭 바디캠 관측 · 심리 공포 게임**

> *"이상 징후를 3초간 녹화하고, 관리실 단말기에 사실대로 보고하십시오."*

<p>
  <img src="https://img.shields.io/badge/REC-LIVE-DC2626?style=flat-square" alt="REC Status" />
  <img src="https://img.shields.io/badge/Unity%206-6000.0.85f1-0F172A?style=flat-square&logo=unity&logoColor=white" alt="Unity 6" />
  <img src="https://img.shields.io/badge/Pipeline-URP%20%7C%20DX11-1E293B?style=flat-square" alt="URP DX11" />
  <img src="https://img.shields.io/badge/Language-C%23-2563EB?style=flat-square" alt="C#" />
  <img src="https://img.shields.io/badge/Genre-Bodycam%20Horror-7F1D1D?style=flat-square" alt="Genre" />
  <img src="https://img.shields.io/badge/Platform-Windows-334155?style=flat-square" alt="Platform" />
</p>

<p>
  <a href="#overview">프로젝트 소개</a> ·
  <a href="#features">핵심 기능</a> ·
  <a href="#facility">시설 구조</a> ·
  <a href="#controls">조작법</a> ·
  <a href="#architecture">아키텍처</a> ·
  <a href="#engineering">기술적 해결</a>
</p>

</div>

<!--
  스크린샷 / GIF 배치 위치 (준비 후 주석을 해제해 경로만 맞추면 됩니다)
  <p align="center">
    <img src="docs/images/title.png" width="48%" alt="라이브 타이틀 화면" />
    <img src="docs/images/camcorder.png" width="48%" alt="캠코더 녹화 화면" />
  </p>
-->

---

<a id="overview"></a>

## 프로젝트 소개

**REC-VERIFY**는 심야 시설의 관측 담당자가 되어 **5일(DAY 01–05)** 동안 근무하는 1인칭 바디캠 관측 · 심리 공포 게임입니다.  
플레이어는 관리실의 관제 시점과 현장 자유 이동을 오가며 이상 징후를 촬영하고, 증거 사진 대조와 심리 설문을 통해 기록을 남깁니다.

| 항목 | 내용 |
| :--- | :--- |
| **장르** | 1인칭 바디캠 탐색 · 관측 · 심리 공포 |
| **엔진 / 파이프라인** | Unity 6 (`6000.0.85f1`) · URP (`DX11`) · Shader Graph |
| **입력 / UI** | New Input System · TextMeshPro (`Pretendard`) |
| **플레이 구성** | DAY 01–05 · 7개 감시 구역 · 21종 이상현상 · 6종 혼동용 정상 소품 |
| **협업 / 관리 도구** | GitHub Desktop · Notion (설계 문서 및 학습 로그) |

---

<a id="features"></a>

## 핵심 기능

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🎥 바디캠 & 캠코더 기록</h3>
      <ul>
        <li>URP Shader Graph(<code>SG_BodycamGlitch</code>) 기반 글리치 · 스캔라인 · 노이즈 연출</li>
        <li>고출력 플래시 및 보조등 전환으로 은신 · 암전 구간 대응</li>
        <li>우클릭 조준 · 휠 줌 · 3초 녹화 후 <code>512×288</code> 증거 스냅샷 캡처</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>🖥️ 관리실 허브 & 멀티 CCTV</h3>
      <ul>
        <li>착석 상태에서 허브 · 설문 단말기 · CCTV · 뒤돌아보기 · 이동 간 매끄러운 전환</li>
        <li><code>CAM-01 ~ CAM-07</code> 7채널 CCTV 실시간 전환 및 글리치 연출</li>
        <li>자리에서 벗어나도 마지막으로 확인한 채널 화면 유지</li>
      </ul>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🚪 일차별 공간 개방 & 변형</h3>
      <ul>
        <li>일차가 지날수록 봉인된 구역과 잠금 문이 순차적으로 해제</li>
        <li>물건 소실 · 이동 · 변형 · 흔적 · 형체까지 21종 구성으로 반복감 최소화</li>
        <li>혼동용 정상 소품 6종을 배치해 단순 스캔이 아닌 관찰 긴장감 유지</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>🧠 분기형 심리 설문 엔진</h3>
      <ul>
        <li>증거 사진 대조 기반 관측 검증과 일상 · 심리 문항을 혼합 출제</li>
        <li>선택지에 따라 즉시 이어지는 분기형 꼬리질문(<code>SurveyFollowUp</code>) 지원</li>
        <li>과거 응답과 행동을 기록해 후반 질문 문구에 자연스럽게 반영</li>
      </ul>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🔊 3D 공간 음향 & 몰입 UI</h3>
      <ul>
        <li>방향과 거리 감쇠가 반영된 3D 사운드 구조(<code>spatialBlend = 1f</code>)</li>
        <li>실시간 게임 화면 위 라이브 타이틀 & 2단 탭 일시정지(설정 · 조작법)</li>
        <li>음량 · 플래시 · 노이즈 · 감도 · FOV · 카메라 흔들림 실시간 조절</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>⚙️ 빌드 분리형 에디터 도구</h3>
      <ul>
        <li><code>#if UNITY_EDITOR</code> 전용 파이프라인으로 런타임 빌드와 완전 격리</li>
        <li>구조 생성 · 배치 등록 · 데이터 초안 · 읽기 전용 검수 4단계 메뉴 분리</li>
        <li>생성 이후 조명 · 구도 · 문구 · 대사 밸런싱은 Inspector에서 직접 튜닝</li>
      </ul>
    </td>
  </tr>
</table>

---

<a id="facility"></a>

## 시설 구조

관리실을 기점으로 중앙 복도와 북쪽 로비가 이어지는 총 **7개 CCTV 감시 구역** 구조입니다.  
일차 전환 시 열려 있던 문이 모두 닫히며, 봉인 구역은 근무 진행에 따라 순차 개방됩니다.

```mermaid
flowchart TB
    Office["관리실 / 관측실<br/>(DeskHub · Terminal · CCTV)"]
    Corridor["중앙 복도<br/>(CAM-01)"]
    ZoneA["구역 A : 전기실<br/>(CAM-02)"]
    ZoneB["구역 B : 관측 구역<br/>(CAM-03)"]
    Hub["북쪽 로비<br/>(CAM-04)"]
    ZoneC["구역 C : 자료 보관실<br/>(CAM-05)"]
    ZoneD["구역 D : 격리 서버실<br/>(CAM-06)"]
    ZoneE["구역 E : 금지 구역<br/>(CAM-07)"]

    Office --- Corridor
    Corridor --- ZoneA
    Corridor --- ZoneB
    Corridor --- Hub
    Hub --- ZoneC
    Hub --- ZoneD
    Hub --- ZoneE
```

<!--
  CCTV 채널 캡처 배치 위치 (선택 사항)
  <p align="center">
    <img src="docs/images/cctv.png" width="75%" alt="멀티 CCTV 관제 화면" />
  </p>
-->

---

<a id="controls"></a>

## 조작법

| 구분 | 입력 | 기능 |
| :--- | :--- | :--- |
| **현장 이동** | <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> / <kbd>Shift</kbd> / <kbd>Ctrl</kbd> | 이동 / 달리기 / 앉기 |
| **조명** | <kbd>F</kbd> / <kbd>좌클릭</kbd> | 보조등 켜기 · 끄기 / 고출력 플래시 발광 |
| **캠코더** | <kbd>우클릭</kbd> + <kbd>휠</kbd> + <kbd>R</kbd> (3초) | 조준 · 줌 · 이상현상 녹화 및 스냅샷 캡처 |
| **상호작용** | <kbd>E</kbd> / <kbd>Q</kbd> (책상 3m 이내) | 문 열기 · 닫기 / 관리실 의자 착석 |
| **관리실 시점** | <kbd>Q</kbd> · <kbd>1</kbd> · <kbd>2</kbd> · <kbd>3</kbd> · <kbd>4</kbd> | 허브 · 설문 단말기 · CCTV · 뒤돌아보기 · 이동 |
| **채널 / 앨범** | <kbd>마우스 휠</kbd> · <kbd>A</kbd>/<kbd>D</kbd> · <kbd>←</kbd>/<kbd>→</kbd> | CCTV 채널 전환 및 단말기 증거 사진 탐색 |
| **브리핑 / 메뉴** | <kbd>Space</kbd> · <kbd>Enter</kbd> / <kbd>ESC</kbd> | 일차 전환 브리핑 건너뛰기 / 일시정지 및 설정 |

---

<a id="architecture"></a>

## 아키텍처 & 스크립트 구성

<details>
<summary><b>폴더 구조 및 런타임 / Editor 스크립트 역할 보기</b></summary>

```text
Assets/_Project/
├── Art/            # 머티리얼, Pretendard 폰트 등
├── Data/           # ShiftData (DAY 01–05 ScriptableObject)
├── Scenes/         # 02_Facility.unity
└── Scripts/
    ├── Anomaly/    # AnomalyTarget 및 이상현상 연출 컴포넌트
    ├── Audio/      # HorrorAudioManager (BGM / SFX / 3D 공간 음향)
    ├── Core/       # ShiftManager, DayAnswerLog, CCTVChannelSwitcher, GameFlowController
    ├── Data/       # ShiftData, SurveyQuestionData, SurveyFollowUp
    ├── Interaction/# FacilityDoor 및 상호작용 인터페이스
    ├── Player/     # OfficeViewController, CamcorderController 등
    ├── Survey/     # SurveyTerminal
    └── Editor/     # DayContentSetupTool, CCTVSetupTool (빌드 제외)
```

| 계층 | 주요 스크립트 | 역할 |
| :--- | :--- | :--- |
| **시점 · 플레이어** | `OfficeViewController` | 관리실 4시점 · 자유 이동 전환, 착석 시선 회전, 책상 3m 내 `Q` 착석 |
| **촬영 · 캡처** | `CamcorderController` | 조준 · 휠 줌 · 3초 녹화 · `512×288` 스냅샷 캡처 · 근접 보정 판정 |
| **진행 · 데이터** | `ShiftManager` / `ShiftData` | DAY 01–05 브리핑 카드, 문 일괄 닫힘 · 해금, 공유 소품 2패스 동기화 |
| **설문 · 로그** | `SurveyTerminal` / `DayAnswerLog` | 3유형 설문, 분기형 꼬리질문, `{KEY}` 기억 콜백, 행동 추적 |
| **관제 · 환경** | `CCTVChannelSwitcher` / `FacilityDoor` | 7채널 단일 `RenderTexture` 12 FPS 전환, 문 개폐 · 잠금 제어 |
| **오디오 · 흐름** | `HorrorAudioManager` / `GameFlowController` | 3D 공간 음향, 라이브 타이틀, 2단 탭 일시정지, 엔딩 요약 |
| **Editor 도구** | `DayContentSetupTool` / `CCTVSetupTool` | 맵 · 배치 · 데이터 초안 · 읽기 전용 무결성 검수(빌드 미포함) |

</details>

---

<a id="engineering"></a>

## 기술적 고민과 해결

<details open>
<summary><b>1. 근접 녹화 판정 안정화 (<code>CamcorderController</code>)</b></summary>

- **문제**: 벽 · 바닥에 붙은 흔적이나 책상 위 소품에 가까이 다가갈수록 레이캐스트(`distance + 0.2f`)가 목표 지점을 통과해 뒤쪽 벽 · 바닥에 맞으며 *"가려짐"*으로 오판되고, 보이지 않는 상호작용 트리거 박스가 시야를 막는 문제가 있었습니다.
- **해결**:
  1. 1순위 **중앙 레이캐스트(`DetectByCenterRay`)**로 콜라이더가 있는 대상은 근거리에서도 몸통만 조준하면 즉시 인식하도록 처리
  2. 콜라이더가 없는 흔적은 검사 거리를 **`distance - 0.05f`**로 줄이고 **`QueryTriggerInteraction.Ignore`**를 적용
  3. 거리에 비례해 뷰포트 허용 범위를 **`0.22 → 0.42`**로 동적 확장

</details>

<details>
<summary><b>2. 멀티 CCTV 렌더링 최적화 (<code>CCTVChannelSwitcher</code>)</b></summary>

- **설계**: 확장 구역 7대의 카메라를 모두 상시 렌더링하는 대신, **단일 `RenderTexture` 1장을 공유**하고 현재 선택된 채널 **1대만 활성화해 `12 FPS`로 수동 `Render()`**하도록 구성해 렌더링 비용을 줄이면서 실제 보안 모니터 같은 프레임감을 확보했습니다.

</details>

<details>
<summary><b>3. 공유 정상 소품 상태 충돌 방지 (<code>ShiftManager</code>)</b></summary>

- **문제**: 소실형과 이동 · 변형형 이상현상이 동일한 정상 소품 1개를 숨김 대상으로 공유할 때, 단일 순회 루프에서 `SetActive`를 호출하면 순회 순서에 따라 이전 이상현상이 숨긴 소품을 다음 항목이 다시 켜는 덮어쓰기 버그가 발생합니다.
- **해결**: 1패스에서 숨김이 필요한 정상 오브젝트를 **`HashSet<GameObject>`**로 먼저 수집하고, 2패스에서 일괄 적용하도록 분리해 순서 의존성을 제거했습니다.

</details>

<details>
<summary><b>4. 빌드 분리형 Editor 파이프라인 및 무결성 검수</b></summary>

- **구분**: 반복적인 그레이박스 배치 · 참조 연결 · 데이터 초안 생성은 `Assets/_Project/Scripts/Editor/`(`#if UNITY_EDITOR`)로 분리해 실제 빌드에서 제외하고, 조명 · 구도 · 문구 · 대사는 Inspector에서 직접 편집하는 흐름으로 구성했습니다.
- **검증**: `DayContentSetupTool` 내부에 **읽기 전용 Validator**를 분리해 중복 `AnomalyId`, 미등록 문 이름, `ShiftData`의 누락 참조를 빌드 전 콘솔에서 한 번에 점검합니다.

</details>

---

<div align="center">

<sub><b>END OF LOG</b> · REC-VERIFY · Unity 6 (6000.0.85f1)</sub>

</div>
