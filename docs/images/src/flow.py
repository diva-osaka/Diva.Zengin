import sys
from common import *

W = 1000
b = []
b.append(text(32, 44, "読み込み・書き込みの処理の流れ", 18, weight="bold"))
b.append(text(32, 68, "各段階でデータの破損や取りこぼしを検出し、例外にする（赤字）", 13, SUB))

BOX_W, BOX_H, GAP = 164, 62, 30
X0 = 32

def lane(y, title, color, steps, checks, note=None):
    b.append(text(X0, y, title, 14, color, weight="bold"))
    if note:
        b.append(text(X0 + 210, y, note, 11, SUB))
    y0 = y + 14
    xs = []
    for i, (t1, t2) in enumerate(steps):
        x = X0 + i * (BOX_W + GAP)
        xs.append(x)
        b.append(rect(x, y0, BOX_W, BOX_H, fill=PANEL, stroke=color, rx=8, sw=1.2))
        b.append(text(x + BOX_W / 2, y0 + 26, t1, 13, INK, "middle", "bold"))
        b.append(text(x + BOX_W / 2, y0 + 46, t2, 11, SUB, "middle"))
        if i:
            b.append(line(x - GAP + 2, y0 + BOX_H / 2, x - 4, y0 + BOX_H / 2, stroke=color, sw=1.6, arrow=("r" if color == READ else "w")))
    for i, lines_ in enumerate(checks):
        x = xs[i]
        for j, c in enumerate(lines_):
            b.append(text(x + 2, y0 + BOX_H + 20 + j * 17, "✕ " + c, 11, ERR))
    return y0

READ = "#2563eb"
WRITE = "#059669"

ry = 112
lane(ry, "読み込み（ZenginReader）", READ,
     [("ファイル / Stream", "Shift_JIS のバイト列"),
      ("レコードに分割", "改行あり・なし、EOF"),
      ("項目を切り出す", "バイト位置で固定長"),
      ("型に変換", "数字・文字・和暦"),
      ("シーケンスに組み立て", "組ごとに1シーケンス")],
     [[],
      ["EOF の後にデータ", "長さがレコード長の倍数でない"],
      ["レコード長が不正", "数字項目の途中で切れた行", "不正な Shift_JIS"],
      ["数字でない値", "存在しない和暦の日付"],
      ["エンド・トレーラがない", "レコードの順序が不正", "複数の組を単一型で読む"]],
     note="CSV 形式では、分割と切り出しを CsvHelper が行う")

wy = ry + 14 + 62 + 20 + 3 * 17 + 44
lane(wy, "書き込み（ZenginWriter）", WRITE,
     [("シーケンス", "単一 / List / 配列"),
      ("型を変換", "数字・文字・和暦"),
      ("項目を連結", "固定長 / CSV"),
      ("エンドを追加", "末尾に1件だけ"),
      ("ファイル / Stream", "Shift_JIS で出力")],
     [[],
      ["負数・小数・桁あふれ", "文字列が桁数を超える"],
      [], [], []])

H = wy + 14 + 62 + 20 + 2 * 17 + 28
out = svg(W, H, "読み込みはバイト列をレコードに分割し、項目を切り出して型に変換し、シーケンスに組み立てる。書き込みはシーケンスの項目を変換して連結し、末尾にエンドを1件追加して出力する。各段階で破損や取りこぼしを例外として検出する。",
          b, markers({"r": READ, "w": WRITE}))
open(sys.argv[1], "w").write(out)
