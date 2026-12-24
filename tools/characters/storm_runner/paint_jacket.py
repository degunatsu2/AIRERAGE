"""ウインドブレーカーのテクスチャ。

地の色はほとんど無地のまま、しわは「布が引っ張られる所・余る所」にだけ描く（docs/26 の 2.6）:
わきから胸と背へ走るしわ、袖ぐりの縦のしわ、ファスナーの閉じた所から広がるしわ、ひじ、袖口とすその寄せじわ。
正面のしわの位置は立ち絵から、立ち絵に写っていない背中・わき・袖の後ろは、布の引っ張られ方から決めた。
"""
import numpy as np
from srkit import *
from bake import Bake
from cloth import Art, Sheet, Folds, band, mirror, OFF

LIT = ('08F0D6', '07A3A8')              # 肩の地の色（光・影）
LOW = ('07DECB', '079DA3')              # すその地の色
MID = ('05C3B7', '06939C')              # 広くやわらかい影
DARK = ('05939C', '057C88')             # しわの影
DEEP = ('066E7B', '05606E')             # 谷の底
LITE = ('5BFFEE', '12B7BA')             # しわの山の光
LINE = ('0A5862', '063F4B')             # 縫い目と谷の線
K = 1 / 1115.0                          # 立ち絵の 1 画素（m）
SX = .30                                # 袖の周りの長さ（しわを描くときの代表の値）


# ---------- しわの一覧 ----------
# (形, 道すじ, 幅, 影の側, 濃さ, そのほか)。影の側は、道すじの進む向きに対して 1 = 左、-1 = 右。

# 正面。立ち絵の画素で書く。絵の左 = 本人の右
FRONT = [
    # 袖ぐりの縦のしわ（しずくの形）
    ('drop', [(503, 457), (500, 486), (494, 520), (489.5, 556), (488.5, 594)], 8.0, 1, .95, dict(line=.75)),
    ('drop', [(774, 460), (770.5, 490), (775, 530), (780.5, 570), (781.5, 606)], 8.5, -1, .95, dict(line=.75)),
    ('leaf', [(474.5, 462), (472.5, 492), (476, 526), (482, 558), (488, 586)], 9.5, 1, .80, {}),
    ('leaf', [(799, 465), (799.5, 494), (794, 530), (787, 560), (782, 586)], 9.0, -1, .80, {}),
    # わきからファスナーの下の端へ引っ張られる、広い面
    ('leaf', [(490, 545), (500, 592), (520, 650), (550, 706), (594, 756)], 34, -1, .50, dict(line=0, soft=.9, lite=.30)),
    ('leaf', [(781, 552), (767, 604), (746, 658), (717, 710), (676, 756)], 34, 1, .50, dict(line=0, soft=.9, lite=.30)),
    ('leaf', [(488, 588), (497, 640), (511, 692), (521, 744)], 19, -1, .42, dict(line=0, soft=.9, lite=.25)),
    ('leaf', [(712, 612), (722, 664), (734, 712), (745, 780)], 20, -1, .40, dict(line=0, soft=.9, lite=.25)),
    ('leaf', [(520, 564), (516, 586), (511, 610)], 4.5, 1, .38, dict(line=0)),
    # ファスナーの閉じた所から広がるしわ
    ('spike', [(619, 778), (586, 771), (551, 754), (524, 736)], 15, 1, .55, dict(line=.15, soft=.8)),
    ('spike', [(619, 787), (586, 791), (546, 801)], 8, 1, .48, dict(line=.15)),
    ('spike', [(641, 770), (668, 790), (700, 812), (740, 826)], 16, -1, .60, dict(line=.2, soft=.8)),
    ('spike', [(641, 789), (666, 803), (694, 815)], 6, -1, .45, dict(line=.1)),
    # すその切り替えの上
    ('leaf', [(498, 833), (524, 823), (549, 817), (578, 812.5), (606, 814)], 10, -1, .92, dict(line=.7)),
    ('leaf', [(551, 818), (568, 833), (590, 846)], 7, -1, .75, {}),
    ('leaf', [(598, 835), (630, 843), (676, 833)], 11, 1, .62, dict(line=.2)),
    ('leaf', [(640, 847), (660, 838), (680, 836), (706, 845), (732, 854)], 9, -1, .92, dict(line=.7)),
    ('leaf', [(735, 846), (752, 833), (775, 827), (799, 831)], 10, -1, .70, {}),
    ('leaf', [(457, 800), (478, 806), (497, 819)], 9, -1, .60, {}),
    # すその帯に落ちる影
    ('leaf', [(546, 850), (590, 853), (640, 855), (690, 856), (732, 856)], 12, -1, .55, dict(line=0, soft=.8, lite=0)),
]

# 体の周り。(前の開き 0 → 背中の中心 .3424 の長さ, 高さ) m。左右で少し変える
WRAP = {
    0: [
        # わきの下から横へ
        ('spike', [(.150, 1.118), (.149, 1.068), (.156, 1.006)], .013, 1, .80, {}),
        ('spike', [(.175, 1.118), (.180, 1.058), (.173, .990)], .011, 1, .66, {}),
        # わきから背骨へ
        ('spike', [(.199, 1.114), (.238, 1.083), (.284, 1.062), (.322, 1.055)], .018, -1, .84, dict(line=.6)),
        ('spike', [(.196, 1.076), (.224, 1.030), (.260, .994), (.290, .978)], .016, -1, .72, {}),
        ('spike', [(.190, 1.040), (.206, .990), (.230, .950)], .012, -1, .55, dict(line=.3)),
        # 袖ぐりの後ろの縦のしわ
        ('drop', [(.206, 1.216), (.2045, 1.178), (.1995, 1.124)], .0090, 1, .88, dict(line=.7)),
        # 肩甲骨のあたりの、ゆるい縦のたるみ
        ('leaf', [(.268, 1.196), (.258, 1.142), (.266, 1.088)], .014, 1, .30, dict(line=0, soft=.95, lite=.25)),
    ],
    1: [
        ('spike', [(.152, 1.118), (.150, 1.060), (.160, .996)], .013, 1, .80, {}),
        ('spike', [(.178, 1.118), (.181, 1.066), (.176, 1.008)], .010, 1, .66, {}),
        ('spike', [(.199, 1.108), (.234, 1.072), (.276, 1.048), (.312, 1.040)], .017, -1, .84, dict(line=.6)),
        ('spike', [(.196, 1.066), (.220, 1.014), (.252, .976), (.276, .962)], .015, -1, .72, {}),
        ('spike', [(.192, 1.146), (.230, 1.130), (.262, 1.124)], .008, -1, .45, dict(line=.2)),
        ('drop', [(.207, 1.206), (.2050, 1.168), (.1995, 1.122)], .0085, 1, .88, dict(line=.7)),
        ('leaf', [(.264, 1.206), (.256, 1.158), (.262, 1.112)], .012, 1, .28, dict(line=0, soft=.95, lite=.25)),
    ],
}

# 背中。後ろから見た (横, 高さ) m。本人の左 = 絵の左
BACK = [
    ('leaf', [(-.112, .992), (-.070, .966), (-.014, .955)], .014, -1, .55, dict(line=.25)),
    ('leaf', [(.020, .960), (.066, .966), (.112, .990)], .012, -1, .48, dict(line=.2)),
    ('leaf', [(-.034, 1.268), (.000, 1.259), (.036, 1.268)], .007, -1, .40, dict(line=0, soft=.9)),
]


