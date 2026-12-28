#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RecVerify.Anomaly;
using RecVerify.Core;
using RecVerify.Data;
using RecVerify.Interaction;

namespace RecVerify.EditorTools
{
    /// <summary>
    /// [Editor 전용 파이프라인 도구 — 실제 빌드에는 포함되지 않음]
    /// 반복적인 그레이박스 구조 배치, 21종 이상현상 & 혼동용 정상 디코이 소품 배치,
    /// 형체 6종 외형 통일, Day 1~5 초안(꼬리질문 포함) 생성 및 무결성 검수를 담당한다.
    /// </summary>
    public static class DayContentSetupTool
    {
        private const string PretendardFontGuid = "075cca1073559ef46956c7e80675bb60";
        private const string FloorMatGuid = "2f82ce46603b02f48b1ee63f1e930c5a";
        private const string WallMatGuid = "94e8c5a1e8dad4e48ad98057fc87b91b";
        private const string DoorMatGuid = "9ee0879f38bd0ae4bb7b5b42c0f5fef2";
        private const int InteractableLayer = 6;

        private const string MatFolder = "Assets/_Project/Art/Materials";
        private const string DataFolder = "Assets/_Project/Data";

        private const string UnifiedVisualChildName = "FigureVisual_Unified";

        [MenuItem("REC-VERIFY/1. [구조] 확장 맵 뼈대 생성 (표지판 포함)")]
        public static void BuildMapMenu()
        {
            if (FindInSceneIncludingInactive("Expanded_Facility") != null)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "확장 맵 재생성 확인",
                    "이미 Expanded_Facility가 존재합니다.\n다시 생성하면 확장 구역에서 직접 옮긴 소품/조명 수정이 초기화됩니다. 계속할까요?",
                    "재생성", "취소");
                if (!ok) return;
            }

