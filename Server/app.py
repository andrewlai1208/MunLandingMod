from flask import Flask, request, jsonify, render_template_string
from flask_cors import CORS

app = Flask(__name__)
# 允許跨網域請求，確保 KSP 遊戲發送的資料不會被擋下
CORS(app) 

# 儲存所有選手成績的列表（記憶體資料庫）
leaderboard = []

# ==========================================
# API 1: 接收 KSP 遊戲發來的成績 (HTTP POST)
# ==========================================
@app.route('/api/submit-score', methods=['POST'])
def submit_score():
    data = request.json
    print(f"📡 收到來自 {data.get('player')} 的成績封包！")
    
    player = data.get('player', '未知選手')
    score = round(data.get('score', 0), 2)
    time_used = round(data.get('time', 0), 1)
    cost = data.get('cost', 0)

    # 記錄成績到列表中
    leaderboard.append({
        'player': player,
        'score': score,
        'time': time_used,
        'cost': cost
    })
    
    # 依照分數由高到低重新排序排行榜
    leaderboard.sort(key=lambda x: x['score'], reverse=True)
    return jsonify({"status": "success", "message": "成績上傳成功！"}), 200

# ==========================================
# API 2: 大螢幕即時排行榜網頁 (HTTP GET)
# ==========================================
@app.route('/leaderboard', methods=['GET'])
def show_leaderboard():
    # 這是一段簡單的 HTML + CSS，用來渲染科技風的排行榜網頁
    html_template = """
    <!DOCTYPE html>
    <html>
    <head>
        <title>🏆 KSP 登月競賽 - 實時排行榜</title>
        <meta charset="utf-8">
        <meta http-equiv="refresh" content="3"> <style>
            body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background: #0f172a; color: #f8fafc; text-align: center; margin: 0; padding: 20px; }
            h1 { color: #38bdf8; font-size: 3em; margin-bottom: 10px; text-shadow: 0 0 10px rgba(56, 189, 248, 0.5); }
            .container { max-width: 1000px; margin: 0 auto; background: #1e293b; border-radius: 15px; box-shadow: 0 10px 30px rgba(0,0,0,0.5); padding: 20px; }
            table { width: 100%; border-collapse: collapse; margin-top: 20px; font-size: 1.2em; }
            th, td { padding: 15px; border-bottom: 1px solid #334155; }
            th { background-color: #0f172a; color: #94a3b8; text-transform: uppercase; letter-spacing: 2px; }
            tr:hover { background-color: #334155; }
            .rank-1 { color: #fbbf24; font-weight: bold; font-size: 1.5em; } /* 冠軍金色 */
            .rank-2 { color: #94a3b8; font-weight: bold; font-size: 1.3em; } /* 亞軍銀色 */
            .rank-3 { color: #b45309; font-weight: bold; font-size: 1.2em; } /* 季軍銅色 */
            .score { color: #4ade80; font-weight: bold; }
        </style>
    </head>
    <body>
        <h1>🏆 Race to the Mün 登月競賽</h1>
        <div class="container">
            <table>
                <tr>
                    <th>名次</th>
                    <th>選手名稱 (存檔名)</th>
                    <th>🎯 最終得分</th>
                    <th>⏱️ 耗時 (秒)</th>
                    <th>💰 火箭造價</th>
                </tr>
                {% for idx, entry in enumerate(lb) %}
                <tr>
                    <td class="{% if idx == 0 %}rank-1{% elif idx == 1 %}rank-2{% elif idx == 2 %}rank-3{% endif %}">
                        #{{ idx + 1 }}
                    </td>
                    <td>{{ entry.player }}</td>
                    <td class="score">{{ entry.score }}</td>
                    <td>{{ entry.time }} s</td>
                    <td>{{ entry.cost }} Funds</td>
                </tr>
                {% else %}
                <tr>
                    <td colspan="5" style="color: #64748b; padding: 30px;">尚無選手完賽，等待數據傳入中... 🚀</td>
                </tr>
                {% endfor %}
            </table>
        </div>
    </body>
    </html>
    """
    return render_template_string(html_template, lb=leaderboard, enumerate=enumerate)

if __name__ == '__main__':
    print("🚀 主辦方中央伺服器啟動！")
    print("👉 請在瀏覽器開啟: http://127.0.0.1:5000/leaderboard 觀看排行榜")
    # 監聽所有 IP，port 5000
    app.run(host='0.0.0.0', port=5000)