def sleeve_folds(t1, t2, t3, s):
    """袖。(周りの位置: 0 = 外、.25 = 前、.5 = 内、.75 = 後ろ、長さの割合: 0 = 袖ぐり、1 = 袖口)。t1・t2 = 谷、t3 = 袖口の切り替え。

    s = 左右の差（0 か 1）。内側から外へ向かう道すじの影は下、外から内へ戻る道すじの影も下。
    """
    e = .018 * s
    return [
        # 前: 袖ぐりの下のしずく、わきからひじへ
        ('drop', [(.150, .055), (.158, .160), (.182, .300), (.232, .430)], .012, 1, .90, dict(line=.6)),
        ('leaf', [(.262, .070 + e), (.272, .150), (.300, .240)], .006, 1, .36, dict(line=0, soft=.9)),
        ('leaf', [(.470, .050), (.395, .190), (.300, .330), (.215, .440)], .026, 1, .62, dict(line=.25, soft=.85)),
        # ひじ: 谷の線に沿って、内から外へとがる影
        ('spike', [(.500, t1 + .004), (.370, t1 - .006), (.215, t1 - .024), (.095, t1 - .048)], .024, 1, .95, dict(line=.8)),
        ('spike', [(.485, t1 - .078), (.350, t1 - .096), (.230, t1 - .132 - e)], .015, 1, .70, dict(line=.4)),
        ('spike', [(.050, t1 + .030), (.155, t1 + .050), (.275, t1 + .080), (.355, t1 + .086)], .013, -1, .80, dict(line=.55)),
        ('spike', [(.500, t2 + .002), (.345, t2 - .006), (.190, t2 - .020), (.085, t2 - .036)], .019, 1, .95, dict(line=.8)),
        ('spike', [(.055, t2 + .018), (.165, t2 + .034), (.285, t2 + .052)], .010, -1, .75, dict(line=.5)),
        # 後ろ
        ('drop', [(.845, .060), (.832, .170), (.802, .310), (.758, .430)], .011, -1, .85, dict(line=.6)),
        ('leaf', [(.530, .060), (.605, .200), (.690, .330 + e), (.772, .430)], .024, -1, .58, dict(line=.25, soft=.85)),
        ('spike', [(.500, t1 + .004), (.635, t1 - .006), (.790, t1 - .026), (.905, t1 - .050)], .022, -1, .92, dict(line=.8)),
        ('spike', [(.520, t1 - .080), (.655, t1 - .098), (.770, t1 - .136 + e)], .014, -1, .66, dict(line=.4)),
        ('spike', [(.950, t1 + .028), (.845, t1 + .048), (.725, t1 + .078), (.640, t1 + .086)], .012, 1, .78, dict(line=.55)),
        ('spike', [(.500, t2 + .002), (.660, t2 - .006), (.815, t2 - .022), (.915, t2 - .038)], .018, -1, .92, dict(line=.8)),
        ('spike', [(.945, t2 + .017), (.835, t2 + .033), (.715, t2 + .050)], .010, 1, .72, dict(line=.5)),
    ]


# 袖口の切り替えの上の寄せじわ（周りの位置, 高さ, 傾き, 幅）
CUFF_G = [(.070, .046, .010, .0060), (.165, .062, .014, .0075), (.262, .050, .010, .0065), (.350, .066, .006, .0080), (.440, .044, -.008, .0060),
          (.545, .058, -.012, .0075), (.640, .048, -.014, .0065), (.738, .064, -.010, .0080), (.842, .046, -.012, .0060), (.930, .040, -.006, .0055)]


