# DEV_CONTEXT — REC: VERIFY

## 1. 프로젝트 기본 정보
- **엔진:** Unity 6 (URP 3D)
- **목표:** 1인칭 바디캠 관측 + 설문 공포 게임 (Shift 01 ~ 05 완결, 15~25분)
- **핵심 전략:** ProBuilder Greybox 단계에서 전체 게임 루프와 VFX(노이즈/섬광)를 100% 검증한 뒤 무료 에셋 적용

## 2. AI 협업 및 학습 규칙
1. 모든 스크립트는 "왜 이 구조와 문법을 쓰는지" 원리를 이해한 뒤 프로젝트에 반영한다.
2. 새 기능을 구현할 때마다 핵심 개념(예: InputAction, URP Volume, RenderTexture, ScriptableObject)을 Notion 공부 노트에 정리한다.
3. 에러 발생 시 해결 코드만 적용하지 않고, 원인 분석과 해결 과정을 Troubleshooting Log에 기록한다.

## 3. 코드 & 에셋 컨벤션
- **폴더 격리:** 직접 만든 모든 파일은 `Assets/_Project/` 내부에만 배치한다.
- **UI 폰트:** `Pretendard` (TMP Font Asset 변환 사용)
- **입력 방식:** Unity `Input System` (`InputAction`) 기반
- **커밋 접두사:** `init:` / `feat:` / `vfx:` / `map:` / `fix:` / `refactor:` / `docs:`

## 4. 현재 단계
- **Phase 0:** GitHub 레포지토리 생성 및 초기 문서(`README.md`, `DEV_CONTEXT.md`) 세팅 중
- **다음 목표:** Unity 6 (URP) 프로젝트 연결 → 필수 패키지 설치(ProBuilder, Input System) → Greybox 씬 제작
