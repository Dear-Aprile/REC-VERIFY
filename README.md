# 📹 REC: VERIFY

> **Unity 6 (URP) 기반 1인칭 3D 바디캠 관측 & 설문 심리 공포 게임**  
> AI와의 협업을 통해 게임 시스템을 설계·구현하고, 그 과정의 모든 코드와 엔진 원리를 직접 분석하며 학습하는 포트폴리오 프로젝트입니다.

![Status](https://img.shields.io/badge/Status-In%20Development-yellow)
![Engine](https://img.shields.io/badge/Engine-Unity%206%20(URP)-black?logo=unity)
![Language](https://img.shields.io/badge/Language-C%23-239120?logo=csharp)

---

## 🤖 개발 방식 및 프로젝트 목적 (AI-Assisted Study Project)

이 프로젝트는 **AI를 개발 파트너이자 멘토로 활용하여 게임을 제작하고, 그 결과물을 바탕으로 Unity 6와 C# 프로그래밍을 깊이 있게 공부**하기 위해 시작했습니다.

단순히 AI가 생성한 코드를 복사·붙여넣기하는 방식을 지양하고, 다음의 **4단계 학습 루프**를 원칙으로 개발합니다.

1. **기획 및 설계 논의:** 게임 메커니즘, 상태 구조(FSM), 데이터 흐름을 AI와 함께 설계
2. **단계별 구현 및 테스트:** Greybox(ProBuilder) 환경에서 기능 단위로 직접 조립하고 검증
3. **코드 및 원리 해부:** 작성된 C# 문법, Unity 컴포넌트, URP 렌더링 원리를 이해할 때까지 분석
4. **지식 문서화 (Notion):** 이해한 개념과 트러블슈팅 과정을 Notion 공부 노트에 정리해 복습

---

## 🎮 게임 개요

폐쇄를 앞둔 지하 시설의 야간 단독 점검원이 되어, **바디캠과 캠코더로 이상 현상을 촬영하고 관측실 단말기에 설문 보고서를 작성**하는 1인칭 심리 공포 게임입니다.

* **핵심 루프:** 지령 확인 → 바디캠/캠코더 현장 촬영(줌·녹화·플래시) → 관측실 복귀 및 설문 보고 → 판정 및 시설 환경 변이
* **구성:** 15~25분 분량의 5개 교대(`Shift 01 ~ 05`) 완결 구조 및 2종 엔딩 분기
* **시각 연출 포인트:** 바디캠 광각 왜곡, URP 풀스크린 글리치/노이즈, 고출력 플래시 섬광 및 잔상, 실시간 저프레임 CCTV 피드

---

## 🛠️ 기술 스택 및 핵심 구현 목표

| 분류 | 사용 기술 및 구현 내용 |
| :--- | :--- |
| **Engine & Pipeline** | Unity 6, Universal Render Pipeline (URP 3D) |
| **VFX & Shader** | URP Full-Screen Shader Graph (노이즈/글리치), URP Volume API 동적 제어 (플래시 과노출·색수차·블룸) |
| **Camera & Rendering** | `RenderTexture` 기반 현장 스냅샷 캡처 및 12fps CCTV 최적화, `Viewport + Raycast` 피사체 녹화 판정 |
| **Architecture** | `GameStateManager` (FSM), `IInteractable` 인터페이스, `ScriptableObject` 기반 Shift·현상·설문 데이터 분리 |
| **System & UX** | Unity `Input System (InputAction)`, JSON 자동 저장/이어하기, `AudioMixer` 볼륨 제어, **섬광/점멸 완화 접근성 옵션** |
| **Level & Docs** | ProBuilder (Greybox 선검증 후 무료 에셋 적용), Notion (GDD & 공부 노트), GitHub Desktop |

---

## 📂 프로젝트 구조

직접 작성한 리소스와 외부 에셋을 분리하기 위해 `Assets/_Project/` 하위에서 모든 작업을 관리합니다.

```text
REC-VERIFY/
├── Assets/
│   ├── _Project/          # 직접 제작한 스크립트, 셰이더, 씬, 프리팹, 데이터
│   │   ├── Art/
│   │   ├── Audio/
│   │   ├── Data/          # ScriptableObject (Shifts, Anomalies, Questions)
│   │   ├── Prefabs/
│   │   ├── Scenes/        # 01_Title, 02_Facility, 03_Ending
│   │   ├── Scripts/       # Core, Player, Interaction, Anomaly, Survey, VFX, UI
│   │   ├── Settings/      # URP Assets, InputActions
│   │   └── Shaders/       # Full-Screen Glitch/Noise Shader Graph
│   └── ThirdParty/        # 무료 에셋 전용 (직접 수정 금지)
├── Docs/                  # 포트폴리오용 스크린샷, GIF, 구조도
├── DEV_CONTEXT.md         # 개발 규칙 및 현재 진행 컨텍스트
└── README.md
```

---

## 📝 기획서 및 공부 노트 (Notion)

개발 과정에서 정리한 기획 문서와 코드 공부 기록은 아래 Notion 페이지에서 확인할 수 있습니다.

* 📘 **Master GDD (게임 기획서):** `[Notion 링크 추후 추가]`
* 📖 **Unity 6 Study Notes (코드 & 엔진 원리 정리):** `[Notion 링크 추후 추가]`
* 🔧 **Troubleshooting Log (에러 해결 기록):** `[Notion 링크 추후 추가]`

---

## 🗺️ 개발 로드맵

- [x] **Phase 0. 기획 및 환경 세팅:** GDD 초안 작성, GitHub 레포지토리 및 Unity 6 (URP) 초기 세팅
- [ ] **Phase 1. 기반 시스템 & Greybox:** ProBuilder 시설 맵 제작, 1인칭 이동, `IInteractable` 상호작용
- [ ] **Phase 2. 바디캠 & VFX:** 바디캠 HUD, URP Volume 제어, 풀스크린 노이즈 셰이더, 플래시 섬광
- [ ] **Phase 3. 캠코더 메커니즘:** 뷰파인더 줌, 피사체 인식 녹화, `Texture2D` 스냅샷 캡처, 실시간 CCTV
- [ ] **Phase 4. 설문 & 게임 루프:** 단말기 UI, `ScriptableObject` 질문 분기, 진실/거짓 판정, Shift 01~05
- [ ] **Phase 5. 완성 및 폴리싱:** 타이틀/일시정지/설정(섬광 완화 옵션)/저장 시스템, 무료 에셋 교체, 3D 사운드

---

## ⌨️ 조작법 (예정)

| 키 | 동작 |
| :--- | :--- |
| `W A S D` / `Left Shift` / `Left Ctrl` | 이동 / 빠른 걸음 / 앉기 |
| `Mouse` | 시점 회전 |
| `E` | 상호작용 (철문, 잠금 레버, 설문 단말기) |
| `F` | 바디캠 보조등 ON/OFF |
| `우클릭` + `마우스 휠` | 캠코더 뷰파인더 전환 및 줌 조절 |
| `좌클릭` (뷰파인더 중) | 고출력 플래시 발사 |
| `R` (뷰파인더 중) | 이상 현상 녹화 (스냅샷 캡처) |
| `ESC` | 일시정지 및 설정 메뉴 |

---

## 📜 라이선스 및 에셋 안내

* `Assets/_Project/Scripts` 내의 코드는 학습 및 포트폴리오 목적으로 작성되었습니다.
* `Assets/ThirdParty` 내의 외부 3D 모델·텍스처·사운드 에셋은 각 원저작자의 라이선스 규정을 따릅니다.
