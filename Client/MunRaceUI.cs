using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MunRaceManager
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class MunRaceUI : MonoBehaviour
    {
        private Rect windowRect = new Rect(20, 150, 300, 340);
        private Rect loginRect; 
        private int windowID = 9991;
        private int loginWindowID = 9992;

        public static bool isLoggedIn = false;      
        public static string playerName = "";       
        public static bool isRaceStarted = false;
        public static bool isLaunched = false; 
        public static string currentStatus = "🚀 等待選手登入...";
        public static double startTime = 0;
        public static double timeElapsed = 0;

        public static float launchCost = 0;
        public static float liftoffWeight = 0f;
        public static int initialPartCount = 0;
        public static float munLandingWeight = 0f;

        public static bool isLEOAchieved = false;
        public static bool isMunLanded = false;
        public static bool isFlagPlanted = false;

        private const float BUDGET_TARGET = 500000f; 
        private const int PART_COUNT_TARGET = 40;    

        public static double currentEstimatedScore = 0;
        private static double syncTimer = 0.0; 

        // 🔥 【新增】專屬的強制洗白機制
        public static void ResetRaceState()
        {
            isLoggedIn = false;
            playerName = "";
            isRaceStarted = false;
            isLaunched = false;
            isLEOAchieved = false;
            isMunLanded = false;
            isFlagPlanted = false;
            liftoffWeight = 0f;
            initialPartCount = 0;
            launchCost = 0f;
            munLandingWeight = 0f;
            currentEstimatedScore = 0.0;
            timeElapsed = 0.0;
            syncTimer = 0.0;
            currentStatus = "🚀 等待選手登入...";
        }

        void Start()
        {
            loginRect = new Rect(Screen.width / 2f - 150f, Screen.height / 2f - 80f, 300f, 160f);

            Vessel activeVessel = FlightGlobals.ActiveVessel;
            if (activeVessel != null)
            {
                // 🔥 【核心修正】只要是 PRELAUNCH 或 任務時間為 0 (還沒起飛)，就觸發洗白！
                if (activeVessel.situation == Vessel.Situations.PRELAUNCH || activeVessel.missionTime <= 0.0)
                {
                    // 如果原本有玩家在名單上，送個訊號給後端撤下看板上的舊資料
                    if (isLoggedIn && !string.IsNullOrEmpty(playerName))
                    {
                        StartCoroutine(NotifyCancelRaceRoutine(playerName));
                    }
                    
                    ResetRaceState(); // 強制清空所有殘留分數與登入狀態
                }
            }
        }

        void OnDestroy()
        {
            GameEvents.onFlagPlant.Remove(OnFlagPlanted);
        }

        private void OnFlagPlanted(Vessel flag)
        {
            Vessel activeVessel = FlightGlobals.ActiveVessel;
            if (activeVessel != null && activeVessel.mainBody.bodyName == "Mun")
            {
                if (!isFlagPlanted)
                {
                    isFlagPlanted = true;
                    munLandingWeight = (float)activeVessel.totalMass;
                    currentStatus = "🌕 已成功在 Mün 插旗！解鎖重量效益！";
                }
            }
        }

        void Update()
        {
            if (isLoggedIn && isRaceStarted)
            {
                timeElapsed = Planetarium.GetUniversalTime() - startTime;
                Vessel activeVessel = FlightGlobals.ActiveVessel;

                if (activeVessel != null)
                {
                    if (!isLaunched && activeVessel.verticalSpeed > 1.0f)
                    {
                        isLaunched = true;
                        liftoffWeight = (float)activeVessel.totalMass;
                        initialPartCount = activeVessel.parts != null ? activeVessel.parts.Count : 0;
                        
                        launchCost = 0f;
                        if (activeVessel.parts != null)
                        {
                            foreach (Part p in activeVessel.parts)
                            {
                                if (p.partInfo != null) launchCost += p.partInfo.cost;
                            }
                        }
                        currentStatus = "🚀 火箭已離地升空！正在執行任務...";
                        StartCoroutine(NotifyStartRaceRoutine(playerName, launchCost, liftoffWeight, initialPartCount));
                    }

                    if (activeVessel.mainBody.bodyName == "Kerbin")
                    {
                        if (activeVessel.orbit.PeA > 80000 && activeVessel.orbit.ApA > 80000)
                        {
                            isLEOAchieved = true;
                            currentStatus = "🌍 已建立穩定 Kerbin 近地軌道";
                        }
                    }
                    
                    if (activeVessel.mainBody.bodyName == "Mun")
                    {
                        if (activeVessel.situation == Vessel.Situations.LANDED)
                        {
                            isMunLanded = true;
                            if (!isFlagPlanted) currentStatus = "🛰️ 已降落 Mün，請派小人出艙 (EVA) 插旗！";
                        }
                        else
                        {
                            currentStatus = "🛰️ Mün 軌道轉移中";
                        }
                    }
                    else if (activeVessel.mainBody.bodyName == "Kerbin" && isFlagPlanted)
                    {
                        currentStatus = "☄️ 正在返回母星大氣層";
                    }
                }

                CalculateScore();

                syncTimer += (double)Time.unscaledDeltaTime;
                if (syncTimer >= 3.0)
                {
                    syncTimer = 0.0;
                    StartCoroutine(SyncStatusRoutine(playerName));
                }
            }
        }

        private void CalculateScore()
        {
            double score = 0.0;
            score += 1000.0; 
            
            double budgetDiff = (double)BUDGET_TARGET - (double)launchCost;
            if (budgetDiff >= 0.0)
                score += Math.Floor(budgetDiff / 2500.0) * 50.0; 
            else
                score += Math.Floor(budgetDiff / 2500.0) * 75.0; 

            if (isLEOAchieved) score += 150.0;
            if (isFlagPlanted) score += 250.0;
            if (isFlagPlanted && liftoffWeight > 0f)
            {
                score += ((double)munLandingWeight / (double)liftoffWeight) * 1000.0;
            }

            if (isLaunched)
            {
                score += (double)(PART_COUNT_TARGET - initialPartCount) * 20.0;
            }

            currentEstimatedScore = score;
        }

        // 🔥 【新增】通知後端撤銷成績的協程
        IEnumerator NotifyCancelRaceRoutine(string player)
        {
            string url = "http://127.0.0.1:5000/api/cancel-race";
            string json = $"{{\"player\":\"{player}\"}}";
            var request = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();
        }

        IEnumerator NotifyStartRaceRoutine(string player, float cost, float weight, int parts)
        {
            string url = "http://127.0.0.1:5000/api/start-race";
            string json = $"{{\"player\":\"{player}\", \"cost\":{cost}, \"liftoff_weight\":{weight}, \"initial_parts\":{parts}}}";
            var request = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();
        }

        IEnumerator SyncStatusRoutine(string player)
        {
            string url = "http://127.0.0.1:5000/api/sync-status";
            string json = $"{{" +
                          $"\"player\":\"{player}\"," +
                          $"\"elapsed\":{timeElapsed}," +
                          $"\"status\":\"{currentStatus}\"," +
                          $"\"is_leo\":{(isLEOAchieved ? 1 : 0)}," +
                          $"\"is_mun\":{(isMunLanded ? 1 : 0)}," +
                          $"\"is_flag\":{(isFlagPlanted ? 1 : 0)}," +
                          $"\"mun_weight\":{munLandingWeight}," +
                          $"\"est_score\":{currentEstimatedScore}" +
                          $"}}";
            var request = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();
        }

        void OnGUI()
        {
            GUI.skin = HighLogic.Skin;

            if (!isLoggedIn)
            {
                loginRect = GUILayout.Window(loginWindowID, loginRect, DrawLoginWindow, "🚀 大會系統：選手登入");
            }
            else
            {
                windowRect = GUILayout.Window(windowID, windowRect, DrawRaceWindow, "🏆 KSP 性能競賽儀表板");
            }
        }

        void DrawLoginWindow(int windowID)
        {
            GUILayout.BeginVertical();
            GUILayout.Space(10);
            GUILayout.Label("請輸入您的參賽選手名稱：");
            playerName = GUILayout.TextField(playerName, 20);
            GUILayout.Space(15);
            
            if (GUILayout.Button("確認登入並準備發射", GUILayout.Height(40)))
            {
                if (!string.IsNullOrEmpty(playerName.Trim()))
                {
                    isLoggedIn = true;
                    isRaceStarted = true;
                    startTime = Planetarium.GetUniversalTime();
                    currentStatus = "🚀 準備發射，等待火箭點火升空...";
                    GameEvents.onFlagPlant.Add(OnFlagPlanted);
                }
            }
            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        void DrawRaceWindow(int windowID)
        {
            GUILayout.BeginVertical();
            GUILayout.Label($"<b>參賽選手:</b> <color=#38bdf8>{playerName}</color>"); 
            GUILayout.Label($"<b>狀態:</b> {currentStatus}");
            GUILayout.Label($"<b>造價:</b> <color=yellow>{launchCost:N0} / 500,000 Funds</color>");
            GUILayout.Label($"<b>起飛總重:</b> {(isLaunched ? liftoffWeight.ToString("F2") : "等待升空...")} 噸");
            GUILayout.Label($"<b>零件數量:</b> {(isLaunched ? initialPartCount.ToString() : "等待升空...")} / {PART_COUNT_TARGET} (PCT)");
            
            if (isFlagPlanted && liftoffWeight > 0f) {
                GUILayout.Label($"<b>登月重量:</b> {munLandingWeight:F2} 噸 (效率: {((munLandingWeight/liftoffWeight)*100f):F1}%)");
            }

            int minutes = (int)(timeElapsed / 60);
            int seconds = (int)(timeElapsed % 60);
            GUILayout.Label($"<b>任務耗時:</b> {minutes:D2}分 {seconds:D2}秒");

            GUILayout.Space(10);
            GUILayout.Box("", GUILayout.Height(2));
            
            GUIStyle scoreStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            GUILayout.Label("<b>🎯 當前預估總分 (未含結算)</b>", scoreStyle);
            GUIStyle bigScoreStyle = new GUIStyle(scoreStyle) { fontSize = 24 };
            GUILayout.Label($"<color=#00ff00><b>{currentEstimatedScore:F1} pts</b></color>", bigScoreStyle);

            GUILayout.EndVertical();
            GUI.DragWindow();
        }
    }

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
            if (MunRaceUI.isLoggedIn && MunRaceUI.isRaceStarted)
            {
                bool isKerbalSafe = true;
                List<ProtoCrewMember> crewList = protoVessel.GetVesselCrew();
                if (crewList != null)
                {
                    foreach (var crew in crewList)
                    {
                        if (crew.rosterStatus == ProtoCrewMember.RosterStatus.Dead || crew.rosterStatus == ProtoCrewMember.RosterStatus.Missing)
                        {
                            isKerbalSafe = false;
                        }
                    }
                }

                int debrisCount = 0;
                if (FlightGlobals.Vessels != null)
                {
                    foreach (Vessel v in FlightGlobals.Vessels)
                    {
                        if (v.vesselType == VesselType.Debris && v.DiscoveryInfo.Level == DiscoveryLevels.Owned)
                        {
                            debrisCount++;
                        }
                    }
                }

                MunRaceUI.isRaceStarted = false; 

                StartCoroutine(UploadResultRoutine(
                    MunRaceUI.playerName, 
                    MunRaceUI.launchCost,
                    MunRaceUI.liftoffWeight,
                    MunRaceUI.initialPartCount,
                    MunRaceUI.munLandingWeight,
                    MunRaceUI.isLEOAchieved,
                    isKerbalSafe,
                    debrisCount,
                    MunRaceUI.timeElapsed
                ));
            }
        }

        IEnumerator UploadResultRoutine(string player, float cost, float liftWt, int parts, float munWt, bool leo, bool safe, int debris, double time)
        {
            string url = "http://127.0.0.1:5000/api/submit-score"; 
            if (string.IsNullOrEmpty(player)) player = "未知選手";

            string json = $"{{" +
                          $"\"player\":\"{player}\"," +
                          $"\"cost\":{cost}," +
                          $"\"liftoff_weight\":{liftWt}," +
                          $"\"initial_parts\":{parts}," +
                          $"\"mun_weight\":{munWt}," +
                          $"\"is_leo\":{(leo ? 1 : 0)}," +
                          $"\"is_safe\":{(safe ? 1 : 0)}," +
                          $"\"debris_count\":{debris}," +
                          $"\"time\":{time}" +
                          $"}}";

            var request = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            ScreenMessages.PostScreenMessage("📡 正在與大會中央伺服器同步任務結果...", 5f, ScreenMessageStyle.UPPER_CENTER);
            yield return request.SendWebRequest();
        }
    }
}