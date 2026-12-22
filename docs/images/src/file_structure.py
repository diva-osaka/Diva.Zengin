import sys
from common import *

W, H = 960, 500
b = []
b.append(text(32, 44, "全銀ファイルの構成と、読み込み結果の対応", 18, weight="bold"))
b.append(text(32, 68, "ヘッダー〜トレーラの組を口座（依頼）ごとに繰り返し、エンドはファイル末尾に1件だけ", 13, SUB))

# 左: ファイルのレコード
LX, LW, RH, GAP, TOP = 32, 380, 34, 8, 108
b.append(text(LX, TOP - 14, "全銀ファイル（入出金取引明細の例）", 13, SUB, weight="bold"))
rows = [("H", "口座A"), ("D", "明細1"), ("D", "明細2"), ("T", "口座Aの件数・合計"),
        ("H", "口座B"), ("D", "明細1"), ("T", "口座Bの件数・合計"), ("E", "ファイルの終わり")]
ys = []
for i, (k, note) in enumerate(rows):
    y = TOP + i * (RH + GAP)
    ys.append(y)
    c, bg, name, digit = REC[k]
    b.append(rect(LX, y, LW, RH, fill=bg, stroke=c, rx=6))
    b.append(rect(LX, y, 34, RH, fill=c, stroke=c, rx=6))
    b.append(rect(LX + 26, y, 8, RH, fill=c, stroke=c, rx=0))
    b.append(text(LX + 17, y + 23, digit, 15, "#ffffff", "middle", "bold", MONO))
    b.append(text(LX + 48, y + 22, name, 13, c, weight="bold"))
    b.append(text(LX + 128, y + 22, note, 13, INK))
    b.append(text(LX + LW - 12, y + 22, "200バイト", 11, SUB, "end"))

# 括弧（組）
BX = LX + LW + 14
def bracket(y1, y2, label):
    b.append(path(f"M{BX},{y1} h8 V{y2} h-8", stroke=SUB, sw=1.5))
    b.append(text(BX + 16, (y1 + y2) / 2 + 4, label, 12, SUB))
g1 = (ys[0] + 2, ys[3] + RH - 2)
g2 = (ys[4] + 2, ys[6] + RH - 2)
bracket(*g1, "組1")
bracket(*g2, "組2")

# 右: シーケンス
SX, SW = 610, 318
b.append(text(SX, TOP - 14, "読み込み結果  List<入出金取引明細1>", 13, SUB, weight="bold", family=FONT))
def seq(y, idx, data_n, acc):
    h = 4 * 30 + 44
    b.append(rect(SX, y, SW, h, fill=PANEL, stroke=LINE, rx=10))
    b.append(text(SX + 14, y + 26, f"[{idx}]  入出金取引明細1（{acc}）", 13, INK, weight="bold"))
    items = [("H", "Header"), ("D", f"DataList（{data_n}件）"), ("T", "Trailer"), ("E", "End")]
    pos = {}
    for j, (k, label) in enumerate(items):
        yy = y + 38 + j * 30
        c, bg, _, _ = REC[k]
        b.append(rect(SX + 14, yy, SW - 28, 24, fill=bg, stroke=c, rx=5))
        b.append(text(SX + 26, yy + 17, label, 12, c, weight="bold", family=MONO))
        pos[k] = yy + 12
    return y, h, pos
s0y, s0h, p0 = seq(TOP, 0, 2, "口座A")
s1y, s1h, p1 = seq(TOP + s0h + 18, 1, 1, "口座B")

# 矢印: 組 → シーケンス
AX1 = BX + 52
b.append(path(f"M{AX1},{(g1[0]+g1[1])/2} C{AX1+60},{(g1[0]+g1[1])/2} {SX-60},{s0y+s0h/2} {SX-4},{s0y+s0h/2}", stroke=INK, arrow="ink"))
b.append(path(f"M{AX1},{(g2[0]+g2[1])/2} C{AX1+60},{(g2[0]+g2[1])/2} {SX-60},{s1y+s1h/2} {SX-4},{s1y+s1h/2}", stroke=INK, arrow="ink"))
b.append(text((AX1 + SX) / 2, s0y + 40, "1組 → 1シーケンス", 12, INK, "middle"))

# エンド → 各シーケンスの End（同じ内容）
ey = ys[7] + RH / 2
ec = REC["E"][0]
VX = SX - 16
b.append(path(f"M{LX+LW+2},{ey} H{VX} V{p1['E']} H{SX+10}", stroke=ec, dash="5 4", arrow="end"))
b.append(path(f"M{VX},{p1['E']} V{p0['E']} H{SX+10}", stroke=ec, dash="5 4", arrow="end"))
b.append(text(LX + LW + 24, ey + 20, "同じ内容を各 End に設定", 12, ec))

# 下: 書き込み
b.append(text(32, H - 20, "書き込みでは逆に、各シーケンスのヘッダー〜トレーラを順に出力し、最後のシーケンスの End を末尾に1件だけ出力します。", 12, SUB))

out = svg(W, H, "全銀ファイルはヘッダーからトレーラまでの組を口座ごとに繰り返し、末尾にエンドが1件ある。読み込むと組ごとに1つのシーケンスになり、エンドは全シーケンスに同じ内容が入る。",
          b, markers({"ink": INK, "end": ec}))
open(sys.argv[1], "w").write(out)
