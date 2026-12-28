#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using RecVerify.Core;
using RecVerify.Player;
using RecVerify.VFX;

namespace RecVerify.EditorTools
{
    /// <summary>
    /// [Editor 전용 파이프라인 도구 — 실제 빌드에는 포함되지 않음]
    /// 기존 CCTV_Cam_Corridor의 RenderTexture 설정을 재사용해
    /// 확장 구역 카메라(CAM-02~07), 오버레이 UI, CCTVChannelSwitcher 참조를 자동 배치한다.
    /// 생성 이후 각 카메라의 각도·FOV·글리치 강도는 Inspector에서 직접 튜닝한다.
    /// </summary>
    public static class CCTVSetupTool
    {
        private const string PretendardFontGuid = "075cca1073559ef46956c7e80675bb60";

        private struct CameraSpec
        {
            public string objName;
            public string code;
            public string location;
            public Vector3 pos;
            public Vector3 lookAt;
            public float fov;
        }

        [MenuItem("REC-VERIFY/5. [CCTV] 확장 구역 카메라(CAM-02~07) & 채널 UI 자동 세팅")]
        public static void SetupMultiCCTV()
        {
            GameObject cam01Obj = FindInSceneIncludingInactive("CCTV_Cam_Corridor");
            Camera cam01 = cam01Obj != null ? cam01Obj.GetComponent<Camera>() : null;
            if (cam01 == null || cam01.targetTexture == null)
            {
                EditorUtility.DisplayDialog(
                    "CCTV 설정 중단",
                    "씬에서 CCTV_Cam_Corridor 또는 연결된 RenderTexture를 찾을 수 없습니다.",
                    "확인");
                return;
            }

            if (FindInSceneIncludingInactive("CCTV_Cameras") != null)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "CCTV 재생성 확인",
                    "이미 CCTV_Cameras 그룹이 있습니다.\n다시 실행하면 CAM-02~07의 수동 회전/FOV 조정이 기본값으로 초기화됩니다. 계속할까요?",
                    "재생성", "취소");
                if (!ok) return;
            }

            RenderTexture sharedRT = cam01.targetTexture;
            CameraSpec[] specs =
            {
                new CameraSpec { objName = "CCTV_Cam_ZoneA",    code = "CAM-02", location = "구역 A 전기실",      pos = new Vector3(-2.25f, 3.05f, 9.55f),  lookAt = new Vector3(-5.4f, 1.35f, 13.8f), fov = 68f },
                new CameraSpec { objName = "CCTV_Cam_ZoneB",    code = "CAM-03", location = "구역 B 관측 구역",   pos = new Vector3(2.35f, 3.05f, 9.55f),   lookAt = new Vector3(4.8f, 1.25f, 12.8f),  fov = 70f },
                new CameraSpec { objName = "CCTV_Cam_HubNorth", code = "CAM-04", location = "북쪽 로비",          pos = new Vector3(2.95f, 3.05f, 17.65f),  lookAt = new Vector3(-1.0f, 1.35f, 22.8f), fov = 70f },
                new CameraSpec { objName = "CCTV_Cam_ZoneC",    code = "CAM-05", location = "구역 C 자료 보관실", pos = new Vector3(-4.05f, 3.05f, 22.10f), lookAt = new Vector3(-10.2f, 1.35f, 21.0f), fov = 68f },
                new CameraSpec { objName = "CCTV_Cam_ZoneD",    code = "CAM-06", location = "구역 D 격리 서버실", pos = new Vector3(4.05f, 3.05f, 19.90f),  lookAt = new Vector3(9.4f, 1.35f, 21.2f),  fov = 68f },
                new CameraSpec { objName = "CCTV_Cam_ZoneE",    code = "CAM-07", location = "구역 E 금지 구역",   pos = new Vector3(-3.80f, 3.05f, 25.80f), lookAt = new Vector3(0.2f, 1.45f, 32.6f),  fov = 72f }
            };

            GameObject camRoot = RecreateRoot("CCTV_Cameras");
            Component srcUrpData = cam01.GetComponent("UniversalAdditionalCameraData");

            // CAM-01은 기존 오브젝트를 그대로 사용
            cam01Obj.SetActive(true);
            Camera[] allCameras = new Camera[specs.Length + 1];
            allCameras[0] = cam01;

            for (int i = 0; i < specs.Length; i++)
            {
                CameraSpec s = specs[i];
                GameObject go = new GameObject(s.objName);
                go.transform.SetParent(camRoot.transform, false);
                go.transform.position = s.pos;
                go.transform.LookAt(s.lookAt);

                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = s.fov;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 1000f;
                cam.depth = 0;
                cam.clearFlags = cam01.clearFlags;
                cam.backgroundColor = cam01.backgroundColor;
                cam.targetTexture = sharedRT;
                cam.enabled = false;

                if (srcUrpData != null)
                {
                    Component dstUrpData = go.AddComponent(srcUrpData.GetType());
                    SerializedObject uacSo = new SerializedObject(dstUrpData);
                    SerializedProperty ppProp = uacSo.FindProperty("m_RenderPostProcessing");
                    if (ppProp != null) ppProp.boolValue = true;
                    SerializedProperty aaProp = uacSo.FindProperty("m_Antialiasing");
                    if (aaProp != null) aaProp.intValue = 0;
                    uacSo.ApplyModifiedProperties();
                }

                // 에디터 화면 정리를 위해 기본은 CAM-01만 활성
                go.SetActive(false);
                allCameras[i + 1] = cam;
            }

            // CCTV 전용 오버레이 UI 생성
            BuildOverlayUI(out GameObject overlayPanel, out TextMeshProUGUI channelText);

            // CCTVManager & CCTVChannelSwitcher 연결
            GameObject managerObj = FindInSceneIncludingInactive("CCTVManager");
            if (managerObj == null) managerObj = new GameObject("CCTVManager");

            CCTVChannelSwitcher switcher = managerObj.GetComponent<CCTVChannelSwitcher>();
            if (switcher == null) switcher = managerObj.AddComponent<CCTVChannelSwitcher>();

            SerializedObject so = new SerializedObject(switcher);
            so.FindProperty("officeViewController").objectReferenceValue = Object.FindFirstObjectByType<OfficeViewController>();
            so.FindProperty("glitchController").objectReferenceValue = Object.FindFirstObjectByType<BodycamGlitchController>();
            so.FindProperty("sharedRenderTexture").objectReferenceValue = sharedRT;
            so.FindProperty("overlayPanel").objectReferenceValue = overlayPanel;
            so.FindProperty("channelText").objectReferenceValue = channelText;

            SerializedProperty listProp = so.FindProperty("channels");
            listProp.ClearArray();

