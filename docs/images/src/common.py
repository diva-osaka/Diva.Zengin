import html

FONT = "'Hiragino Sans','Hiragino Kaku Gothic ProN','Yu Gothic UI','Yu Gothic','Meiryo','Noto Sans JP','IPAGothic',sans-serif"
MONO = "'SFMono-Regular','Consolas','Menlo','IPAGothic',monospace"

INK = "#1e293b"      # 本文
SUB = "#64748b"      # 補足
LINE = "#cbd5e1"     # 枠線
BG = "#ffffff"
PANEL = "#f8fafc"

# レコード種別の色（全図で共通）
REC = {
    "H": ("#2563eb", "#eff6ff", "ヘッダー", "1"),
    "D": ("#059669", "#ecfdf5", "データ", "2"),
    "T": ("#d97706", "#fffbeb", "トレーラ", "8"),
    "E": ("#7c3aed", "#f5f3ff", "エンド", "9"),
}
ERR = "#dc2626"

def esc(s):
    return html.escape(s, quote=True)

def text(x, y, s, size=13, fill=INK, anchor="start", weight="normal", family=FONT, extra=""):
    return (f'<text x="{x}" y="{y}" font-size="{size}" fill="{fill}" text-anchor="{anchor}" '
            f'font-weight="{weight}" font-family="{family}"{extra}>{esc(s)}</text>')

def rect(x, y, w, h, fill=BG, stroke=LINE, rx=8, sw=1, extra=""):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"{extra}/>'

def line(x1, y1, x2, y2, stroke=SUB, sw=1.5, arrow=None, dash=None):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    m = f' marker-end="url(#{arrow})"' if arrow else ""
    return f'<line x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}" stroke="{stroke}" stroke-width="{sw}"{d}{m}/>'

def path(d, stroke=SUB, sw=1.5, arrow=None, dash=None, fill="none"):
    da = f' stroke-dasharray="{dash}"' if dash else ""
    m = f' marker-end="url(#{arrow})"' if arrow else ""
    return f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"{da}{m}/>'

def markers(colors):
    out = []
    for name, c in colors.items():
        out.append(f'<marker id="{name}" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" '
                   f'orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="{c}"/></marker>')
    return "<defs>" + "".join(out) + "</defs>"

def svg(w, h, label, body, defs=""):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" '
            f'role="img" aria-label="{esc(label)}">'
            f'<title>{esc(label)}</title>{defs}'
            + rect(0.5, 0.5, w - 1, h - 1, fill=BG, stroke="#e2e8f0", rx=14)
            + "".join(body) + "</svg>\n")
