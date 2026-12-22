import sys
from common import *

W, H = 1000, 0
b = []
b.append(text(32, 44, "主な型の関係", 18, weight="bold"))
b.append(text(32, 68, "Reader / Writer はシーケンス型を読み書きし、シーケンスは4種類のレコードクラスを持つ", 13, SUB))

def cls(x, y, w, title, rows, stereo=None, head="#334155", hbg="#f1f5f9", rowfont=FONT, rh=22):
    top = 34 if not stereo else 48
    h = top + len(rows) * rh + 10
    b.append(rect(x, y, w, h, fill=BG, stroke=head, rx=8, sw=1.2))
    b.append(f'<path d="M{x+0.6},{y+top} V{y+8} a8,8 0 0 1 8,-8 H{x+w-8} a8,8 0 0 1 8,8 V{y+top} Z" fill="{hbg}"/>')
    b.append(line(x, y + top, x + w, y + top, stroke=head, sw=1))
    if stereo:
        b.append(text(x + w / 2, y + 18, stereo, 11, SUB, "middle"))
        b.append(text(x + w / 2, y + 37, title, 14, head, "middle", "bold", MONO))
    else:
        b.append(text(x + w / 2, y + 23, title, 14, head, "middle", "bold", MONO))
    for i, r in enumerate(rows):
        b.append(text(x + 12, y + top + 17 + i * rh, r, 12, INK, family=rowfont))
    return x, y, w, h

# 1段目: Reader / Writer / Configuration
r = cls(32, 96, 280, "ZenginReader<T>", ["ReadAsync() : T?", "T: シーケンス型・List・配列"], rowfont=MONO)
wr = cls(360, 96, 280, "ZenginWriter<T>", ["WriteAsync(T value)", "T: シーケンス型・List・配列"], rowfont=MONO)
cf = cls(688, 96, 280, "ZenginConfiguration", ["FileFormat : Zengin | Csv"], rowfont=MONO)
# config → reader/writer
b.append(path(f"M{688},{96+33} H{640+4}", stroke=SUB, dash="4 4", arrow="sub"))
b.append(text(664, 96 + 26, "設定", 11, SUB, "middle"))

# 2段目: ISequence
ix, iy, iw = 300, 232, 400
seq_rows = ["Header : THeader", "DataList : List<TData>", "Trailer : TTrailer", "End : TEnd",
            "SetTrailerValues()  件数・合計を設定", "SetEndValues()  レコード総件数などを設定"]
i = cls(ix, iy, iw, "ISequence<THeader, TData, TTrailer, TEnd>", seq_rows, stereo="«interface»", rowfont=MONO)
ibottom = iy + i[3]
# reader/writer → ISequence
b.append(path(f"M{32+140},{96+88} V{iy+60} H{ix-4}", stroke=INK, arrow="ink"))
b.append(text(32 + 150, iy + 52, "読み込んで返す", 12, INK))
b.append(path(f"M{500},{96+88} V{iy-4}", stroke=INK, arrow="ink"))
b.append(text(508, iy - 12, "受け取って書き込む", 12, INK))

# 3段目: シーケンス型
sy = ibottom + 56
seqs = [
    ("総合振込", ["総合振込Header", "総合振込Data", "総合振込Trailer", "総合振込End"], "種別 21 / 120バイト"),
    ("振込入金通知A", ["振込入金通知Header", "振込入金通知DataA", "振込入金通知Trailer", "振込入金通知End"], "種別 01 / 200バイト"),
    ("入出金取引明細1", ["入出金取引明細Header", "入出金取引明細Data1", "入出金取引明細Trailer", "入出金取引明細End"], "種別 03 / 200バイト"),
]
SW, SG = 296, 24
sx0 = (W - (3 * SW + 2 * SG)) / 2
seq_boxes = []
for n, (name, recs, note) in enumerate(seqs):
    x = sx0 + n * (SW + SG)
    h = 40 + 4 * 28 + 6
    b.append(rect(x, sy, SW, h, fill=PANEL, stroke="#334155", rx=8, sw=1.2))
    b.append(text(x + 14, sy + 26, name, 14, "#334155", weight="bold"))
    b.append(text(x + SW - 12, sy + 26, note, 11, SUB, "end"))
    for j, (k, rc) in enumerate(zip("HDTE", recs)):
        c, bg, label, _ = REC[k]
        yy = sy + 40 + j * 28
        b.append(rect(x + 12, yy, SW - 24, 22, fill=bg, stroke=c, rx=5))
        b.append(text(x + 22, yy + 15, ["Header", "DataList", "Trailer", "End"][j], 11, c, weight="bold", family=MONO))
        b.append(text(x + 98, yy + 15, rc if k != "D" else f"List<{rc}>", 12, INK, family=MONO))
    seq_boxes.append((x, h))
    # 実装（白抜き三角）
    cx = x + SW / 2
    b.append(path(f"M{cx},{sy} V{ibottom+30} H{ix+iw/2} V{ibottom+12}", stroke="#334155", sw=1.2))