            for (int i = 0; i < allCameras.Length; i++)
            {
                listProp.InsertArrayElementAtIndex(i);
                SerializedProperty elem = listProp.GetArrayElementAtIndex(i);

                if (i == 0)
                {
                    elem.FindPropertyRelative("channelCode").stringValue = "CAM-01";
                    elem.FindPropertyRelative("locationName").stringValue = "중앙 복도";
                    elem.FindPropertyRelative("camera").objectReferenceValue = allCameras[0];
                    elem.FindPropertyRelative("manageFps").boolValue = false;
                }
                else
                {
                    CameraSpec s = specs[i - 1];
                    elem.FindPropertyRelative("channelCode").stringValue = s.code;
                    elem.FindPropertyRelative("locationName").stringValue = s.location;
                    elem.FindPropertyRelative("camera").objectReferenceValue = allCameras[i];
                    elem.FindPropertyRelative("manageFps").boolValue = true;
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(switcher);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[REC-VERIFY] 멀티 CCTV(CAM-01~07) 및 오버레이 UI 세팅 완료. Ctrl + S로 씬을 저장하세요.");
            EditorUtility.DisplayDialog(
                "멀티 CCTV 세팅 완료",
                "1. CAM-02~07 카메라 6대 생성 (기존 CAM-01 RenderTexture 공유)\n2. CCTV 시점 전용 상단 채널 바 & 조작 힌트 생성\n3. CCTVManager(CCTVChannelSwitcher) 자동 연결 완료\n\n마지막으로 Ctrl + S로 씬을 저장해 주세요!",
                "확인");
        }

        private static void BuildOverlayUI(out GameObject overlayPanel, out TextMeshProUGUI channelText)
        {
            GameObject hudObj = FindInSceneIncludingInactive("HUD_Canvas");
            if (hudObj == null)
            {
                overlayPanel = null;
                channelText = null;
                Debug.LogWarning("[CCTVSetupTool] HUD_Canvas를 찾지 못해 오버레이 UI 생성을 건너뛰었습니다.");
                return;
            }

            GameObject old = FindInSceneIncludingInactive("CCTV_Overlay_Panel");
            if (old != null) Object.DestroyImmediate(old);

            overlayPanel = new GameObject("CCTV_Overlay_Panel", typeof(RectTransform));
            overlayPanel.transform.SetParent(hudObj.transform, false);
            RectTransform rootRect = overlayPanel.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // 전환/타이틀/일시정지 패널 바로 아래 계층에 배치
            GameObject anchorSibling = FindInSceneIncludingInactive("DayTransition_Panel")
                ?? FindInSceneIncludingInactive("Title_Panel");
            if (anchorSibling != null)
            {
                overlayPanel.transform.SetSiblingIndex(anchorSibling.transform.GetSiblingIndex());
            }

            // 상단 중앙 채널 바
            GameObject barObj = new GameObject("CCTV_ChannelBar", typeof(RectTransform), typeof(Image));
            barObj.transform.SetParent(overlayPanel.transform, false);
            RectTransform barRect = barObj.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.5f, 1f);
            barRect.anchorMax = new Vector2(0.5f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -44f);
            barRect.sizeDelta = new Vector2(620f, 54f);
            Image barImg = barObj.GetComponent<Image>();
            barImg.color = new Color(0.03f, 0.05f, 0.08f, 0.86f);
            barImg.raycastTarget = false;

            // 채널 텍스트
            GameObject textObj = new GameObject("CCTV_ChannelText", typeof(RectTransform));
            textObj.transform.SetParent(barObj.transform, false);
            channelText = textObj.AddComponent<TextMeshProUGUI>();
            channelText.text = "CAM-01  |  중앙 복도   <color=#7C9BBF>[1 / 7]</color>";
            channelText.fontSize = 23f;
            channelText.fontStyle = FontStyles.Bold;
            channelText.alignment = TextAlignmentOptions.Center;
            channelText.color = new Color(0.86f, 0.91f, 1f, 1f);
            channelText.raycastTarget = false;
            ApplyPretendard(channelText);
            RectTransform txtRect = channelText.rectTransform;
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            // 하단 독바 위 조작 힌트
            GameObject hintObj = new GameObject("CCTV_ControlsHint", typeof(RectTransform));
            hintObj.transform.SetParent(overlayPanel.transform, false);
            TextMeshProUGUI hintText = hintObj.AddComponent<TextMeshProUGUI>();
            hintText.text = "[마우스 휠 / A·D / ←·→] 카메라 채널 전환";
            hintText.fontSize = 18f;
            hintText.alignment = TextAlignmentOptions.Center;
            hintText.color = new Color(0.72f, 0.80f, 0.90f, 0.9f);
            hintText.raycastTarget = false;
            ApplyPretendard(hintText);
            RectTransform hintRect = hintText.rectTransform;
            hintRect.anchorMin = new Vector2(0.5f, 0f);
            hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 108f);
            hintRect.sizeDelta = new Vector2(640f, 34f);

            overlayPanel.SetActive(false);
        }

        private static void ApplyPretendard(TextMeshProUGUI tmp)
        {
            string fontPath = AssetDatabase.GUIDToAssetPath(PretendardFontGuid);
            if (string.IsNullOrEmpty(fontPath)) return;
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            if (font != null) tmp.font = font;
        }

        private static GameObject RecreateRoot(string name)
        {
            GameObject old = FindInSceneIncludingInactive(name);
            if (old != null) Object.DestroyImmediate(old);
            return new GameObject(name);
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
    }
}
#endif