            BuildExpandedFacilityMap();
            MarkDirtyAndSaveAssets();
            Debug.Log("[REC-VERIFY] 확장 맵 뼈대(Hub_North, Zone C~E, 잠금 문 4개) 생성 완료. Ctrl + S로 씬을 저장하세요.");
        }

        [MenuItem("REC-VERIFY/2. [배치] 이상현상 21종 + 혼동용 디코이 6종 & ShiftManager 등록")]
        public static void BuildAnomaliesAndWireMenu()
        {
            bool ok = EditorUtility.DisplayDialog(
                "이상현상 21종 & 디코이 배치",
                "• 일차별 비중복 이상현상 총 21종 (형체 6종 외형 통일 + 촬영 시 소멸)을 배치합니다.\n" +
                "• 공구함, 원형 스툴, 정상 배전반, 검은 케이블 등 헷갈림용 정상 소품을 배치합니다.\n" +
                "• 의자 트리거 보정 및 ShiftManager 참조를 갱신합니다.\n\n계속할까요?",
                "실행", "취소");
            if (!ok) return;

            FixChairTrigger();
            List<AnomalyTarget> allAnomalies = BuildAndUnifyAnomalies();
            RegisterToShiftManager(allAnomalies);
            MarkDirtyAndSaveAssets();

            Debug.Log($"[REC-VERIFY] 총 {allAnomalies.Count}종 이상현상 & 혼동용 디코이 배치 완료. Ctrl + S로 씬을 저장하세요.");
        }

        [MenuItem("REC-VERIFY/3. [데이터] Shift_01~05 초안 생성 (일차별 비중복 + 꼬리질문 52문항)")]
        public static void GenerateShiftDraftsMenu()
        {
            bool ok = EditorUtility.DisplayDialog(
                "주의: Shift 데이터 덮어쓰기",
                "Shift_01~05 에셋의 출현 ID, 질문 52문항, 선택지별 꼬리질문이 초안 값으로 덮어써집니다.\n직접 Inspector에서 수정한 대사가 있다면 취소를 눌러 주세요.",
                "초안으로 덮어쓰기", "취소");
            if (!ok) return;

            SetupAllShiftAssets();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[REC-VERIFY] Shift_01~05 초안 갱신 완료 (총 52문항 + 분기 꼬리질문). 이후 대사는 Inspector에서 편집하세요.");
        }

        [MenuItem("REC-VERIFY/4. [검수] 씬 참조 & 일차 데이터 무결성 체크")]
        public static void ValidateSceneAndData()
        {
            int errorCount = 0;
            int warningCount = 0;

            var sceneAnomalyIds = new HashSet<string>();
            AnomalyTarget[] anomalies = Object.FindObjectsByType<AnomalyTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var a in anomalies)
            {
                if (string.IsNullOrWhiteSpace(a.AnomalyId))
                {
                    Debug.LogError($"[검수 오류] AnomalyId가 비어 있는 오브젝트: {a.gameObject.name}", a.gameObject);
                    errorCount++;
                }
                else if (!sceneAnomalyIds.Add(a.AnomalyId))
                {
                    Debug.LogError($"[검수 오류] 중복된 AnomalyId 발견: '{a.AnomalyId}' ({a.gameObject.name})", a.gameObject);
                    errorCount++;
                }
            }

            var sceneDoorNames = new HashSet<string>();
            FacilityDoor[] doors = Object.FindObjectsByType<FacilityDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var d in doors)
            {
                if (!string.IsNullOrWhiteSpace(d.DoorName))
                    sceneDoorNames.Add(d.DoorName);
            }

            ShiftManager manager = Object.FindFirstObjectByType<ShiftManager>();
            if (manager == null)
            {
                Debug.LogError("[검수 오류] 씬에 ShiftManager가 없습니다.");
                errorCount++;
            }
            else
            {
                SerializedObject so = new SerializedObject(manager);
                int regAnomCount = so.FindProperty("facilityAnomalies").arraySize;
                int regDoorCount = so.FindProperty("facilityDoors").arraySize;
                if (regAnomCount < anomalies.Length)
                {
                    Debug.LogWarning($"[검수 경고] ShiftManager에 등록된 이상현상({regAnomCount})이 씬 전체({anomalies.Length})보다 적습니다.");
                    warningCount++;
                }
                if (regDoorCount < doors.Length)
                {
                    Debug.LogWarning($"[검수 경고] ShiftManager에 등록된 문({regDoorCount})이 씬 전체({doors.Length})보다 적습니다.");
                    warningCount++;
                }
            }

            int totalQuestions = 0;
            int totalFollowUps = 0;
            for (int i = 1; i <= 5; i++)
            {
                string path = $"{DataFolder}/Shift_{i:00}.asset";
                ShiftData data = AssetDatabase.LoadAssetAtPath<ShiftData>(path);
                if (data == null)
                {
                    Debug.LogWarning($"[검수 경고] {path} 파일을 찾을 수 없습니다.");
                    warningCount++;
                    continue;
                }

                totalQuestions += data.questions.Count;

                foreach (string id in data.activeAnomalyIds)
                {
                    if (!sceneAnomalyIds.Contains(id))
                    {
                        Debug.LogError($"[검수 오류] {data.name} activeAnomalyIds의 '{id}'가 씬에 존재하지 않습니다.");
                        errorCount++;
                    }
                }

                foreach (string doorName in data.lockedDoorNames)
                {
                    if (!sceneDoorNames.Contains(doorName))
                    {
                        Debug.LogError($"[검수 오류] {data.name} lockedDoorNames의 '{doorName}'이 씬에 존재하지 않습니다.");
                        errorCount++;
                    }
                }

                for (int qIdx = 0; qIdx < data.questions.Count; qIdx++)
                {
                    var q = data.questions[qIdx];
                    if (q.questionType == SurveyQuestionType.Observation && !sceneAnomalyIds.Contains(q.targetAnomalyId))
                    {
                        Debug.LogError($"[검수 오류] {data.name} Q{qIdx + 1}의 targetAnomalyId '{q.targetAnomalyId}'가 씬에 없습니다.");
                        errorCount++;
                    }
                    if (q.followUpForA != null && q.followUpForA.HasContent) totalFollowUps++;
                    if (q.followUpForB != null && q.followUpForB.HasContent) totalFollowUps++;
                    if (q.followUpForC != null && q.followUpForC.HasContent) totalFollowUps++;
                }
            }

            string summary = $"이상현상 {anomalies.Length}종 / 문 {doors.Length}개 / 메인 문항 {totalQuestions}개 (꼬리질문 {totalFollowUps}분기)\n오류: {errorCount}건 / 경고: {warningCount}건";
            Debug.Log($"[REC-VERIFY 검수 결과] {summary.Replace('\n', ' ')}");
            EditorUtility.DisplayDialog("씬 & 데이터 무결성 검수 결과", summary, "확인");
        }

        // =========================================================
        // 내부 구현 — 의자 보정 & 확장 맵
        // =========================================================
        private static void FixChairTrigger()
        {
            GameObject chairTrigger = FindInSceneIncludingInactive("Chair_InteractTrigger");
            if (chairTrigger == null) return;

            chairTrigger.transform.localPosition = new Vector3(0f, 0.95f, -1.15f);
            BoxCollider col = chairTrigger.GetComponent<BoxCollider>();
            if (col != null)
            {
                col.center = Vector3.zero;
                col.size = new Vector3(1.25f, 1.9f, 1.25f);
                col.isTrigger = true;
            }
            EditorUtility.SetDirty(chairTrigger);
        }

        private static void BuildExpandedFacilityMap()
        {
            EnsureFolder(MatFolder);

            Material floorMat = LoadMatByGuid(FloorMatGuid) ?? GetOrCreateMaterial("Mat_Exp_Floor", new Color(0.18f, 0.19f, 0.21f), 0.15f);
            Material wallMat = LoadMatByGuid(WallMatGuid) ?? GetOrCreateMaterial("Mat_Exp_Wall", new Color(0.24f, 0.25f, 0.27f), 0.1f);
            Material doorMat = LoadMatByGuid(DoorMatGuid) ?? GetOrCreateMaterial("Mat_Exp_Door", new Color(0.22f, 0.25f, 0.29f), 0.25f);
            Material shelfMat = GetOrCreateMaterial("Mat_Exp_Shelf", new Color(0.18f, 0.16f, 0.15f), 0.12f);
            Material rackMat = GetOrCreateMaterial("Mat_Exp_ServerRack", new Color(0.08f, 0.10f, 0.13f), 0.35f);
            Material altarMat = GetOrCreateMaterial("Mat_Exp_Pedestal", new Color(0.12f, 0.09f, 0.10f), 0.1f);

            GameObject wallEnd = FindInSceneIncludingInactive("Wall_End");
            if (wallEnd != null)
            {
                wallEnd.SetActive(false);
                EditorUtility.SetDirty(wallEnd);
            }

            GameObject root = RecreateRoot("Expanded_Facility", Vector3.zero);
            Transform hub = CreateGroup("Hub_North", root.transform);
            Transform zoneC = CreateGroup("ZoneC_Archive", root.transform);
            Transform zoneD = CreateGroup("ZoneD_Server", root.transform);
            Transform zoneE = CreateGroup("ZoneE_DeepLab", root.transform);
            Transform doors = CreateGroup("Expanded_Doors", root.transform);
            Transform lights = CreateGroup("Expanded_Lights", root.transform);
            Transform signs = CreateGroup("Expanded_Signs", root.transform);

            CreateBlock("Floor_Hub", hub, new Vector3(0f, -0.1f, 21f), new Vector3(7f, 0.2f, 8f), floorMat);
            CreateBlock("Ceiling_Hub", hub, new Vector3(0f, 3.6f, 21f), new Vector3(7f, 0.2f, 8f), wallMat);
            CreateBlock("Wall_Hub_S_L", hub, new Vector3(-2.25f, 1.75f, 17f), new Vector3(2.5f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_Hub_S_R", hub, new Vector3(2.25f, 1.75f, 17f), new Vector3(2.5f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_Hub_S_Top", hub, new Vector3(0f, 3.0f, 17f), new Vector3(2f, 1f, 0.25f), wallMat);
            CreateBlock("Wall_Hub_W_S", hub, new Vector3(-3.5f, 1.75f, 18.5f), new Vector3(0.25f, 3.5f, 3f), wallMat);
            CreateBlock("Wall_Hub_W_N", hub, new Vector3(-3.5f, 1.75f, 23.5f), new Vector3(0.25f, 3.5f, 3f), wallMat);
            CreateBlock("Wall_Hub_W_Top", hub, new Vector3(-3.5f, 3.0f, 21f), new Vector3(0.25f, 1f, 2f), wallMat);
            CreateBlock("Wall_Hub_E_S", hub, new Vector3(3.5f, 1.75f, 18.5f), new Vector3(0.25f, 3.5f, 3f), wallMat);
            CreateBlock("Wall_Hub_E_N", hub, new Vector3(3.5f, 1.75f, 23.5f), new Vector3(0.25f, 3.5f, 3f), wallMat);
            CreateBlock("Wall_Hub_E_Top", hub, new Vector3(3.5f, 3.0f, 21f), new Vector3(0.25f, 1f, 2f), wallMat);
            CreateBlock("Wall_Hub_N_L", hub, new Vector3(-2.25f, 1.75f, 25f), new Vector3(2.5f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_Hub_N_R", hub, new Vector3(2.25f, 1.75f, 25f), new Vector3(2.5f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_Hub_N_Top", hub, new Vector3(0f, 3.0f, 25f), new Vector3(2f, 1f, 0.25f), wallMat);

            CreateBlock("Floor_C", zoneC, new Vector3(-7f, -0.1f, 21f), new Vector3(7f, 0.2f, 7f), floorMat);
            CreateBlock("Ceiling_C", zoneC, new Vector3(-7f, 3.6f, 21f), new Vector3(7f, 0.2f, 7f), wallMat);
            CreateBlock("Wall_C_West", zoneC, new Vector3(-10.5f, 1.75f, 21f), new Vector3(0.25f, 3.5f, 7f), wallMat);
            CreateBlock("Wall_C_North", zoneC, new Vector3(-7f, 1.75f, 24.5f), new Vector3(7f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_C_South", zoneC, new Vector3(-7f, 1.75f, 17.5f), new Vector3(7f, 3.5f, 0.25f), wallMat);
            CreateBlock("Shelf_C_1", zoneC, new Vector3(-6.2f, 1.15f, 23.4f), new Vector3(2.6f, 2.3f, 0.65f), shelfMat);
            CreateBlock("Shelf_C_2", zoneC, new Vector3(-9.0f, 1.15f, 23.4f), new Vector3(2.0f, 2.3f, 0.65f), shelfMat);
            CreateBlock("Shelf_C_3", zoneC, new Vector3(-6.2f, 1.15f, 18.6f), new Vector3(2.6f, 2.3f, 0.65f), shelfMat);
            CreateBlock("Shelf_C_4", zoneC, new Vector3(-9.0f, 1.15f, 18.6f), new Vector3(2.0f, 2.3f, 0.65f), shelfMat);

            CreateBlock("Floor_D", zoneD, new Vector3(7f, -0.1f, 21f), new Vector3(7f, 0.2f, 7f), floorMat);
            CreateBlock("Ceiling_D", zoneD, new Vector3(7f, 3.6f, 21f), new Vector3(7f, 0.2f, 7f), wallMat);
            CreateBlock("Wall_D_East", zoneD, new Vector3(10.5f, 1.75f, 21f), new Vector3(0.25f, 3.5f, 7f), wallMat);
            CreateBlock("Wall_D_North", zoneD, new Vector3(7f, 1.75f, 24.5f), new Vector3(7f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_D_South", zoneD, new Vector3(7f, 1.75f, 17.5f), new Vector3(7f, 3.5f, 0.25f), wallMat);
            CreateBlock("ServerRack_1", zoneD, new Vector3(5.8f, 1.25f, 23.2f), new Vector3(1.1f, 2.5f, 0.9f), rackMat);
            CreateBlock("ServerRack_2", zoneD, new Vector3(8.0f, 1.25f, 23.2f), new Vector3(1.1f, 2.5f, 0.9f), rackMat);
            CreateBlock("ServerRack_3", zoneD, new Vector3(5.8f, 1.25f, 18.8f), new Vector3(1.1f, 2.5f, 0.9f), rackMat);
            CreateBlock("ServerRack_4", zoneD, new Vector3(8.0f, 1.25f, 18.8f), new Vector3(1.1f, 2.5f, 0.9f), rackMat);

            CreateBlock("Floor_E", zoneE, new Vector3(0f, -0.1f, 29.5f), new Vector3(9f, 0.2f, 9f), floorMat);
            CreateBlock("Ceiling_E", zoneE, new Vector3(0f, 3.6f, 29.5f), new Vector3(9f, 0.2f, 9f), wallMat);
            CreateBlock("Wall_E_West", zoneE, new Vector3(-4.5f, 1.75f, 29.5f), new Vector3(0.25f, 3.5f, 9f), wallMat);
            CreateBlock("Wall_E_East", zoneE, new Vector3(4.5f, 1.75f, 29.5f), new Vector3(0.25f, 3.5f, 9f), wallMat);
            CreateBlock("Wall_E_North", zoneE, new Vector3(0f, 1.75f, 34f), new Vector3(9f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_E_S_L", zoneE, new Vector3(-4.0f, 1.75f, 25f), new Vector3(1f, 3.5f, 0.25f), wallMat);
            CreateBlock("Wall_E_S_R", zoneE, new Vector3(4.0f, 1.75f, 25f), new Vector3(1f, 3.5f, 0.25f), wallMat);
            CreateBlock("Deep_Pedestal", zoneE, new Vector3(0f, 0.45f, 31.8f), new Vector3(1.8f, 0.9f, 1.2f), altarMat);
            CreateBlock("Deep_Pillar_L", zoneE, new Vector3(-2.6f, 1.75f, 30.0f), new Vector3(0.55f, 3.5f, 0.55f), doorMat);
            CreateBlock("Deep_Pillar_R", zoneE, new Vector3(2.6f, 1.75f, 30.0f), new Vector3(0.55f, 3.5f, 0.55f), doorMat);

            CreateFacilityDoor("DoorPivot_NorthHub", "NORTH WING DOOR", doors, new Vector3(-1f, 0f, 17f), 0f, -95f, doorMat);
            CreateFacilityDoor("DoorPivot_ZoneC", "ZONE C DOOR", doors, new Vector3(-3.5f, 0f, 20f), -90f, -95f, doorMat);
            CreateFacilityDoor("DoorPivot_ZoneD", "ZONE D DOOR", doors, new Vector3(3.5f, 0f, 20f), -90f, 95f, doorMat);
            CreateFacilityDoor("DoorPivot_ZoneE", "ZONE E DOOR", doors, new Vector3(-1f, 0f, 25f), 0f, -95f, doorMat);

            CreatePointLight("Light_HubNorth", lights, new Vector3(0f, 3.25f, 21f), new Color(0.75f, 0.84f, 1f), 2.6f, 9.5f);
            CreatePointLight("Light_ZoneC_Archive", lights, new Vector3(-7f, 3.25f, 21f), new Color(0.78f, 0.92f, 0.82f), 2.1f, 8.5f);
            CreatePointLight("Light_ZoneD_Server", lights, new Vector3(7f, 3.25f, 21f), new Color(0.52f, 0.72f, 1f), 2.2f, 8.5f);
            CreatePointLight("Light_ZoneE_Deep", lights, new Vector3(0f, 3.2f, 31.2f), new Color(1f, 0.22f, 0.22f), 3.4f, 10.5f);

            CreateWallSign("Sign_NorthWing", signs, new Vector3(0f, 2.85f, 16.84f), Vector3.zero, "북쪽 구역 통로", new Color(0.78f, 0.88f, 1f));
            CreateWallSign("Sign_ZoneC", signs, new Vector3(-3.34f, 2.85f, 21f), new Vector3(0f, -90f, 0f), "구역 C  :  자료 보관실", new Color(0.78f, 0.94f, 0.84f));
            CreateWallSign("Sign_ZoneD", signs, new Vector3(3.34f, 2.85f, 21f), new Vector3(0f, 90f, 0f), "구역 D  :  격리 서버실", new Color(0.65f, 0.82f, 1f));
            CreateWallSign("Sign_ZoneE", signs, new Vector3(0f, 2.85f, 24.84f), Vector3.zero, "구역 E  :  금지 구역", new Color(1f, 0.36f, 0.36f));
        }

        // =========================================================
        // 내부 구현 — 21종 이상현상 + 혼동용 정상 디코이 소품 6종 + 형체 통일
        // =========================================================
        private static List<AnomalyTarget> BuildAndUnifyAnomalies()
        {
            EnsureFolder(MatFolder);

            Material matRed = GetOrCreateMaterial("Mat_Anom_Red", new Color(0.52f, 0.09f, 0.09f), 0.2f);
            Material matDarkMark = GetOrCreateMaterial("Mat_Anom_Mark", new Color(0.08f, 0.07f, 0.07f), 0.02f);
            Material matBlood = GetOrCreateMaterial("Mat_Anom_BloodDrag", new Color(0.26f, 0.04f, 0.04f), 0.38f, true);
            Material matWood = GetOrCreateMaterial("Mat_Anom_Wood", new Color(0.22f, 0.16f, 0.12f), 0.1f);
            Material matBlackBox = GetOrCreateMaterial("Mat_Anom_Box", new Color(0.07f, 0.08f, 0.10f), 0.18f);
            Material matGreyMetal = GetOrCreateMaterial("Mat_Anom_GreyMetal", new Color(0.20f, 0.22f, 0.24f), 0.28f, true);
            Material matBlueFolder = GetOrCreateMaterial("Mat_Anom_BlueFolder", new Color(0.14f, 0.20f, 0.28f), 0.08f, true);
            Material matScratch = GetOrCreateMaterial("Mat_Anom_Scratch", new Color(0.20f, 0.05f, 0.05f), 0.0f);
            Material matEntity = GetOrCreateMaterial("Mat_Anom_Entity", new Color(0.032f, 0.032f, 0.038f), 0.03f, true);
            Material matPaper = GetOrCreateMaterial("Mat_Anom_Paper", new Color(0.54f, 0.50f, 0.43f), 0.02f, true);
            Material matTape = GetOrCreateMaterial("Mat_Anom_Tape", new Color(0.32f, 0.30f, 0.26f), 0.15f);
            Material matAlertRed = GetOrCreateMaterial("Mat_Anom_AlertRed", new Color(0.75f, 0.12f, 0.12f), 0.3f, true);

            // ---------- 혼동용 정상 소품(디코이) 6종 ----------
            GameObject decoyRoot = RecreateRoot("DecoyProps_Confusing", Vector3.zero);

            // 1) 복도 서쪽 벽 정상 표기 "점검 : 1" (Day 3·5 벽 표기 이상현상이 켜질 때 자동 숨김)
            GameObject normalSign = CreateGroup("Decoy_Corridor_NormalSign", decoyRoot.transform).gameObject;
            normalSign.transform.position = new Vector3(-1.60f, 1.52f, 7.6f);
            normalSign.transform.eulerAngles = new Vector3(0f, -90f, 0f);
            CreatePart(PrimitiveType.Cube, "SignPlate", normalSign.transform, new Vector3(0f, 0.10f, 0.01f), new Vector3(0.68f, 0.28f, 0.01f), matGreyMetal, false);
            GameObject normalSignTxt = CreateWorldText(normalSign.transform, "NormalSignText", "점검 : 1",
                1.35f, new Color(0.72f, 0.76f, 0.80f, 0.80f), new Vector2(0.65f, 0.25f));
            normalSignTxt.transform.localPosition = new Vector3(0f, 0.10f, 0f);

            // 2) 구역 B 구석 회색 공구 상자 (검은 테이프 상자와 헷갈림)
            GameObject greyCase = CreatePart(PrimitiveType.Cube, "Decoy_ZoneB_GreyCase", decoyRoot.transform,
                new Vector3(2.55f, 0.26f, 9.55f), new Vector3(0.60f, 0.52f, 0.52f), matGreyMetal, true);
            greyCase.transform.eulerAngles = new Vector3(0f, -12f, 0f);

            // 3) 구역 B 남쪽 작은 원형 스툴 (낡은 나무 의자와 헷갈림)
            CreatePart(PrimitiveType.Cylinder, "Decoy_ZoneB_StoolTop", decoyRoot.transform, new Vector3(3.85f, 0.44f, 9.75f), new Vector3(0.36f, 0.03f, 0.36f), matGreyMetal, true);
            CreatePart(PrimitiveType.Cylinder, "Decoy_ZoneB_StoolLeg", decoyRoot.transform, new Vector3(3.85f, 0.22f, 9.75f), new Vector3(0.08f, 0.22f, 0.08f), matBlackBox, false);

            // 4) 구역 A 서쪽 벽 정상 닫힌 배전반 (사람 키와 비슷 + 열린 배전반의 짝)
            CreatePart(PrimitiveType.Cube, "Decoy_ZoneA_Cabinet", decoyRoot.transform, new Vector3(-7.36f, 0.96f, 13.75f), new Vector3(0.50f, 1.92f, 0.92f), matGreyMetal, true);

            // 5) 구역 C 정상 파란 서류철 (훼손된 메모·종이와 구별)
            GameObject blueFolder = CreatePart(PrimitiveType.Cube, "Decoy_ZoneC_Folder", decoyRoot.transform,
                new Vector3(-5.2f, 0.015f, 19.35f), new Vector3(0.30f, 0.02f, 0.40f), matBlueFolder, false);
            blueFolder.transform.eulerAngles = new Vector3(0f, 8f, 0f);

            // 6) 북쪽 로비 구석 둥근 검은 케이블 뭉치 (어두운 곳에서 형체 착각 유도)
            CreatePart(PrimitiveType.Cylinder, "Decoy_Hub_CableCoils", decoyRoot.transform, new Vector3(-2.75f, 0.26f, 24.1f), new Vector3(0.58f, 0.26f, 0.58f), matBlackBox, true);

            // ---------- 공유 정상 소품 (소실/변형 이상현상이 참조) ----------
            GameObject propExt = RecreateRoot("Prop_CorridorExtinguisher", new Vector3(1.35f, 0f, 7.5f));
            CreatePart(PrimitiveType.Cylinder, "Body", propExt.transform, new Vector3(0f, 0.32f, 0f), new Vector3(0.22f, 0.32f, 0.22f), matRed, true);
            CreatePart(PrimitiveType.Cube, "Nozzle", propExt.transform, new Vector3(0f, 0.68f, 0f), new Vector3(0.14f, 0.08f, 0.08f), matBlackBox, false);

            GameObject propClosedPanelA = RecreateRoot("Prop_ZoneA_ClosedPanel", new Vector3(-7.36f, 0f, 10.25f));
            CreatePart(PrimitiveType.Cube, "PanelBody", propClosedPanelA.transform, new Vector3(0f, 0.96f, 0f), new Vector3(0.50f, 1.92f, 0.92f), matGreyMetal, true);

            GameObject existingMug = FindInSceneIncludingInactive("Prop_Mug");
            Vector3 mugPos = existingMug != null ? existingMug.transform.position : new Vector3(1.28f, 0.86f, -2.05f);

            GameObject existingPapers = FindInSceneIncludingInactive("Prop_Papers");
            Vector3 papersPos = existingPapers != null ? existingPapers.transform.position : new Vector3(-0.95f, 0.81f, -2.05f);

            // ---------- 물리 소품 / 흔적 / 변형 이상현상 15종 ----------
            // 1. 복도 소화기 소실 (Day 1)
            GameObject anmExt = RecreateRoot("Anomaly_CorridorExtinguisher", new Vector3(1.35f, 0f, 7.5f));
            CreatePart(PrimitiveType.Cylinder, "MissingDustRing", anmExt.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.28f, 0.008f, 0.28f), matDarkMark, false);
            ConfigureAnomalyTarget(anmExt, "ANM_CORRIDOR_CONE", "복도 소화기 소실", CreateDetectionPoint(anmExt.transform, new Vector3(0f, 0.55f, 0f)), 10f, 3f, 0.35f, propExt, false);

            // 2. 복도 소화기 이동 (Day 3 — 북쪽 로비 구석으로 옮겨짐)
            GameObject anmExtMoved = RecreateRoot("Anomaly_CorridorExtinguisher_Moved", new Vector3(2.60f, 0f, 18.0f));
            anmExtMoved.transform.eulerAngles = new Vector3(0f, 40f, 0f);
            CreatePart(PrimitiveType.Cylinder, "MovedBody", anmExtMoved.transform, new Vector3(0f, 0.32f, 0f), new Vector3(0.22f, 0.32f, 0.22f), matRed, true);
            CreatePart(PrimitiveType.Cube, "MovedNozzle", anmExtMoved.transform, new Vector3(0f, 0.68f, 0f), new Vector3(0.14f, 0.08f, 0.08f), matBlackBox, false);
            ConfigureAnomalyTarget(anmExtMoved, "ANM_CORRIDOR_CONE_MOVED", "북쪽 로비로 이동한 소화기", CreateDetectionPoint(anmExtMoved.transform, new Vector3(0f, 0.52f, 0f)), 12f, 3f, 0.48f, propExt, false);

            // 3. 구역 B 벽을 본 나무 의자 (Day 1)
            GameObject anmChair = RecreateRoot("Anomaly_ZoneBChair", new Vector3(3.6f, 0f, 13.6f));
            anmChair.transform.eulerAngles = new Vector3(0f, 25f, 0f);
            BuildOldChairVisual(anmChair.transform, matWood);
            ConfigureAnomalyTarget(anmChair, "ANM_ZONEB_CHAIR", "구역 B 정체불명 의자", CreateDetectionPoint(anmChair.transform, new Vector3(0f, 0.9f, 0f)), 12f, 3f, 0.42f, null, false);

            // 4. 관리실 책상 서류 소실 & 바닥 낙하 (Day 1)
            GameObject anmPapers = RecreateRoot("Anomaly_OfficePapers", Vector3.zero);
            GameObject paperDeskMark = CreatePart(PrimitiveType.Cube, "DeskDustOutline", anmPapers.transform, new Vector3(papersPos.x, 0.803f, papersPos.z), new Vector3(0.30f, 0.004f, 0.22f), matDarkMark, false);
            paperDeskMark.transform.eulerAngles = new Vector3(0f, 10f, 0f);
            GameObject drop1 = CreatePart(PrimitiveType.Cube, "FallenPaper_1", anmPapers.transform, new Vector3(-0.98f, 0.012f, -1.25f), new Vector3(0.26f, 0.008f, 0.34f), matPaper, false);
            drop1.transform.eulerAngles = new Vector3(0f, 22f, 0f);
            GameObject drop2 = CreatePart(PrimitiveType.Cube, "FallenPaper_2", anmPapers.transform, new Vector3(-0.74f, 0.014f, -1.45f), new Vector3(0.24f, 0.008f, 0.32f), matPaper, false);
            drop2.transform.eulerAngles = new Vector3(0f, -35f, 0f);
            GameObject drop3 = CreatePart(PrimitiveType.Cube, "FallenPaper_3", anmPapers.transform, new Vector3(-1.18f, 0.014f, -1.52f), new Vector3(0.25f, 0.008f, 0.31f), matTape, false);
            drop3.transform.eulerAngles = new Vector3(0f, 64f, 0f);
            ConfigureAnomalyTarget(anmPapers, "ANM_OFFICE_PAPERS", "관리실 서류 낙하", CreateDetectionPoint(anmPapers.transform, new Vector3(-0.96f, 0.14f, -1.40f)), 7f, 3f, 0.34f, existingPapers, false);

            // 5. 관리실 머그컵 소실 (Day 2)
            GameObject anmMug = RecreateRoot("Anomaly_OfficeMug", new Vector3(mugPos.x, 0.805f, mugPos.z));
            CreatePart(PrimitiveType.Cylinder, "CoffeeStainRing", anmMug.transform, new Vector3(0f, 0.005f, 0f), new Vector3(0.12f, 0.004f, 0.12f), matDarkMark, false);
            ConfigureAnomalyTarget(anmMug, "ANM_OFFICE_MUG", "관리실 머그컵 소실", CreateDetectionPoint(anmMug.transform, new Vector3(0f, 0.12f, 0f)), 6f, 3f, 0.30f, existingMug, false);

            // 6. 관리실 머그컵 넘어짐 + 검은 액체 번짐 (Day 4 변형)
            GameObject anmMugSpill = RecreateRoot("Anomaly_OfficeMug_Spill", new Vector3(1.12f, 0.80f, -1.94f));
            GameObject tippedMug = CreatePart(PrimitiveType.Cylinder, "TippedMug", anmMugSpill.transform, new Vector3(0f, 0.045f, 0f), new Vector3(0.09f, 0.06f, 0.09f), matGreyMetal, false);
            tippedMug.transform.localEulerAngles = new Vector3(90f, 35f, 0f);
            CreatePart(PrimitiveType.Cylinder, "SpillPuddle", anmMugSpill.transform, new Vector3(-0.18f, 0.004f, 0.04f), new Vector3(0.28f, 0.003f, 0.21f), matDarkMark, false);
            ConfigureAnomalyTarget(anmMugSpill, "ANM_OFFICE_MUG_SPILL", "관리실 머그컵 전복", CreateDetectionPoint(anmMugSpill.transform, new Vector3(-0.08f, 0.11f, 0.02f)), 6f, 3f, 0.44f, existingMug, false);

            // 7. 복도 미확인 검은 상자 (Day 2)
            GameObject anmBox = RecreateRoot("Anomaly_CorridorBox", new Vector3(0f, 0f, 10.5f));
            anmBox.transform.eulerAngles = new Vector3(0f, 18f, 0f);
            CreatePart(PrimitiveType.Cube, "BlackCrate", anmBox.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.68f, 0.6f, 0.68f), matBlackBox, true);
            CreatePart(PrimitiveType.Cube, "TapeStrip", anmBox.transform, new Vector3(0f, 0.605f, 0f), new Vector3(0.68f, 0.01f, 0.12f), matTape, false);
            ConfigureAnomalyTarget(anmBox, "ANM_CORRIDOR_BOX", "복도 미확인 상자", CreateDetectionPoint(anmBox.transform, new Vector3(0f, 0.68f, 0f)), 12f, 3f, 0.45f, null, false);

            // 8. 구역 A 벽면 4줄 스크래치 (Day 2)
            GameObject anmScratch = RecreateRoot("Anomaly_ZoneAScratch", new Vector3(-4.75f, 1.45f, 14.84f));
            for (int i = 0; i < 4; i++)
            {
                float offsetX = (i - 1.5f) * 0.13f;
                GameObject claw = CreatePart(PrimitiveType.Cube, $"Scratch_{i + 1}", anmScratch.transform,
                    new Vector3(offsetX, (i % 2 == 0 ? 0.04f : -0.05f), 0f),
                    new Vector3(0.025f, 0.92f + (i % 2) * 0.16f, 0.015f), matScratch, false);
                claw.transform.localEulerAngles = new Vector3(0f, 0f, 22f + i * 1.5f);
            }
            ConfigureAnomalyTarget(anmScratch, "ANM_ZONEA_SCRATCH", "구역 A 벽면 스크래치", CreateDetectionPoint(anmScratch.transform, new Vector3(0f, 0f, -0.15f)), 11f, 3f, 0.55f, null, false);

            // 9. 구역 A 열린 배전반 + 붉은 점등 (Day 2)
            GameObject anmPanelOpen = RecreateRoot("Anomaly_ZoneAPanelOpen", new Vector3(-7.36f, 0f, 10.25f));
            CreatePart(PrimitiveType.Cube, "PanelShell", anmPanelOpen.transform, new Vector3(-0.08f, 0.96f, 0f), new Vector3(0.36f, 1.92f, 0.92f), matGreyMetal, true);
            CreatePart(PrimitiveType.Cube, "PanelInteriorDark", anmPanelOpen.transform, new Vector3(0.11f, 0.96f, 0f), new Vector3(0.03f, 1.72f, 0.78f), matBlackBox, false);
            CreatePart(PrimitiveType.Cube, "RedHazardStrip", anmPanelOpen.transform, new Vector3(0.13f, 1.25f, 0f), new Vector3(0.02f, 0.22f, 0.12f), matAlertRed, false);
            GameObject swungDoor = CreatePart(PrimitiveType.Cube, "OpenDoor", anmPanelOpen.transform, new Vector3(0.42f, 0.96f, 0.55f), new Vector3(0.05f, 1.88f, 0.88f), matGreyMetal, true);
            swungDoor.transform.localEulerAngles = new Vector3(0f, 62f, 0f);
            ConfigureAnomalyTarget(anmPanelOpen, "ANM_ZONEA_PANEL_OPEN", "구역 A 개방된 배전반", CreateDetectionPoint(anmPanelOpen.transform, new Vector3(0.28f, 1.15f, 0f)), 11f, 3f, 0.50f, propClosedPanelA, false);

            // 10. 복도 서쪽 벽 표기 "|||| 인원 : 2" (Day 3 — 정상 표기 '점검 : 1' 숨김)
            GameObject anmText2 = RecreateRoot("Anomaly_CorridorText", new Vector3(-1.60f, 1.52f, 7.6f));
            anmText2.transform.eulerAngles = new Vector3(0f, -90f, 0f);
            BuildTallyMarks(anmText2.transform, 4, matScratch);
            GameObject t2 = CreateWorldText(anmText2.transform, "WallGraffitiText", "인원 : 2",
                1.65f, new Color(0.48f, 0.16f, 0.15f, 0.82f), new Vector2(1.4f, 0.45f));
            t2.transform.localPosition = new Vector3(0.18f, 0.10f, -0.004f);
            t2.transform.localEulerAngles = new Vector3(0f, 0f, -3.5f);
            ConfigureAnomalyTarget(anmText2, "ANM_CORRIDOR_TEXT", "복도 벽면 표기 (2)", CreateDetectionPoint(anmText2.transform, new Vector3(0f, 0.10f, -0.15f)), 10f, 3f, 0.58f, normalSign, false);

            // 11. 복도 서쪽 벽 표기 "||||| 인원 : 3" (Day 5 숫자 변형 — 정상 표기 '점검 : 1' 숨김)
            GameObject anmText3 = RecreateRoot("Anomaly_CorridorText_3", new Vector3(-1.60f, 1.52f, 7.6f));
            anmText3.transform.eulerAngles = new Vector3(0f, -90f, 0f);
            BuildTallyMarks(anmText3.transform, 5, matScratch);
            GameObject t3 = CreateWorldText(anmText3.transform, "WallGraffitiText_3", "인원 : 3",
                1.65f, new Color(0.56f, 0.10f, 0.10f, 0.88f), new Vector2(1.4f, 0.45f));
            t3.transform.localPosition = new Vector3(0.18f, 0.10f, -0.004f);
            t3.transform.localEulerAngles = new Vector3(0f, 0f, -5.2f);
            ConfigureAnomalyTarget(anmText3, "ANM_CORRIDOR_TEXT_3", "복도 벽면 표기 (3)", CreateDetectionPoint(anmText3.transform, new Vector3(0f, 0.10f, -0.15f)), 10f, 3f, 0.68f, normalSign, false);

            // 12. 구역 C 훼손 기록물 & 메모지 (Day 3)
            GameObject anmZoneC = RecreateRoot("Anomaly_ZoneCFiles", new Vector3(-10.33f, 1.55f, 21f));
            anmZoneC.transform.eulerAngles = new Vector3(0f, -90f, 0f);
            GameObject memoSheet = CreatePart(PrimitiveType.Cube, "MemoPaper", anmZoneC.transform, new Vector3(0f, 0f, 0.012f), new Vector3(0.72f, 0.42f, 0.01f), matPaper, false);
            memoSheet.transform.localEulerAngles = new Vector3(0f, 0f, 2.2f);
            CreatePart(PrimitiveType.Cube, "MemoTape", anmZoneC.transform, new Vector3(0f, 0.21f, 0.006f), new Vector3(0.18f, 0.045f, 0.01f), matTape, false);
            GameObject archiveNote = CreateWorldText(anmZoneC.transform, "ArchiveWarningText", "02:00\n전원 퇴실",
                1.05f, new Color(0.14f, 0.11f, 0.11f, 0.90f), new Vector2(0.66f, 0.36f));
            archiveNote.transform.localPosition = new Vector3(0f, -0.01f, 0f);
            archiveNote.transform.localEulerAngles = new Vector3(0f, 0f, 2.2f);
            GameObject file1 = CreatePart(PrimitiveType.Cube, "ScatteredFile_1", anmZoneC.transform, new Vector3(-0.34f, -1.53f, -0.82f), new Vector3(0.32f, 0.014f, 0.42f), matPaper, false);
            file1.transform.localEulerAngles = new Vector3(0f, 14f, 0f);
            GameObject file2 = CreatePart(PrimitiveType.Cube, "ScatteredFile_2", anmZoneC.transform, new Vector3(0.28f, -1.53f, -1.12f), new Vector3(0.30f, 0.014f, 0.40f), matPaper, false);
            file2.transform.localEulerAngles = new Vector3(0f, -22f, 0f);
            GameObject file3 = CreatePart(PrimitiveType.Cube, "ScatteredFile_3", anmZoneC.transform, new Vector3(0.05f, -1.53f, -0.72f), new Vector3(0.28f, 0.012f, 0.38f), matTape, false);
            file3.transform.localEulerAngles = new Vector3(0f, 35f, 0f);
            ConfigureAnomalyTarget(anmZoneC, "ANM_ZONEC_FILES", "구역 C 훼손된 기록물", CreateDetectionPoint(anmZoneC.transform, new Vector3(0f, -0.05f, -0.25f)), 12f, 3f, 0.60f, null, false);

            // 13. 구역 C 뒤집힌 검은 상자 + 쏟아진 종이 (Day 5)
            GameObject anmZoneCBox = RecreateRoot("Anomaly_ZoneCOpenBox", new Vector3(-7.9f, 0f, 20.15f));
            anmZoneCBox.transform.eulerAngles = new Vector3(0f, -26f, 0f);
            GameObject overturned = CreatePart(PrimitiveType.Cube, "OverturnedCrate", anmZoneCBox.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.62f, 0.56f, 0.62f), matBlackBox, true);
            overturned.transform.localEulerAngles = new Vector3(0f, 0f, 14f);
            CreatePart(PrimitiveType.Cube, "RedSeal", anmZoneCBox.transform, new Vector3(0f, 0.57f, 0f), new Vector3(0.62f, 0.012f, 0.12f), matRed, false);
            CreatePart(PrimitiveType.Cube, "SpilledSheet1", anmZoneCBox.transform, new Vector3(0.55f, 0.012f, 0.18f), new Vector3(0.28f, 0.01f, 0.36f), matPaper, false);
            CreatePart(PrimitiveType.Cube, "SpilledSheet2", anmZoneCBox.transform, new Vector3(0.76f, 0.012f, -0.14f), new Vector3(0.26f, 0.01f, 0.32f), matPaper, false);
            ConfigureAnomalyTarget(anmZoneCBox, "ANM_ZONEC_OPEN_BOX", "구역 C 전복된 검은 상자", CreateDetectionPoint(anmZoneCBox.transform, new Vector3(0.1f, 0.52f, 0f)), 12f, 3f, 0.62f, null, false);

            // 14. 북쪽 로비 마주 보는 의자 2개 (Day 4)
            GameObject anmTwinChairs = RecreateRoot("Anomaly_HubTwinChairs", new Vector3(0f, 0f, 21.0f));
            GameObject c1 = CreateGroup("Chair_West", anmTwinChairs.transform).gameObject;
            c1.transform.localPosition = new Vector3(-0.55f, 0f, 0f);
            c1.transform.localEulerAngles = new Vector3(0f, 90f, 0f);
            BuildOldChairVisual(c1.transform, matWood);
            GameObject c2 = CreateGroup("Chair_East", anmTwinChairs.transform).gameObject;
            c2.transform.localPosition = new Vector3(0.55f, 0f, 0f);
            c2.transform.localEulerAngles = new Vector3(0f, -90f, 0f);
            BuildOldChairVisual(c2.transform, matWood);
            ConfigureAnomalyTarget(anmTwinChairs, "ANM_HUB_TWIN_CHAIRS", "북쪽 로비 대면 의자", CreateDetectionPoint(anmTwinChairs.transform, new Vector3(0f, 0.85f, 0f)), 12f, 3f, 0.66f, null, false);

            // 15. 북쪽 로비 붉은 끌림 자국 (Day 5 — 구역 E에서 로비로 이어짐)
            GameObject anmDrag = RecreateRoot("Anomaly_HubDragMarks", new Vector3(0f, 0.008f, 23.2f));
            CreatePart(PrimitiveType.Cube, "DragStreak_L", anmDrag.transform, new Vector3(-0.20f, 0f, 0f), new Vector3(0.16f, 0.005f, 2.7f), matBlood, false);
            CreatePart(PrimitiveType.Cube, "DragStreak_R", anmDrag.transform, new Vector3(0.20f, 0f, -0.08f), new Vector3(0.12f, 0.005f, 2.5f), matBlood, false);
            for (int i = 0; i < 4; i++)
            {
                CreatePart(PrimitiveType.Cube, $"Step_{i}", anmDrag.transform,
                    new Vector3((i % 2 == 0 ? -0.45f : 0.45f), 0.002f, 1.0f - i * 0.68f),
                    new Vector3(0.12f, 0.004f, 0.24f), matBlood, false);
            }
            ConfigureAnomalyTarget(anmDrag, "ANM_HUB_DRAG_MARKS", "북쪽 로비 붉은 끌림 자국", CreateDetectionPoint(anmDrag.transform, new Vector3(0f, 0.16f, 0f)), 13f, 3f, 0.72f, null, false);

            // ---------- 형체(귀신) 6종 — 외형·재질·사라짐 동작 완전 통일 ----------
            UnifyExistingOrCreateFigure("ANM_ZONE_B", "Anomaly_ZoneB", "구역 B 관측창 형체",
                new Vector3(4.8f, 0f, 12.0f), -90f, 14f, 3f, 0.68f, matEntity, 10f);
            UnifyExistingOrCreateFigure("ANM_ZONE_A", "Anomaly_ZoneA", "구역 A 은신 형체",
                new Vector3(-6.2f, 0f, 12.0f), 90f, 14f, 3f, 0.72f, matEntity, 13f);
            UnifyExistingOrCreateFigure("ANM_CORRIDOR", "Anomaly_Corridor", "복도 끝 인영",
                new Vector3(0f, 0f, 15.6f), 180f, 15f, 3f, 0.70f, matEntity, -9f);
            UnifyExistingOrCreateFigure("ANM_OBSERVATION", "Anomaly_Observation", "관측실 침입 형체",
                new Vector3(1.8f, 0f, 2.0f), 205f, 14f, 3f, 0.78f, matEntity, 12f);
            UnifyExistingOrCreateFigure("ANM_ZONED_FIGURE", "Anomaly_ZoneDFigure", "구역 D 서버실 형체",
                new Vector3(9.4f, 0f, 21.0f), -90f, 14f, 3f, 0.76f, matEntity, -11f);
            UnifyExistingOrCreateFigure("ANM_ZONEE_CORE", "Anomaly_ZoneECore", "구역 E 금지 구역 형체",
                new Vector3(0f, 0f, 32.8f), 180f, 15f, 3f, 0.85f, matEntity, 11f);

            AnomalyTarget[] found = Object.FindObjectsByType<AnomalyTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return new List<AnomalyTarget>(found);
        }

        private static void BuildOldChairVisual(Transform parent, Material matWood)
        {
            CreatePart(PrimitiveType.Cube, "Seat", parent, new Vector3(0f, 0.46f, 0f), new Vector3(0.5f, 0.06f, 0.5f), matWood, true);
            CreatePart(PrimitiveType.Cube, "Back", parent, new Vector3(0f, 0.78f, -0.22f), new Vector3(0.5f, 0.58f, 0.06f), matWood, true);
            CreatePart(PrimitiveType.Cube, "Leg1", parent, new Vector3(-0.2f, 0.23f, -0.2f), new Vector3(0.05f, 0.46f, 0.05f), matWood, false);
            CreatePart(PrimitiveType.Cube, "Leg2", parent, new Vector3(0.2f, 0.23f, -0.2f), new Vector3(0.05f, 0.46f, 0.05f), matWood, false);
            CreatePart(PrimitiveType.Cube, "Leg3", parent, new Vector3(-0.2f, 0.23f, 0.2f), new Vector3(0.05f, 0.46f, 0.05f), matWood, false);
            CreatePart(PrimitiveType.Cube, "Leg4", parent, new Vector3(0.2f, 0.23f, 0.2f), new Vector3(0.05f, 0.46f, 0.05f), matWood, false);
        }

        private static void BuildTallyMarks(Transform parent, int count, Material matScratch)
        {
            for (int i = 0; i < count; i++)
            {
                if (i == 4)
                {
                    GameObject slash = CreatePart(PrimitiveType.Cube, "Tally_5", parent,
                        new Vector3(-0.24f, 0.16f, -0.002f), new Vector3(0.014f, 0.44f, 0.01f), matScratch, false);
                    slash.transform.localEulerAngles = new Vector3(0f, 0f, 68f);
                }
                else
                {
                    CreatePart(PrimitiveType.Cube, $"Tally_{i + 1}", parent,
                        new Vector3(-0.36f + i * 0.08f, 0.16f, -0.002f), new Vector3(0.014f, 0.18f, 0.01f), matScratch, false);
                }
            }
        }

        private static void UnifyExistingOrCreateFigure(
            string anomalyId, string fallbackName, string displayName,
            Vector3 defaultPos, float defaultYaw, float maxDist, float reqTime,
            float glitch, Material matEntity, float headTiltZ)
        {
            AnomalyTarget target = FindAnomalyById(anomalyId);
            GameObject go = target != null ? target.gameObject : FindInSceneIncludingInactive(fallbackName);

            if (go == null)
            {
                go = new GameObject(fallbackName);
                go.transform.position = defaultPos;
                go.transform.eulerAngles = new Vector3(0f, defaultYaw, 0f);
                target = go.AddComponent<AnomalyTarget>();
            }
            else
            {
                Vector3 p = go.transform.position;
                go.transform.position = new Vector3(p.x, 0f, p.z);
                go.transform.localScale = Vector3.one;
                if (target == null) target = go.AddComponent<AnomalyTarget>();
            }

            MeshRenderer rootMr = go.GetComponent<MeshRenderer>();
            if (rootMr != null) rootMr.enabled = false;

            CapsuleCollider rootCol = go.GetComponent<CapsuleCollider>();
            if (rootCol == null) rootCol = go.AddComponent<CapsuleCollider>();
            rootCol.center = new Vector3(0f, 1.05f, 0f);
            rootCol.radius = 0.30f;
            rootCol.height = 2.10f;
            rootCol.direction = 1;
            rootCol.isTrigger = false;

            string[] oldChildNames = { UnifiedVisualChildName, "FigureBody", "FigureHead", "CoreEntity", "CoreHead", "DetectionPoint" };
            for (int i = 0; i < oldChildNames.Length; i++)
            {
                Transform old = go.transform.Find(oldChildNames[i]);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            Transform vis = CreateGroup(UnifiedVisualChildName, go.transform);

            CreatePart(PrimitiveType.Cylinder, "Leg_L", vis, new Vector3(-0.12f, 0.48f, 0f), new Vector3(0.14f, 0.48f, 0.14f), matEntity, false);
            CreatePart(PrimitiveType.Cylinder, "Leg_R", vis, new Vector3(0.12f, 0.48f, 0.02f), new Vector3(0.14f, 0.48f, 0.14f), matEntity, false);

            GameObject torso = CreatePart(PrimitiveType.Capsule, "Torso", vis, new Vector3(0f, 1.28f, 0.03f), new Vector3(0.42f, 0.46f, 0.25f), matEntity, false);
            torso.transform.localEulerAngles = new Vector3(6f, 0f, 0f);

            GameObject shoulders = CreatePart(PrimitiveType.Cube, "Shoulders", vis, new Vector3(0f, 1.62f, 0.04f), new Vector3(0.56f, 0.14f, 0.24f), matEntity, false);
            shoulders.transform.localEulerAngles = new Vector3(8f, 0f, -2f);

            GameObject armL = CreatePart(PrimitiveType.Cylinder, "Arm_L", vis, new Vector3(-0.29f, 1.08f, 0.06f), new Vector3(0.085f, 0.56f, 0.085f), matEntity, false);
            armL.transform.localEulerAngles = new Vector3(4f, 0f, -5f);

            GameObject armR = CreatePart(PrimitiveType.Cylinder, "Arm_R", vis, new Vector3(0.29f, 1.05f, 0.07f), new Vector3(0.085f, 0.58f, 0.085f), matEntity, false);
            armR.transform.localEulerAngles = new Vector3(7f, 0f, 6f);

            GameObject neck = CreatePart(PrimitiveType.Cylinder, "Neck", vis, new Vector3(0f, 1.76f, 0.06f), new Vector3(0.11f, 0.11f, 0.11f), matEntity, false);
            neck.transform.localEulerAngles = new Vector3(12f, 0f, headTiltZ * 0.5f);

            GameObject head = CreatePart(PrimitiveType.Sphere, "Head", vis, new Vector3(0.02f * Mathf.Sign(headTiltZ), 1.98f, 0.09f), new Vector3(0.27f, 0.34f, 0.29f), matEntity, false);
            head.transform.localEulerAngles = new Vector3(10f, 0f, headTiltZ);

            Transform dp = CreateDetectionPoint(go.transform, new Vector3(0f, 1.45f, 0f));

            SerializedObject so = new SerializedObject(target);
            so.FindProperty("anomalyId").stringValue = anomalyId;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("detectionPoint").objectReferenceValue = dp;
            so.FindProperty("maxRecordDistance").floatValue = maxDist;
            so.FindProperty("requiredRecordTime").floatValue = reqTime;
            so.FindProperty("glitchProximityIntensity").floatValue = glitch;

            SerializedProperty hideProp = so.FindProperty("hideWhenActiveObject");
            if (hideProp != null) hideProp.objectReferenceValue = null;

            SerializedProperty vanishProp = so.FindProperty("disappearOnRecord");
            if (vanishProp != null) vanishProp.boolValue = true;

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(target);
        }

        private static AnomalyTarget FindAnomalyById(string targetId)
        {
            AnomalyTarget[] all = Object.FindObjectsByType<AnomalyTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].AnomalyId == targetId) return all[i];
            }
            return null;
        }

        private static void RegisterToShiftManager(List<AnomalyTarget> allAnomalies)
        {
            ShiftManager manager = Object.FindFirstObjectByType<ShiftManager>();
            if (manager == null)
            {
                Debug.LogError("[DayContentSetupTool] 씬에서 ShiftManager를 찾을 수 없습니다.");
                return;
            }

            FacilityDoor[] allDoors = Object.FindObjectsByType<FacilityDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            SerializedObject so = new SerializedObject(manager);

            SerializedProperty anomProp = so.FindProperty("facilityAnomalies");
            anomProp.ClearArray();
            for (int i = 0; i < allAnomalies.Count; i++)
            {
                anomProp.InsertArrayElementAtIndex(i);
                anomProp.GetArrayElementAtIndex(i).objectReferenceValue = allAnomalies[i];
            }

            SerializedProperty doorProp = so.FindProperty("facilityDoors");
            if (doorProp != null)
            {
                doorProp.ClearArray();
                for (int i = 0; i < allDoors.Length; i++)
                {
                    doorProp.InsertArrayElementAtIndex(i);
                    doorProp.GetArrayElementAtIndex(i).objectReferenceValue = allDoors[i];
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(manager);
        }

        // =========================================================
        // 내부 구현 — Day 1~5 초안 데이터 (총 52문항 + 선택지별 꼬리질문)
        // =========================================================
        private static void SetupAllShiftAssets()
        {
            // DAY 01 — 이상 3개(신규 3) / 7문항 + 꼬리질문
            var d1Sleep = Personal("Q2. 근무 시작 전 확인합니다. 지금 잠이 옵니까?",
                "조금 졸립니다", "정신이 맑습니다", "이미 한참 못 잤습니다", "DAY1_SLEEPY");
            d1Sleep.followUpForA = FollowUp("눈을 감았을 때 이상한 소리가 들린 적 있습니까?",
                "있었습니다", "없었습니다", "기억나지 않습니다",
                "그 소리는 보통 두 번째 밤부터 또렷해집니다.", "피로 탓이면 좋겠군요.", "잘 기억해 두십시오.");
            d1Sleep.followUpForB = FollowUp("새벽 2시에 지나치게 맑군요. 며칠째입니까?",
                "오늘이 처음입니다", "며칠 됐습니다", "세지 않았습니다",
                "알겠습니다. 정상 범위입니다.", "정확히 기록해 두겠습니다.", "시간 감각을 잃기 시작하신 모양입니다.");
            d1Sleep.followUpForC = FollowUp("그럼 아까 본 것이 진짜라고 확신하십니까?",
                "확신합니다", "조금 헷갈립니다", "모르겠습니다",
                "자신감을 가지시길 바랍니다.", "헷갈린다면 다시 찍어 오십시오.", "관측자의 불확신은 기록에 남습니다.");

            var d1Meal = Personal("Q4. 근무 전에 식사나 카페인은 챙기셨습니까?",
                "밥을 먹었습니다", "커피만 마셨습니다", "아무것도 못 먹었습니다", "DAY1_MEAL");
            d1Meal.followUpForB = FollowUp("방금 쓰던 컵이 어디 있었는지 정확히 기억하십니까?",
                "책상 오른쪽에 있었습니다", "모르겠습니다", "",
                "내일도 그 자리에 있는지 확인해 보십시오.", "익숙한 물건일수록 사라져도 늦게 알아차립니다.", "");
            d1Meal.followUpForC = FollowUp("빈속이면 헛것이 잘 보인다고들 하죠. 괜찮겠습니까?",
                "괜찮습니다", "조금 어지럽습니다", "",
                "무리는 하지 마십시오.", "화면에서 눈을 잠시 떼어도 됩니다.", "");

            var d1Alone = Personal("Q7. 오늘 밤, 이 시설에 혼자 근무하는 게 맞습니까?",
                "누군가 있는 것 같습니다", "네, 혼자입니다", "모르겠습니다", "DAY1_ALONE");
            d1Alone.followUpForA = FollowUp("누구라고 생각하십니까?",
                "다른 직원일 겁니다", "방금 카메라에 잡힌 것", "모르겠습니다",
                "야간 교대 명단엔 당신 이름뿐입니다.", "카메라는 없는 걸 찍지 않습니다.", "조금 더 주의 깊게 보십시오.");
            d1Alone.followUpForB = FollowUp("정말 그렇게 생각합니까?",
                "네, 확실합니다", "아닐 수도 있겠습니다", "확인해 보겠습니다",
                "확신하는 태도, 기록해 두겠습니다.", "늦게 깨달으셨군요.", "뒤쪽 문은 잠겨 있지 않습니다.",
                uneasyGlitch: true, scare: false);
            d1Alone.followUpForC = FollowUp("모르는 채로 여기 앉아 계신 겁니까?",
                "어쩔 수 없습니다", "그냥 기분 탓입니다", "",
                "좋습니다. 근무를 계속하십시오.", "기분 탓으로 넘기기엔 기록이 너무 선명합니다.", "");

            ApplyShiftAsset("Shift_01", 1, "DAY 01", "근무 개시", "02:00 AM",
                "시설 야간 관측을 시작합니다.\n이상 징후를 캠코더로 3초간 녹화한 뒤 단말기에 보고하십시오.",
                new[] { "ZONE A DOOR", "NORTH WING DOOR", "ZONE C DOOR", "ZONE D DOOR", "ZONE E DOOR" }, 3.5f,
                new[] { "ANM_CORRIDOR_CONE", "ANM_ZONEB_CHAIR", "ANM_OFFICE_PAPERS" },
                new[]
                {
                    Obs("Q1. 중앙 복도에 있어야 할 붉은 소화기가 사라졌습니까?", "ANM_CORRIDOR_CONE", true),
                    d1Sleep,
                    Obs("Q3. 구역 B 바닥에 벽을 바라보는 낡은 나무 의자가 있었습니까?", "ANM_ZONEB_CHAIR", true),
                    d1Meal,
                    Obs("Q5. 관리실 책상 위 서류가 사라지고 바닥에 떨어져 있었습니까?", "ANM_OFFICE_PAPERS", true),
                    Obs("Q6. 중앙 복도나 구역 B에 회색 테이프가 붙은 검은 상자가 있었습니까?", "ANM_CORRIDOR_BOX", false),
                    d1Alone
                });

            // DAY 02 — 이상 4개(전부 신규 4!) / 9문항 + 꼬리질문
            var d2Light = Personal("Q5. 지금 당신이 앉아 있는 곳의 불은 켜져 있습니까?",
                "켜져 있습니다", "꺼져 있습니다", "스탠드만 켜져 있습니다", "DAY2_ROOMLIGHT");
            d2Light.followUpForA = FollowUp("그런데 화면 속 그림자는 왜 두 개입니까?",
                "내 그림자일 겁니다", "확인하기 싫습니다", "",
                "조명 하나에 그림자는 하나만 생깁니다.", "보지 않아도 사라지진 않습니다.", "");
            d2Light.followUpForB = FollowUp("어둠 속에서 모니터 빛이 얼굴을 비추고 있군요. 무섭지 않습니까?",
                "괜찮습니다", "조금 무섭습니다", "",
                "침착한 편이시군요.", "불을 켜 두는 편이 나을지도 모릅니다.", "");
            d2Light.followUpForC = FollowUp("빛이 닿지 않는 등 뒤가 신경 쓰이지 않습니까?",
                "신경 쓰입니다", "신경 안 씁니다", "",
                "아직은 아무것도 없습니다. 아마도요.", "무감각한 것도 방법은 됩니다.", "");

            var d2Sound = Personal("Q9. 방금 등 뒤 철문 쪽에서 무슨 소리가 들렸습니까?",
                "문 두드리는 소리", "발소리", "아무것도 안 들림", "DAY2_SOUND", BehindSoundCue.Knock);
            d2Sound.followUpForA = FollowUp("문을 열어 줄 생각입니까?",
                "아니오", "확인만 해 보겠습니다", "",
                "현명한 판단입니다.", "열었을 때 아무도 없으면 더 이상한 겁니다.", "");
            d2Sound.followUpForB = FollowUp("그 발소리는 바깥쪽이었습니까, 안쪽이었습니까?",
                "바깥쪽입니다", "안쪽 같습니다", "모르겠습니다",
                "다행이군요. 아직은.", "방금 관측실 문은 잠겨 있었습니까?", "다음번엔 조금 더 가까이 들릴 겁니다.", scare: true);
            d2Sound.followUpForC = FollowUp("정말 아무것도 안 들렸습니까?",
                "안 들렸습니다", "듣기 싫었습니다", "",
                "청력 기록에 정상으로 남겼습니다.", "무시한다고 조용해지진 않습니다.", "");

            ApplyShiftAsset("Shift_02", 2, "DAY 02", "잔향", "02:35 AM",
                "구역 A 출입 권한이 활성화되었습니다.\n훼손 흔적이나 사라진 비품을 발견하면 즉시 기록하십시오.",
                new[] { "NORTH WING DOOR", "ZONE C DOOR", "ZONE D DOOR", "ZONE E DOOR" }, 3.0f,
                new[] { "ANM_ZONEA_SCRATCH", "ANM_OFFICE_MUG", "ANM_CORRIDOR_BOX", "ANM_ZONEA_PANEL_OPEN" },
                new[]
                {
                    Obs("Q1. 구역 A 북쪽 벽면에서 4줄로 긁힌 자국을 촬영했습니까?", "ANM_ZONEA_SCRATCH", true),
                    Personal("Q2. 어제보다 눈이 피곤하거나 화면이 흐릿합니까?", "조금 침침합니다", "괜찮습니다", "빛이 따갑습니다", "DAY2_EYES"),
                    Obs("Q3. 관리실 책상 위의 머그컵이 사라지고 자국만 남았습니까?", "ANM_OFFICE_MUG", true),
                    Obs("Q4. 중앙 복도의 붉은 소화기가 오늘도 사라져 있었습니까?", "ANM_CORRIDOR_CONE", false),
                    d2Light,
                    Obs("Q6. 중앙 복도 한가운데에 회색 테이프가 붙은 검은 상자가 있었습니까?", "ANM_CORRIDOR_BOX", true),
                    Obs("Q7. 구역 A 서쪽 벽의 배전반 중 하나가 열려 붉게 빛났습니까?", "ANM_ZONEA_PANEL_OPEN", true),
                    Obs("Q8. 구역 B 바닥에 벽을 향한 낡은 나무 의자가 다시 놓여 있었습니까?", "ANM_ZONEB_CHAIR", false),
                    d2Sound
                });

            // DAY 03 — 이상 4개(전부 신규 / 소화기 이동 변형 1) / 10문항 + 꼬리질문
            var d3SleepCheck = Personal("Q4. 첫날에 당신은 \"{DAY1_SLEEPY}\"라고 답했습니다. 지금은 어떻습니까?",
                "더 졸려졌습니다", "잠이 확 깼습니다", "기억이 잘 안 납니다", "DAY3_SLEEP_CHECK");
            d3SleepCheck.followUpForA = FollowUp("여기서 잠들지 않는 편이 좋을 겁니다. 버틸 수 있습니까?",
                "버틸 수 있습니다", "잠깐만 눈 붙이고 싶습니다", "",
                "기록했습니다. 졸음이 오면 카메라를 드십시오.", "잠든 사이에도 녹화는 돌아갑니다.", "");
            d3SleepCheck.followUpForB = FollowUp("무엇 때문에 깨신 겁니까?",
                "아까 본 형체 때문에", "분위기가 이상해서", "잘 모르겠습니다",
                "그 형체는 어제까진 없었습니다.", "당신만 그렇게 느끼는 게 아닙니다.", "이제부터가 본론입니다.");
            d3SleepCheck.followUpForC = FollowUp("이틀 전 대답이 기억나지 않는 건 정상입니까?",
                "피곤해서 그렇습니다", "조금 이상합니다", "",
                "그렇게 생각하기로 하겠습니다.", "저희 로그에는 전부 남아 있습니다.", "");

            var d3Call = Personal("Q8. 누군가 화면 너머에서 당신 이름을 부른다면 돌아보겠습니까?",
                "바로 돌아본다", "한 번 더 듣고 본다", "절대 돌아보지 않는다", "DAY3_CALL");
            d3Call.followUpForA = FollowUp("그게 사람 목소리가 아니어도 돌아보겠습니까?",
                "그래도 돌아봅니다", "그땐 안 돌아봅니다", "",
                "호기심이 오래가지 못하길 바랍니다.", "목소리는 흉내 낼 수 있습니다.", "");
            d3Call.followUpForB = FollowUp("두 번째엔 훨씬 가까이서 들릴 텐데요.",
                "그래도 확인합니다", "그때 도망칩니다", "",
                "신중한 태도, 기록했습니다.", "문은 한 방향뿐입니다.", "");
            d3Call.followUpForC = FollowUp("그럼 등 뒤에 서 있는 게 사라지길 기다리시는 겁니까?",
                "네", "뒤에 아무도 없습니다", "",
                "기다린다고 물러서지 않습니다.", "그렇게 믿는 편이 편하시겠죠.", "");

            ApplyShiftAsset("Shift_03", 3, "DAY 03", "불일치", "03:15 AM",
                "북쪽 구역 통로 및 구역 C 잠금이 해제되었습니다.\n훼손된 기록과 관측창 너머 시야까지 빠짐없이 확인하십시오.",
                new[] { "ZONE D DOOR", "ZONE E DOOR" }, 2.4f,
                new[] { "ANM_ZONEC_FILES", "ANM_CORRIDOR_TEXT", "ANM_ZONE_B", "ANM_CORRIDOR_CONE_MOVED" },
                new[]
                {
                    Obs("Q1. 구역 C 자료 보관실에서 흩어진 서류와 '02:00 전원 퇴실' 메모를 촬영했습니까?", "ANM_ZONEC_FILES", true),
                    Personal("Q2. 지금 입이 마르거나 몸이 뻐근합니까?", "어깨가 무겁습니다", "손이 조금 차갑습니다", "아무 이상 없습니다", "DAY3_BODY"),
                    Obs("Q3. 중앙 복도 서쪽 벽의 표기가 '인원 : 2'로 바뀌어 있었습니까?", "ANM_CORRIDOR_TEXT", true),
                    d3SleepCheck,
                    Obs("Q5. 구역 B 관측창 너머에서 서 있는 형체를 촬영했습니까?", "ANM_ZONE_B", true),
                    Obs("Q6. 중앙 복도에 있어야 할 소화기가 북쪽 로비로 옮겨져 있었습니까?", "ANM_CORRIDOR_CONE_MOVED", true),
                    Obs("Q7. 복도 끝 붉은 비상등 아래에 인영이 서 있었습니까?", "ANM_CORRIDOR", false),
                    d3Call,
                    Obs("Q9. 구역 A 벽면에 4줄 스크래치 자국이 오늘도 남아 있었습니까?", "ANM_ZONEA_SCRATCH", false),
                    Personal("Q10. 방금 순찰 중 누군가 등 뒤를 따라온 기분이 들었습니까?", "분명히 느껴졌다", "기분 탓이다", "이미 방 안에 있는 것 같다", "DAY3_FOLLOW", BehindSoundCue.Footstep)
                });

            // DAY 04 — 이상 5개(신규 4 / 머그컵 전복 변형 1) / 12문항 + 꼬리질문 + 행동감지 + 변조사진
            var d4Door = Personal("Q2. 밤에 혼자 있을 때, 방문을 닫아두는 편입니까?",
                "반드시 닫아둔다", "조금 열어둔다", "신경 쓰지 않는다", "DAY4_DOORHABIT");
            d4Door.followUpForA = FollowUp("지금 그 문이 닫혀 있는지 직접 확인하셨습니까?",
                "방금 봤습니다", "확인하러 가기 싫습니다", "",
                "좋습니다. 그래도 한 번 더 보십시오.", "열려 있어도 모른 척하실 겁니까?", "");
            d4Door.followUpForB = FollowUp("누가 들어오라고 열어둔 겁니까?",
                "답답해서입니다", "누군가 열었을지도", "",
                "공기가 통하는 만큼 시선도 통합니다.", "문을 닫아두십시오. 지금이라도.", "");
            d4Door.followUpForC = FollowUp("방금 문틈을 무언가 지나간 것 같지 않습니까?",
                "착각입니다", "좀 무섭습니다", "",
                "그렇길 바랍니다.", "모니터 너머에서도 보였습니다.", "");

            var d4Breath = Personal("Q10. 방금 전 당신은 \"{DAY3_BODY}\"라고 했습니다. 지금 숨은 편안합니까?",
                "조금 가쁩니다", "평소와 같습니다", "기분이 이상합니다", "DAY4_BREATH");
            d4Breath.followUpForA = FollowUp("긴장해서입니까, 아니면 방 안 공기가 무거워서입니까?",
                "긴장해서입니다", "공기가 무겁습니다", "",
                "호흡을 천천히 고르십시오.", "좁은 공간일수록 다른 숨소리도 잘 들립니다.", "");
            d4Breath.followUpForB = FollowUp("거짓말을 하면 심박이 빨라지는 건 아십니까?",
                "거짓말 아닙니다", "조금 무섭습니다", "",
                "기록엔 있는 그대로 적겠습니다.", "솔직한 편이 낫습니다.", "");

            var d4Behind = LookBehind("Q11. 답변하기 전에, [3] 키로 잠시 뒤를 돌아봐 주시겠습니까?",
                "뒤를 확인했다", "돌아보지 않겠다");
            d4Behind.followUpForA = FollowUp("정말 아무것도 없었습니까, 아니면 못 본 겁니까?",
                "아무것도 없었습니다", "눈에 안 잡혔을 뿐입니다", "",
                "카메라 플래시를 믿지 마십시오.", "정확하게 보셨군요.", "");
            d4Behind.followUpForB = FollowUp("그 선택이 지금 당신을 지켜줄 것 같습니까?",
                "네", "모르겠습니다", "",
                "내일은 선택할 수 없을 겁니다.", "곧 알게 되실 겁니다.", "");

            ApplyShiftAsset("Shift_04", 4, "DAY 04", "침입", "04:00 AM",
                "구역 D 잠금이 해제되었습니다.\n구역 A에서 미확인 전자 노이즈가 감지되면 플래시로 확인하십시오.",
                new[] { "ZONE E DOOR" }, 1.8f,
                new[] { "ANM_ZONED_FIGURE", "ANM_ZONE_A", "ANM_CORRIDOR", "ANM_HUB_TWIN_CHAIRS", "ANM_OFFICE_MUG_SPILL" },
                new[]
                {
                    Obs("Q1. 구역 D 격리 서버실 안쪽 서버랙 사이의 형체를 촬영했습니까?", "ANM_ZONED_FIGURE", true),
                    d4Door,
                    Obs("Q3. 구역 A에서 플래시로 숨어 있던 형체를 비춰 촬영했습니까?", "ANM_ZONE_A", true),
                    Obs("Q4. 중앙 복도 끝 붉은 비상등 아래에 서 있는 인영을 촬영했습니까?", "ANM_CORRIDOR", true),
                    Personal("Q5. 늘 쓰던 컵이 말없이 사라지거나 엎어져 있다면 기분이 어떻겠습니까?", "누가 건드린 것 같다", "그냥 치우고 만다", "바로 자리를 뜬다", "DAY4_CUP"),
                    Obs("Q6. 북쪽 로비 한가운데에 서로 마주 보는 의자 두 개가 놓여 있었습니까?", "ANM_HUB_TWIN_CHAIRS", true),
                    Obs("Q7. 관리실 책상의 머그컵이 넘어져 검은 액체가 번져 있었습니까?", "ANM_OFFICE_MUG_SPILL", true),
                    Obs("Q8. 구역 C 자료 보관실에 '02:00 전원 퇴실' 메모와 흩어진 서류가 남아 있었습니까?", "ANM_ZONEC_FILES", false),
                    Obs("Q9. 중앙 복도 서쪽 벽에 '인원 : 2' 표기가 다시 나타나 있었습니까?", "ANM_CORRIDOR_TEXT", false),
                    d4Breath,
                    d4Behind,
                    Personal("Q12. 1일차에 당신이 직접 제출한 이 사진, 그때도 이렇게 보였습니까?", "분명히 달랐다", "원래 이랬다", "", "DAY4_PHOTO", BehindSoundCue.None, true)
                });

            // DAY 05 — 이상 6개(신규 4 / 숫자 변형 1 / 의도적 동일 재등장 1: ZONE_B) / 14문항 + 꼬리질문
            var d5Leave = Personal("Q2. 지금 당장 자리에서 일어나고 싶습니까?",
                "예, 끝내고 싶습니다", "아직 괜찮습니다", "다리가 안 움직일 것 같습니다", "DAY5_LEAVE");
            d5Leave.followUpForA = FollowUp("화면이 꺼진 뒤에도 여기 혼자라고 믿으십니까?",
                "네", "아니오", "",
                "나가서도 뒤를 조심하십시오.", "그 믿음만 남았군요.", "");
            d5Leave.followUpForB = FollowUp("꽤 오래 앉아 계시는군요. 누가 붙잡고 있습니까?",
                "아무도 없습니다", "모르겠습니다", "",
                "알겠습니다. 마지막 문항까지 진행하십시오.", "이미 의자 뒤에 서 있을지도 모릅니다.", "");
            d5Leave.followUpForC = FollowUp("그건 당신만의 착각이 아닐 수도 있습니다. 괜찮습니까?",
                "진행하겠습니다", "끝내고 싶습니다", "",
                "남은 기록을 마저 작성하십시오.", "마지막 응답까지 남겨야 종료됩니다.", "");

            var d5Name = Personal("Q11. 방금 누군가 당신 이름을 낮게 불렀습니까?",
                "들었습니다", "못 들었습니다", "내 이름이 기억나지 않습니다", "DAY5_NAME");
            d5Name.followUpForA = FollowUp("대답하지 않으셨죠?",
                "대답 안 했습니다", "나도 모르게 대답했습니다", "",
                "잘하셨습니다. 절대 반응하지 마십시오.", "이제 당신 쪽으로 더 가까이 올 겁니다.", "", scare: true);
            d5Name.followUpForB = FollowUp("다음엔 더 가까운 곳에서 부를 겁니다. 준비되셨습니까?",
                "네", "아니오", "",
                "마지막 질문으로 넘어갑니다.", "준비는 필요 없을지도 모릅니다.", "");
            d5Name.followUpForC = FollowUp("그럼 이제 다른 이름을 써도 되겠군요.",
                "무슨 소리입니까", "그만하십시오", "",
                "관측 기록이 갱신되었습니다.", "이제 거의 끝났습니다.", "", scare: true);

            var d5Recall1 = Personal("Q13. 1일차에 당신은 \"{DAY1_ALONE}\"이라고 답했습니다. 지금도 같은 생각입니까?",
                "그렇다", "아니다, 혼자였던 적이 없다", "", "DAY5_RECALL1");
            d5Recall1.followUpForA = FollowUp("여전히 그렇게 생각하십니까?",
                "그래도 혼자입니다", "이제 확신이 없습니다", "",
                "당신의 고집, 마지막까지 기록했습니다.", "복도 벽의 숫자를 다시 떠올려 보십시오.", "");
            d5Recall1.followUpForB = FollowUp("언제부터 혼자였던 적이 없다고 느끼셨습니까?",
                "첫날부터", "형체를 본 순간부터", "지금 이 순간부터",
                "그때부터 계속 지켜보고 있었습니다.", "눈에 보였을 뿐, 그 전에도 있었습니다.", "이제서야 눈치채셨군요.", scare: true);

            ApplyShiftAsset("Shift_05", 5, "DAY 05", "최종 기록", "04:50 AM",
                "구역 E 봉인이 해제되었습니다.\n관측실 내부까지 침입이 감지되었습니다. 마지막 기록을 남기십시오.",
                new string[0], 1.2f,
                new[] { "ANM_ZONEE_CORE", "ANM_OBSERVATION", "ANM_CORRIDOR_TEXT_3", "ANM_HUB_DRAG_MARKS", "ANM_ZONEC_OPEN_BOX", "ANM_ZONE_B" },
                new[]
                {
                    Obs("Q1. 최북단 구역 E 심층 제단 위의 형체를 촬영했습니까?", "ANM_ZONEE_CORE", true),
                    d5Leave,
                    Obs("Q3. 관측실 내부, 당신의 등 뒤 공간에 침입한 형체를 촬영했습니까?", "ANM_OBSERVATION", true),
                    Obs("Q4. 중앙 복도 서쪽 벽 표기가 '인원 : 3'으로 늘어나 있었습니까?", "ANM_CORRIDOR_TEXT_3", true),
                    Personal("Q5. 2일차에 주변 불을 \"{DAY2_ROOMLIGHT}\"라고 했습니다. 지금도 같습니까?", "같습니다", "더 어두워진 것 같습니다", "대답하고 싶지 않습니다", "DAY5_LIGHT_RECALL"),
                    Obs("Q6. 북쪽 로비 바닥에 구역 E에서 이어지는 붉은 끌림 자국이 있었습니까?", "ANM_HUB_DRAG_MARKS", true),
                    Obs("Q7. 구역 C 자료 보관실에 뒤집힌 검은 상자와 흩어진 종이가 있었습니까?", "ANM_ZONEC_OPEN_BOX", true),
                    Obs("Q8. 관리실 책상의 머그컵이 넘어져 검은 액체가 번져 있었습니까?", "ANM_OFFICE_MUG_SPILL", false),
                    Obs("Q9. 구역 B 관측창 너머, 3일차와 같은 자리에 형체가 다시 나타났습니까?", "ANM_ZONE_B", true),
                    Obs("Q10. 구역 A 서쪽 벽의 배전반 문이 열려 붉게 빛나고 있었습니까?", "ANM_ZONEA_PANEL_OPEN", false),
                    d5Name,
                    Personal("Q12. 첫날에 \"{DAY1_MEAL}\"라고 답했습니다. 집에 돌아갈 수 있다고 보십니까?", "돌아갈 수 있습니다", "모르겠습니다", "왜 그런 걸 묻습니까", "DAY5_MEAL_RECALL"),
                    d5Recall1,
                    Personal("Q14. 2일차 기록: \"{DAY2_SOUND}\". 그 소리, 지금도 들립니까?", "지금도 들린다", "들리지 않는다", "", "DAY5_RECALL2", BehindSoundCue.Knock)
                });
        }

        private static SurveyFollowUp FollowUp(
            string prompt, string cA, string cB, string cC,
            string rA, string rB, string rC,
            bool uneasyGlitch = true, bool scare = false, BehindSoundCue cue = BehindSoundCue.None, string key = "")
        {
            return new SurveyFollowUp
            {
                promptText = prompt,
                choiceA = cA,
                choiceB = cB,
                choiceC = cC,
                reactionA = rA,
                reactionB = rB,
                reactionC = rC,
                triggerUneasyGlitch = uneasyGlitch,
                behindSoundCue = cue,
                scareOnPick = scare,
                followUpAnswerKey = key
            };
        }

        private static void ApplyShiftAsset(
            string assetName, int num, string title, string sub, string time, string briefing,
            string[] lockedDoors, float lightIntensity, string[] activeIds, SurveyQuestionData[] questions)
        {
            string path = $"{DataFolder}/{assetName}.asset";
            ShiftData data = AssetDatabase.LoadAssetAtPath<ShiftData>(path);
            if (data == null)
            {
                Debug.LogWarning($"[DayContentSetupTool] {path} 파일을 찾지 못해 건너뛰었습니다.");
                return;
            }

            data.shiftNumber = num;
            data.shiftTitle = title;
            data.daySubtitle = sub;
            data.timeLabel = time;
            data.briefingText = briefing;
            data.lockedDoorNames = new List<string>(lockedDoors);
            data.observationLightIntensity = lightIntensity;
            data.activeAnomalyIds = new List<string>(activeIds);
            data.questions = new List<SurveyQuestionData>(questions);

            EditorUtility.SetDirty(data);
        }

        private static SurveyQuestionData Obs(string text, string id, bool exists)
        {
            return new SurveyQuestionData
            {
                questionType = SurveyQuestionType.Observation,
                questionText = text,
                targetAnomalyId = id,
                anomalyExistsInShift = exists
            };
        }

        private static SurveyQuestionData Personal(
            string text, string a, string b, string c, string key,
            BehindSoundCue cue = BehindSoundCue.None, bool corruptedPhoto = false)
        {
            return new SurveyQuestionData
            {
                questionType = SurveyQuestionType.PersonalChoice,
                questionText = text,
                choiceA = a,
                choiceB = b,
                choiceC = c,
                answerKey = key,
                behindSoundCue = cue,
                showCorruptedPastPhoto = corruptedPhoto
            };
        }

        private static SurveyQuestionData LookBehind(string text, string a, string b)
        {
            return new SurveyQuestionData
            {
                questionType = SurveyQuestionType.LookBehindCheck,
                questionText = text,
                choiceA = a,
                choiceB = b,
                choiceC = ""
            };
        }

        private static void MarkDirtyAndSaveAssets()
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Transform CreateGroup(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void CreateBlock(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
        }

        private static void CreateFacilityDoor(
            string pivotName, string doorLabel, Transform parent,
            Vector3 pivotPos, float yRot, float openAngle, Material doorMat)
        {
            GameObject pivot = new GameObject(pivotName);
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = pivotPos;
            pivot.transform.eulerAngles = new Vector3(0f, yRot, 0f);

            FacilityDoor door = pivot.AddComponent<FacilityDoor>();
            SerializedObject so = new SerializedObject(door);
            so.FindProperty("doorName").stringValue = doorLabel;
            so.FindProperty("openAngle").floatValue = openAngle;
            so.FindProperty("openSpeed").floatValue = 6f;
            so.FindProperty("isLocked").boolValue = false;
            so.ApplyModifiedProperties();

            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.name = "DoorMesh";
            mesh.layer = InteractableLayer;
            mesh.transform.SetParent(pivot.transform, false);
            mesh.transform.localPosition = new Vector3(1f, 1.25f, 0f);
            mesh.transform.localScale = new Vector3(2f, 2.5f, 0.12f);
            MeshRenderer mr = mesh.GetComponent<MeshRenderer>();
            if (mr != null && doorMat != null) mr.sharedMaterial = doorMat;
        }

        private static void CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.Soft;
        }

        private static void CreateWallSign(string name, Transform parent, Vector3 pos, Vector3 euler, string text, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.eulerAngles = euler;
            CreateWorldText(go.transform, "SignText", text, 1.9f, color, new Vector2(2.8f, 0.5f));
        }

        private static GameObject CreateWorldText(Transform parent, string name, string content, float fontSize, Color color, Vector2 sizeDelta)
        {
            GameObject textObj = new GameObject(name);
            textObj.transform.SetParent(parent, false);
            TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.rectTransform.sizeDelta = sizeDelta;

            string fontPath = AssetDatabase.GUIDToAssetPath(PretendardFontGuid);
            if (!string.IsNullOrEmpty(fontPath))
            {
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
                if (font != null) tmp.font = font;
            }
            return textObj;
        }

        private static GameObject RecreateRoot(string name, Vector3 pos)
        {
            GameObject old = FindInSceneIncludingInactive(name);
            if (old != null) Object.DestroyImmediate(old);

            GameObject go = new GameObject(name);
            go.transform.position = pos;
            return go;
        }

        private static GameObject FindInSceneIncludingInactive(string targetName)
        {
            Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == targetName) return all[i].gameObject;
            }
            return null;
        }

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;

            if (!keepCollider)
            {
                Collider col = part.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }

            MeshRenderer mr = part.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return part;
        }

        private static Transform CreateDetectionPoint(Transform parent, Vector3 localPos)
        {
            GameObject dp = new GameObject("DetectionPoint");
            dp.transform.SetParent(parent, false);
            dp.transform.localPosition = localPos;
            return dp.transform;
        }

        private static void ConfigureAnomalyTarget(
            GameObject go, string id, string displayName, Transform detectionPoint,
            float maxDist, float reqTime, float glitch, GameObject hideNormalObj, bool disappearOnRecord)
        {
            AnomalyTarget target = go.AddComponent<AnomalyTarget>();
            SerializedObject so = new SerializedObject(target);
            so.FindProperty("anomalyId").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("detectionPoint").objectReferenceValue = detectionPoint;
            so.FindProperty("maxRecordDistance").floatValue = maxDist;
            so.FindProperty("requiredRecordTime").floatValue = reqTime;
            so.FindProperty("glitchProximityIntensity").floatValue = glitch;

            SerializedProperty hideProp = so.FindProperty("hideWhenActiveObject");
            if (hideProp != null) hideProp.objectReferenceValue = hideNormalObj;

            SerializedProperty vanishProp = so.FindProperty("disappearOnRecord");
            if (vanishProp != null) vanishProp.boolValue = disappearOnRecord;

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private static Material LoadMatByGuid(string guid)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static Material GetOrCreateMaterial(string matName, Color color, float smoothness = 0.1f, bool forceUpdateColor = false)
        {
            string path = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
            {
                if (forceUpdateColor)
                {
                    mat.color = color;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                    EditorUtility.SetDirty(mat);
                }
                return mat;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif