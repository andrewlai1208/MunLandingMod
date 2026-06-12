from flask import Flask, request, jsonify, render_template_string
from flask_cors import CORS
import math

app = Flask(__name__)
CORS(app)

# 資料庫
leaderboard = []
active_players = {} 

BUDGET_TARGET = 500000.0
PART_COUNT_TARGET = 40

# ==========================================
# API 1: 接收選手起飛訊號
# ==========================================
@app.route('/api/start-race', methods=['POST'])
def start_race():
    data = request.json
    player = data.get('player', '未知選手')
    
    active_players[player] = {
        'player': player,
        'cost': data.get('cost', 0),
        'liftoff_weight': data.get('liftoff_weight', 0),
        'initial_parts': data.get('initial_parts', 0),
        'elapsed_time': 0,
        'status': "🚀 任務剛啟動...",
        'est_score': 0
    }
    print(f"🚀 偵測到選手 {player} 的火箭推上發射台，性能資料已登錄！")
    return jsonify({"status": "success"}), 200

# ==========================================
# API 1.5: 接收即時同步更新
# ==========================================
@app.route('/api/cancel-race', methods=['POST'])
def cancel_race():
    data = request.json
    player = data.get('player', '')
    
    # 只要收到撤銷訊號，就把該玩家從「進行中」看板刪除
    if player in active_players:
        del active_players[player]
        print(f"🔄 選手 {player} 已退回 VAB 或重新發射，取消前次任務紀錄。")
        
    return jsonify({"status": "success"}), 200

# ==========================================
# API 2: 接收結算數據並計算精準分數
# ==========================================
@app.route('/api/submit-score', methods=['POST'])
def submit_score():
    data = request.json
    player = data.get('player', '未知選手')
    
    cost = float(data.get('cost', 0))
    lift_wt = float(data.get('liftoff_weight', 1.0))
    parts = int(data.get('initial_parts', 0))
    mun_wt = float(data.get('mun_weight', 0))
    is_leo = bool(data.get('is_leo', 0) == 1)
    is_safe = bool(data.get('is_safe', 0) == 1)
    debris = int(data.get('debris_count', 0))
    time_used = round(float(data.get('time', 0)), 1)

    total_score = 0.0

    # 1. Budget Base 1000
    total_score += 1000.0
    budget_diff = BUDGET_TARGET - cost
    if budget_diff >= 0.0:
        total_score += float(math.floor(budget_diff / 2500.0) * 50.0)
    else:
        total_score += float(math.floor(budget_diff / 2500.0) * 75.0)

    # 2. LEO Milestone 
    if is_leo:
        total_score += 150.0

    # 3. Mun Landing & Flag 
    is_flag_planted = bool(mun_wt > 0.0)
    if is_flag_planted:
        total_score += 250.0

    # 4. Recover w/o Dead 
    if is_safe:
        total_score += 200.0

    # 5. Debris Deduct
    total_score += 300.0
    total_score -= float(debris * 50.0)

    # 6. Payload Efficiency
    if lift_wt > 0.0:
        payload_score = (mun_wt / lift_wt) * 1000.0
        total_score += payload_score

    # 7. Part Count Optimization
    part_score = float((PART_COUNT_TARGET - parts) * 20.0)
    total_score += part_score

    # 無論成敗，任務既然結束了，就先從「正在飛」的清單移出
    if player in active_players:
        del active_players[player]

    # 🔥 【修正 2】無情守門員：沒登月插旗，或是死人的，不配上榜！
    if is_flag_planted and is_safe:
        leaderboard.append({
            'player': player,
            'score': round(total_score, 1),
            'time': f"{int(time_used // 60)}分 {int(time_used % 60)}秒",
            'cost': cost,
            'efficiency': f"{(mun_wt / lift_wt)*100:.1f}%",
            'parts': parts,
            'debris': debris
        })
        leaderboard.sort(key=lambda x: x['score'], reverse=True)
        print(f"🎉 選手 {player} 成功完賽寫入榜單！最終得分: {round(total_score, 1)}")
    else:
        print(f"⚠️ 選手 {player} 任務失敗 (未插旗或乘員陣亡)，成績不予採計，已撤下看板。")
    
    return jsonify({"status": "success"}), 200