def folds(b, m, u, v):
    """しわの濃さの絵（Folds）と、下の塗りで使う位置を作る。"""
    import jacket as J
    info = m._info
    p, n = b.p, b.n
    F = Folds(p.shape[:2])
    left = np.where(u > .664, v < .5, p[..., 0] > 0)
    body = (u < .6405) & (v > .297) & b.ok
    P = J.body_rows()[-1]
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    half = s[-1]
    a = half * (1 - np.abs(u - .3225) / .3175)                          # 前の開きからの長さ
    z = p[..., 2]
    q = to_px(p)
    fx, fy = (q[..., 0] - OFF) * K, -q[..., 1] * K
    fr = body & (a < .150) & (n[..., 1] < .55)

    def run(rows, X, Y, ok, to=lambda c: c, w=1.0, aa=.0005):
        for kind, pts, wd, side, k, kw in rows:
            F.fold(X, Y, ok, to(np.asarray(pts, float)), wd * w, kind, side, k, aa=aa, **kw)
    run(FRONT, fx, fy, fr, lambda c: c * [K, -K], K)
    xb = (half - a) * np.where(left, -1, 1)
    run(BACK, xb, z, body & (a > .19))
    for mir in (0, 1):
        on = body & (left if mir == 0 else ~left)
        run(WRAP[mir], a, z, on)
        # すその切り替えの上の寄せじわ: 網の谷（J.GATHER）と同じ所
        for i, f in enumerate(J.GATHER[mir]):
            a0 = float(np.interp(f * (len(P) - 1), np.arange(len(P)), s))
            if a0 < .105:                                             # 前は立ち絵のしわ（FRONT）に任せる
                continue
            h, wd, k = (.050, .030, .042)[(i + mir) % 3], (.0095, .0070, .0085)[(i + mir) % 3], .88
            d = (.004, -.005, .007, -.003)[(i + 2 * mir) % 4]
            sd = 1 if (i + mir) % 2 else -1
            F.fold(a, z, on, [(a0, .9056), (a0 + d * .4, .9056 + h * .5), (a0 + d, .9056 + h)], wd, 'spike', sd, k, line=.6)
            F.fold(a, z, on, [(a0, .9032), (a0 - d * .3, .8900 + .003 * (i % 3))], .0050, 'spike', -sd, .55, line=.25, lite=.3)
        # 袖
        g = info['sleeve'][mir]
        v0, v1 = (.505, .995) if mir else (.010, .490)
        t1, t2, t3 = [(v1 - e) / (v1 - v0) for e in info['sv'][mir]]
        N = g[2]
        S = np.asarray(m.v)[g[0]:g[1]].reshape(-1, N, 3)[:len(info['sq'][mir]) - 1]
        Ls = np.mean([np.linalg.norm(np.diff(S[:, i], axis=0), axis=1).sum() for i in range(0, N, 4)])
        on = (u > .664) & (left if mir == 0 else ~left) & b.ok
        X, Y = (u - .665) / .330 * SX, -(v1 - v) / (v1 - v0) * Ls
        to = lambda c: c * [SX, -Ls]
        run(sleeve_folds(t1, t2, t3, mir), X, Y, on, to)
        for i, (x0, h, d, wd) in enumerate(CUFF_G):
            x0 += .02 * mir
            sd = 1 if (i + mir) % 2 else -1
            F.fold(X, Y, on, to(np.array([(x0, t3 - .002), (x0 + d * .4, t3 - h * .5), (x0 + d, t3 - h)])), wd, 'spike', sd, .85, line=.6)
            F.fold(X, Y, on, to(np.array([(x0, t3 + .006), (x0 - d * .3, t3 + .040)])), .0042, 'spike', -sd, .5, line=.2, lite=.3)
        # 広い影: 内側（体に向く側）、谷のすぐ下、袖口の上、袖ぐりの下
        ang, t = (u - .665) / .330, (v1 - v) / (v1 - v0)
        inner = np.exp(-((ang - .5) / .15) ** 2)
        sh = .62 * inner * (1 - .35 * smoothstep(.5, .9, t))
        for e, w_, k in ((t1, .030, .36), (t2, .026, .36), (t3, .022, .42)):
            sh = np.maximum(sh, k * np.exp(-np.abs(t - e) / w_) * (.55 + .45 * np.sin(np.pi * ang)))
        sh = np.maximum(sh, .30 * np.exp(-t / .030))
        F.shade(sh * on)
    # 体の広い影: 襟の下、すその切り替えの上下、わきの下
    dn = b.dist(np.asarray(m.v)[info['neck']])
    up = body & (v > .5)
    F.shade(.62 * np.exp(-np.maximum(dn - .004, 0) / .016) * up * smoothstep(.075, .15, a))
    F.shade(.50 * np.exp(-np.maximum(z - .905, 0) / .014) * (z >= .905) * body)
    F.shade(.55 * np.exp(-np.maximum(.904 - z, 0) / .0075) * (z < .905) * body)
    arm = np.exp(-((a - .165) / .040) ** 2)
    F.shade(.60 * arm * (.35 + .65 * smoothstep(.96, 1.10, z)) * body * (z > .905))
    F.shade(.30 * arm * body * (z <= .905))
    return F, dict(left=left, body=body, a=a, half=half, fx=q[..., 0] - OFF, fy=q[..., 1], dn=dn)


