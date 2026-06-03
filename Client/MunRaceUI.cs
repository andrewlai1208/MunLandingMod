using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Text;

namespace MunRaceManager
{
    // ==========================================
    // 1. 前端 UI 儀表板常駐模組
    // ==========================================
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class MunRaceUI : MonoBehaviour
    {
        private Rect windowRect = new Rect(20, 150, 260, 220);
        private int windowID = 9991;

        public static bool isRaceStarted = false;
        public static string currentStatus = "🚀 準備發射...";
        public static float launchCost = 0;
        public static double timeElapsed = 0;
        public static double currentEstimatedScore = 10000;
        public static double startTime = 0;

        // 全域狀態紀錄
        public static bool isMunLanded = false;

        void Start()
        {
            if (!isRaceStarted)
            {
                Vessel activeVessel = FlightGlobals.ActiveVessel;
                if (activeVessel != null)
                {
                    isRaceStarted = true;
                    startTime = Planetarium.GetUniversalTime();
                    
                    if (activeVessel.parts != null)
                    {
                        foreach (Part p in activeVessel.parts)
                        {
                            if (p.partInfo != null) launchCost += p.partInfo.cost;
                        }
                    }
                }
            }
        }

        void Update()
        {
            if (isRaceStarted)
            {
                timeElapsed = Planetarium.GetUniversalTime() - startTime;

                double baseScore = 10000;
                double timeBonus = Mathf.Max(0, (float)(86400 - timeElapsed) * 0.1f);
                double costPenalty = launchCost * 0.05;
                currentEstimatedScore = baseScore + timeBonus - costPenalty;

                Vessel activeVessel = FlightGlobals.ActiveVessel;
                if (activeVessel != null)
                {
                    if (activeVessel.mainBody.bodyName == "Mun")
                    {
                        if (activeVessel.situation == Vessel.Situations.LANDED)
                        {
                            isMunLanded = true;
                            currentStatus = "🌕 已降落 Mün！任務過半，請準備返回！";
                        }
                        else
                        {
                            currentStatus = "🛰️ Mün 軌道飛行中";
                        }
                    }
                    else if (activeVessel.mainBody.bodyName == "Kerbin")
                    {
                        if (activeVessel.situation == Vessel.Situations.SUB_ORBITAL)
                            currentStatus = "☄️ 正在返回母星大氣層";
                        else if (activeVessel.situation == Vessel.Situations.ORBITING)
                            currentStatus = "🌍 Kerbin 本星軌道中";
                    }
                }
            }
        }

        void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            windowRect = GUILayout.Window(windowID, windowRect, DrawRaceWindow, "🏆 登月競賽實時儀表板");
        }

        void DrawRaceWindow(int windowID)
        {
            GUILayout.BeginVertical();

            GUILayout.Label($"<b>任務狀態:</b> {currentStatus}");
            GUILayout.Space(5);
            GUILayout.Label($"<b>火箭造價:</b> <color=yellow>{launchCost:N0} Funds</color>");

            int minutes = (int)(timeElapsed / 60);
            int seconds = (int)(timeElapsed % 60);
            GUILayout.Label($"<b>已用時間:</b> {minutes:D2}分 {seconds:D2}秒");

            GUILayout.Space(10);
            GUILayout.Box("", GUILayout.Height(2));
            GUILayout.Space(5);

            GUIStyle scoreStyle = new GUIStyle(GUI.skin.label);
            scoreStyle.alignment = TextAnchor.MiddleCenter;
            
            GUILayout.Label("<b>🎯 當前預估得分</b>", scoreStyle);
            GUIStyle bigScoreStyle = new GUIStyle(scoreStyle) { fontSize = 22 };
            GUILayout.Label($"<color=#00ff00><b>{currentEstimatedScore:F0}</b></color>", bigScoreStyle);

            GUILayout.EndVertical();
            GUI.DragWindow();
        }
    }

    // ==========================================
    // 2. 後端資料監聽與網路自動上傳模組
    // ==========================================
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.SPACECENTER)]
    public class MunRaceScenario : ScenarioModule
    {
        public override void OnAwake()
        {
            base.OnAwake();
            GameEvents.onVesselRecovered.Add(OnVesselRecovered);
        }

        void OnDestroy()
        {
            GameEvents.onVesselRecovered.Remove(OnVesselRecovered);
        }

        private void OnVesselRecovered(ProtoVessel protoVessel, bool quick)
        {
            // 必須降落過 Mün 且比賽進行中，才算任務成功
            if (MunRaceUI.isRaceStarted && MunRaceUI.isMunLanded)
            {
                MunRaceUI.isRaceStarted = false; // 停止計時

                StartCoroutine(UploadResultRoutine(
                    MunRaceUI.currentEstimatedScore, 
                    MunRaceUI.timeElapsed, 
                    MunRaceUI.launchCost
                ));
            }
        }

        IEnumerator UploadResultRoutine(double score, double time, float cost)
        {
            string url = "http://127.0.0.1:5000/api/submit-score"; 

            // 安全獲取玩家名稱（使用當前存檔名稱）
            string playerName = HighLogic.SaveFolder;
            if (string.IsNullOrEmpty(playerName)) playerName = "未知選手";

            string json = $"{{\"player\":\"{playerName}\", \"score\":{score}, \"time\":{time}, \"cost\":{cost}}}";

            var request = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            ScreenMessages.PostScreenMessage("📡 正在將最終成績同步至大會中央伺服器...", 5f, ScreenMessageStyle.UPPER_CENTER);

            yield return request.SendWebRequest();

            // 修正：使用舊版 Unity 安全的網路錯誤判定寫法
            if (request.isNetworkError || request.isHttpError)
            {
                ScreenMessages.PostScreenMessage("❌ 上傳失敗！請勿關閉遊戲，並立即聯絡現場裁判！", 8f, ScreenMessageStyle.UPPER_CENTER);
            }
            else
            {
                ScreenMessages.PostScreenMessage("🎉 成績同步成功！請查看現場大螢幕排行榜！", 8f, ScreenMessageStyle.UPPER_CENTER);
            }
        }
    }
}