# ==========================================
# API 3: 大螢幕即時排行榜網頁
# ==========================================
@app.route('/leaderboard', methods=['GET'])
def show_leaderboard():
    for p in active_players.values():
        total_seconds = p.get('elapsed_time', 0)
        minutes = int(total_seconds // 60)
        seconds = int(total_seconds % 60)
        p['display_time'] = f"{minutes:02d}分 {seconds:02d}秒"

    html_template = """
    <!DOCTYPE html>
    <html>
    <head>
        <title>🏆 KSP Race to the Mün</title>
        <meta charset="utf-8">
        <meta http-equiv="refresh" content="3">
        <style>
            body { font-family: 'Segoe UI', sans-serif; background: #0f172a; color: #f8fafc; text-align: center; margin: 0; padding: 20px; }
            h1 { color: #38bdf8; font-size: 2.5em; text-shadow: 0 0 10px rgba(56, 189, 248, 0.5); }
            h2 { color: #cbd5e1; margin-top: 30px; border-bottom: 2px solid #334155; padding-bottom: 10px; display: inline-block; }
            .container { max-width: 1100px; margin: 0 auto; background: #1e293b; border-radius: 15px; box-shadow: 0 10px 30px rgba(0,0,0,0.5); padding: 20px; }
            table { width: 100%; border-collapse: collapse; margin-top: 15px; font-size: 1.05em; }
            th, td { padding: 12px; border-bottom: 1px solid #334155; }
            th { background-color: #0f172a; color: #94a3b8; }
            .active-row { background-color: rgba(56, 189, 248, 0.1); }
            .rank-1 { color: #fbbf24; font-weight: bold; font-size: 1.4em; }
            .rank-2 { color: #94a3b8; font-weight: bold; font-size: 1.2em; }
            .rank-3 { color: #b45309; font-weight: bold; font-size: 1.1em; }
            .score { color: #4ade80; font-weight: bold; }
        </style>
    </head>
    <body>
        <div class="container">
            <h1>🏆 KSP Race to the Mün</h1>
            
            <h2>🚀 進行中選手</h2>
            <table>
                <tr><th>選手名稱</th><th>造價</th><th>起飛重量</th><th>初始零件</th><th>任務耗時</th><th>即時狀態</th><th>預估得分</th></tr>
                {% for player in active_players.values() %}
                <tr class="active-row">
                    <td style="color:#38bdf8; font-weight:bold;">{{ player.player }}</td>
                    <td>{{ "{:,.0f}".format(player.cost) }} Funds</td>
                    <td>{{ "%.2f"|format(player.liftoff_weight) }} t</td>
                    <td>{{ player.initial_parts }} 個</td>
                    <td style="color:#fcd34d;">{{ player.display_time }}</td>
                    <td style="font-size:0.9em;">{{ player.status }}</td>
                    <td style="color:#ee5253; font-weight:bold;">{{ player.est_score }}</td>
                </tr>
                {% else %}
                <tr><td colspan="7" style="color:#64748b;">目前發射台上無火箭</td></tr>
                {% endfor %}
            </table>

            <h2>🏁 最終工程技術排行榜</h2>
            <table>
                <tr><th>名次</th><th>選手名稱</th><th>🎯 最終總得分</th><th>⏱️ 總耗時</th><th>💰 火箭造價</th><th>📦 載荷效率</th><th>🧱 零件數</th><th>♻️ 殘留垃圾</th></tr>
                {% for idx, entry in enumerate(lb) %}
                <tr>
                    <td class="{% if idx == 0 %}rank-1{% elif idx == 1 %}rank-2{% elif idx == 2 %}rank-3{% endif %}">#{{ idx + 1 }}</td>
                    <td style="font-weight:bold;">{{ entry.player }}</td>
                    <td class="score">{{ entry.score }} pts</td>
                    <td>{{ entry.time }}</td>
                    <td>{{ "{:,.0f}".format(entry.cost) }}</td>
                    <td style="color:#38bdf8;">{{ entry.efficiency }}</td>
                    <td>{{ entry.parts }}</td>
                    <td>{{ entry.debris }} 個</td>
                </tr>
                {% else %}
                <tr><td colspan="8" style="color:#64748b;">等待第一枚完美火箭安全返回母星...</td></tr>
                {% endfor %}
            </table>
        </div>
    </body>
    </html>
    """
    return render_template_string(html_template, lb=leaderboard, active_players=active_players, enumerate=enumerate)

if __name__ == '__main__':
    print("🚀 航太工程性能競賽後端已更新啟動！(SyntaxWarning 已完全修復)")
    app.run(host='0.0.0.0', port=5000)