def jacket(out, size):
    import jacket as J
    m = J.jacket()
    info, V = m._info, np.asarray(m.v)
    b = Bake(m, size, up=2)
    p, n = b.p, b.n
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    F, G = folds(b, m, u, v)
    left, body, fx, fy, dn = G['left'], G['body'], G['fx'], G['fy'], G['dn']
    sleeve = u > .664
    collar_o = (u < .6405) & (v < .158) & (v > .02)
    collar_i = (u < .6405) & (v >= .158) & (v < .292)
    flap = (u > .653) & (u < .664) & (v > .28)
    zipt = (u > .6415) & (u < .6645) & (v < .0175)
    pull = (u > .6415) & (u < .6645) & (v >= .0175) & (v < .099)
    front = n[..., 1] < .02
    bodyf = body & front

    # ---- 襟 ----
    c = np.abs(u - .3225) / .3175                                     # 0 = 後ろの中心、1 = 前の先
    F.shade((collar_o * .50 * np.exp(-np.maximum(v - .035, 0) / .030)))
    F.shade(collar_o * .30 * np.exp(-((c - .62) / .10) ** 2) * (1 - smoothstep(.06, .15, v)))
    # 襟の内側: 首の後ろは暗い。前の折り返しだけが明るい（境目は 1 本のなめらかな曲線）
    edge = .640 - .150 * smoothstep(.158, .292, v) + .020 * np.sin((v - .158) * 46)
    ins = collar_i * smoothstep(edge + .012, edge - .012, c)
    F.dark = np.maximum(F.dark, ins * .96)
    F.deep = np.maximum(F.deep, ins * .75 * smoothstep(.205, .292, v) * smoothstep(.62, .38, c))
    F.shade(collar_i * .45 * smoothstep(edge + .16, edge, c))

    # ---- 地の色と、しわの濃さ ----
    g = smoothstep(1.24, .98, p[..., 2])
    s = Sheet(size, *LIT)
    s.put(g, *LOW)
    F.paint(s, MID, DARK, DEEP, LITE)
    # 折り返しと袖の中: 暗い
    s.put((v > .291) & (v < .297) & (u < .6405), DEEP[1])

    dens = np.where(sleeve, size * .33 / .40, size * .64 / .95)        # 1 m あたりの画素

    def seam(d, w=.00065, k=.8, on=1.0, side=None, glow=.0045):
        """縫い目: 細い暗い線、片側のやわらかい影、反対側の細い光。d = 縫い目からの向き付きの距離（side を渡したとき）。"""
        s.put(band(np.abs(d), -1, w, dens) * on, *LINE, alpha=k)
        if side is not None:
            s.put(np.exp(-np.abs(d) / glow) * (side > 0) * on, *MID, alpha=.55)
            s.put(band(np.abs(d), w, w + .0011, dens) * (side < 0) * on, *LITE, alpha=.45)

    # ---- ライムの 2 本線（肩から袖口の手前まで） ----
    O = {k: V[info['outer'][k]] for k in (0, 1)}
    d = np.where(left, b.dist(O[0]), b.dist(O[1]))
    on = (sleeve | (body & (v > .55))) * (np.where(left, v > info['sv'][0][2], v > info['sv'][1][2]) | ~sleeve)
    st = band(d, .0040, .0210, dens) * on
    dk = np.clip(F.dark + .45 * F.soft, 0, 1)
    s.put(st, 'C6F506', '86C800')
    s.put(st * dk, '86D400', '6BA800', alpha=.95)
    s.put(st * F.deep, '5FA800', '4F8800', alpha=.8)
    for e in (.0040, .0210):
        s.put(band(np.abs(d - e), -1, .0006, dens) * on, *LINE, alpha=.75)
    ns = 1 - np.clip(st, 0, 1)

    # ---- 縫い目 ----
    R = {k: V[info['ring'][k]] for k in (0, 1)}
    dr = np.where(left, b.dist(R[0]), b.dist(R[1]))
    seam(dr - .0035, on=sleeve * ns, side=dr - .0035)
    seam(dr - .0095, on=sleeve * ns, k=.65)
    tc = np.where(left, info['sv'][0][2], info['sv'][1][2])
    seam((v - tc) * .81, .0008, .9, sleeve * 1.0)
    hem = p[..., 2] - .9048 - .0016 * np.sin(p[..., 0] * 31 + 1)
    seam(hem, .0008, .9, body * 1.0)
    seam(dn, .0010, .9, (u < .6405) * ((v > .5) | collar_o))
    seam(dn - .0075, .0006, .55, body * (v > .5) * (n[..., 1] > .1))
    E = {k: V[info['edge'][k]] for k in (0, 1)}
    de = np.where(left, b.dist(E[0]), b.dist(E[1]))
    seam(de - .0105, .0006, .65, bodyf * 1.0)
    seam(de - .0145, .0006, .65, bodyf * (p[..., 2] < .96))
    seam(b.dist(V[m._coll[5]]) - .0075, .0006, .6, collar_o * 1.0)
    # しわの谷の線（縫い目より上に）
    s.put(F.line * ns, *LINE, alpha=.85)

    # ---- 立ち絵の画素の上に描く線（正面） ----
    A = Art(400, 330, 860, 940, 5)
    ci = [[(516, 401), (530, 425), (543, 447)], [(516, 401), (540, 385), (565, 371)], [(543, 447), (561, 438)]]
    L2 = A.lines(ci + mirror(ci), 1.1)
    s.put(A.read(L2, fx, fy) * collar_i * (n[..., 1] < .25), *LINE, alpha=.7)
    # 前立ての縫い目 2 本（襟との境目のすぐ下）。細い帯なので、立ち絵からは写さず、帯の上の位置で描く
    for z0 in (1.2425, 1.2365):
        seam(p[..., 2] - z0 - .45 * (.082 - np.abs(p[..., 0])), .0006, .65, flap * 1.0)
    # 襟の先が胸へ落とす影
    cs = [[(512, 416), (499, 446), (513, 459), (529, 478), (545, 505), (561, 532), (576, 536), (576, 480), (568, 430), (556, 402), (536, 404)],
          [(749, 414), (771, 437), (757, 452), (738, 471), (721, 498), (701, 532), (685, 536), (685, 480), (693, 430), (705, 402), (725, 404)]]
    under = body & (G['a'] < .150) & (n[..., 1] < .55)                  # 襟のすぐ下は面が後ろへ倒れているので、front より広く
    for j, (al, w) in enumerate(((.55, 2.6), (.92, 1.0))):
        h = np.clip(A.read(A.blur(A.polys(cs, True), w), fx, fy), 0, 1) * under
        s.put(h, *(MID if j == 0 else ('058F99', '058A94')), alpha=al)        # 光が当たっていてもいなくても、ほぼ同じ濃さ（影に影を重ねない）
    # ポケットの口
    w = [[(512, 693), (524.5, 706), (488, 803), (478.5, 795)], [(736, 711), (749.5, 701), (781, 799), (770.5, 812)]]
    e = [l + l[:1] for l in w]
    ps = A.read(A.blur(A.polys([[(a_ + (4 if i else -4), b_ + 4) for a_, b_ in l] for i, l in enumerate(w)]), 3.0), fx, fy) * bodyf
    s.put(ps, *MID, alpha=.75)
    mk = A.read(A.polys(w), fx, fy) * bodyf
    s.put(mk, 'C6F506', '86C800')
    lo = [[(518, 722), (524.5, 706), (488, 803), (478.5, 795), (491, 755), (505, 746)], [(742, 730), (756, 722), (781, 799), (770.5, 812)]]
    s.put(A.read(A.polys(lo), fx, fy) * mk, '84DC02', '6BA800')
    s.put(A.read(A.lines(e, 1.7, smooth=False), fx, fy) * bodyf, '0B4A2E', '08361F', alpha=.95)
    # 襟の下・袖の影のつなぎ
    s.put((flap & (u > .6614)) | ((u > .642) & (u < .6505) & (v > .28)), '058E99', '05707E')
    # ファスナー: 両わきの布と、真ん中のむし（1 つ 3.6 mm。絵は行ったり来たりで使い回すので、両はしは山の真ん中）
    s.put(zipt * 1.0, 'A9AEBD', '7D8296')
    (u0, u1), (v0, v1) = J.ZIP_U, J.ZIP_V
    zp = (u > u0 - .001) & (u < u1 + .001) & (v > v0 - .004) & (v < v1 + .004)
    e = np.abs((u - (u0 + u1) / 2) / ((u1 - u0) / 2))
    s.put(zp * 1.0, '9CA1B2', '737990')
    w = np.cos(2 * np.pi * (v - v0) / (v1 - v0) * J.ZIP_TEETH)
    s.put(zp * smoothstep(.66, .60, e), '6B7186', '50566C')
    s.put(zp * smoothstep(.60, .54, e) * smoothstep(-.35, -.10, w), 'C6CAD7', '9297AA')
    s.put(zp * smoothstep(.42, .34, e) * smoothstep(.15, .55, w), 'EEF0F6', 'B4B9CA')
    s.put(zp * smoothstep(.70, .75, e) * smoothstep(.88, .83, e), 'B4B9C8', '868BA0', alpha=.8)
    s.put(zp * smoothstep(.86, .91, e), '2E5566', '223E50')                     # ふちの線
    # 引き手: 上がすべり金具、下が穴のある札
    pv = (v - J.PULL_V[0]) / (J.PULL_V[1] - J.PULL_V[0]) * J.PULL_BOX[1] - J.PULL_BOX[2]          # 引き手の中心からの高さ
    pu = (u - (u0 + u1) / 2) / (u1 - u0) * J.PULL_BOX[0]
    box = lambda cx, cz, w, h, r: np.hypot(np.maximum(np.abs(pu - cx) - w / 2 + r, 0), np.maximum(np.abs(pv - cz) - h / 2 + r, 0)) - r
    e = lambda d: smoothstep(.0002, -.0002, d)
    s.put(pull * 1.0, 'E3E6EE', 'A9AFC2')
    s.put(pull * smoothstep(-.0010, .0036, pu), 'C3C8D6', '9298AD', alpha=.8)
    for w_, h_, cz, r_ in ((.0098, .0150, 0, .0024), (.0082, .0205, -.0180, .0030)):          # ふちの線
        s.put(pull * smoothstep(-.0010, -.0006, box(0, cz, w_, h_, r_)) * ((pv > -.0076) == (cz == 0)), '3E4A60', '2C374C')
    s.put(pull * e(np.abs(box(0, 0, .0046, .0070, .0016)) - .0004), '8A90A4', '6A7088')
    s.put(pull * e(box(0, 0, .0038, .0062, .0014)), 'B3B9C9', '868CA2')
    s.put(pull * e(box(0, -.0100, .0076, .0014, .0004)), '7D8398', '5F657C')
    s.put(pull * e(box(0, -.0232, .0040, .0050, .0020)), '7D8398', '5F657C')
    s.put(pull * e(box(.0003, -.0235, .0030, .0040, .0015)), '1FBFB6', '0B8F96')
    s.save(out, 'Jacket')