b.append(f'<polygon points="{ix+iw/2},{ibottom} {ix+iw/2-8},{ibottom+13} {ix+iw/2+8},{ibottom+13}" fill="#ffffff" stroke="#334155" stroke-width="1.2"/>')
b.append(text(ix + iw / 2 + 14, ibottom + 24, "実装", 12, SUB))
sbottom = sy + seq_boxes[0][1]

# 4段目: レコードクラスの中身 → 変換クラス
ry = sbottom + 48
rx_, rw = 408, 560
rec_rows = [
    ("[Index(2)] [TypeConverter(typeof(JapaneseEraDateTypeConverter))]", "DateOnly 勘定日"),
    ("[Index(6)] [TypeConverter(typeof(NumberTypeConverter<decimal>), 12)]", "decimal 取引金額"),
    ("[Index(14)] [TypeConverter(typeof(CharacterTypeConverter), 48)]", "string? 振込依頼人名…"),
]
rh = 2 * 40 + 3 * 42 + 20
b.append(rect(rx_, ry, rw, rh, fill=BG, stroke=REC["D"][0], rx=8, sw=1.2))
b.append(f'<path d="M{rx_+0.6},{ry+34} V{ry+8} a8,8 0 0 1 8,-8 H{rx_+rw-8} a8,8 0 0 1 8,8 V{ry+34} Z" fill="{REC["D"][1]}"/>')
b.append(line(rx_, ry + 34, rx_ + rw, ry + 34, stroke=REC["D"][0], sw=1))
b.append(text(rx_ + 14, ry + 23, "レコードクラス（例: 入出金取引明細Data1 : IRecord）", 13, REC["D"][0], weight="bold"))
for j, (attr, prop) in enumerate(rec_rows):
    yy = ry + 50 + j * 42
    b.append(text(rx_ + 14, yy, attr, 11, SUB, family=MONO))
    b.append(text(rx_ + 14, yy + 18, prop, 12, INK, family=MONO))
gy = ry + 50 + 3 * 42 + 4
b.append(line(rx_ + 14, gy - 12, rx_ + rw - 14, gy - 12, stroke=LINE, dash="3 3"))
b.append(text(rx_ + 14, gy + 6, "Set取引金額(1000)  /  Get取引金額() → \"000000001000\"", 12, INK, family=MONO))
b.append(text(rx_ + rw - 14, gy + 6, "ソースジェネレーターが生成", 11, SUB, "end"))

# 変換クラス
cx_, cw = 32, 328
conv = [
    ("N", "NumberTypeConverter<T>", "数字: 右詰め・残り前「0」", "負数・小数・桁あふれは例外"),
    ("C", "CharacterTypeConverter", "文字: 左詰め・残りスペース", "桁数は Shift_JIS のバイト数"),
    ("和暦", "JapaneseEraDateTypeConverter", "日付: DateOnly ⇔ 和暦 YYMMDD", "翌年の日付まで対応"),
]
ch = 40 + 3 * 58
b.append(rect(cx_, ry, cw, ch, fill=PANEL, stroke="#334155", rx=8, sw=1.2))
b.append(text(cx_ + 14, ry + 24, "変換クラス（項目の型ごと）", 13, "#334155", weight="bold"))
for j, (tag, name, d1, d2) in enumerate(conv):
    yy = ry + 40 + j * 58
    b.append(rect(cx_ + 12, yy, 40, 46, fill="#334155", stroke="#334155", rx=5))
    b.append(text(cx_ + 32, yy + 28, tag, 12 if len(tag) > 1 else 15, "#ffffff", "middle", "bold"))
    b.append(text(cx_ + 62, yy + 15, name, 12, INK, weight="bold", family=MONO))
    b.append(text(cx_ + 62, yy + 31, d1, 11, INK))
    b.append(text(cx_ + 62, yy + 45, d2, 11, SUB))
b.append(path(f"M{rx_-2},{ry+70} H{cx_+cw+4}", stroke=INK, arrow="ink"))
b.append(text((rx_ + cx_ + cw) / 2, ry + 62, "属性で指定", 12, INK, "middle"))

# シーケンス → レコードクラス（例）
tx = sx0 + 2 * (SW + SG) + SW / 2
b.append(path(f"M{tx},{sbottom} V{ry-4}", stroke=REC['D'][0], dash="4 4", arrow="rec"))
b.append(text(tx + 10, (sbottom + ry) / 2 + 4, "各レコードクラスの中身", 12, REC['D'][0]))

H = int(ry + max(rh, ch) + 28)
out = svg(W, H, "ZenginReader と ZenginWriter は ISequence を実装した総合振込・振込入金通知A・入出金取引明細1 を読み書きする。各シーケンスはヘッダー・データ・トレーラ・エンドのレコードクラスを持ち、レコードクラスのプロパティは属性で桁数と変換クラスを指定する。",
          b, markers({"ink": INK, "sub": SUB, "rec": REC["D"][0]}))
open(sys.argv[1], "w").write(out)
