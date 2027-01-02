"""効果音を 1 音ずつ測る: /opt/airerage-audio/bin/python tools/audio/se_report.py 音.wav … [--sheet 一覧.png]

耳の代わりに数字と絵で確かめる（docs/18 4.22）。表の列:
- 長さ（秒）、山（いちばん大きい所。ミリ秒）、頭（山の 10% から 90% まで上がる時間。ミリ秒。短いほど硬い）
- 大きさ（0.1 秒の平均で見た聞こえの大きさ。LUFS と同じ目盛り）、頂点（dBFS）
- 帯域の割合（％）: 低 〜150・中低 〜600・中 〜2.4k・高 〜7k・最高 7k〜
- 高さ: 強い音の高さ 3 つ（音の名前）。
--sheet は、波形と、時間ごとの帯域の絵（スペクトログラム）を並べる。
"""

import argparse
import os
import sys

import numpy as np
import soundfile as sf

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from airerage_audio import foley  # noqa: E402

BANDS = (("低", 20, 150), ("中低", 150, 600), ("中", 600, 2400), ("高", 2400, 7000), ("最高", 7000, 20000))
NAMES = ("C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B")


def load(path):
    data, rate = sf.read(path, dtype="float64", always_2d=True)
    if data.shape[1] == 1:
        data = np.repeat(data, 2, axis=1)
    if rate != foley.SR:
        import soxr
        data = soxr.resample(data, rate, foley.SR)
    return data[:, :2]


def note_of(hz):
    midi = int(round(69 + 12 * np.log2(hz / 440.0)))
    cents = 100 * (69 + 12 * np.log2(hz / 440.0) - midi)
    return f"{NAMES[midi % 12]}{midi // 12 - 1}{cents:+.0f}"


def pitches(a, count=3):
    mono = a.mean(axis=1)
    top = foley.peak_index(a)
    part = mono[top + int(0.004 * foley.SR): top + int(0.30 * foley.SR)]
    if len(part) < 512:
        return []
    size = 1 << 16
    spectrum = np.abs(np.fft.rfft(part * np.hanning(len(part)), size))
    hz = np.fft.rfftfreq(size, 1 / foley.SR)
    spectrum[hz < 60] = 0
    found = []
    work = spectrum.copy()
    for _ in range(count):
        k = int(np.argmax(work))
        if work[k] < spectrum.max() * 0.16:
            break
        found.append(hz[k])
        work[np.abs(hz - hz[k]) < max(25.0, hz[k] * 0.03)] = 0
    return found


def measure(a):
    level = np.abs(a).max(axis=1)
    n = max(1, int(0.001 * foley.SR))
    smooth = np.convolve(level, np.ones(n) / n, mode="same")
    top = foley.peak_index(a)
    peak = smooth[max(0, top - n): top + n + 1].max()
    before = smooth[: top + 1]
    low = np.nonzero(before < peak * 0.1)[0]
    high = np.nonzero(before >= peak * 0.9)[0]
    start = low[-1] if len(low) else 0
    rise = ((high[high >= start][0] if len(high[high >= start]) else top) - start) / foley.SR * 1000
    power = np.abs(np.fft.rfft(a.mean(axis=1))) ** 2
    hz = np.fft.rfftfreq(len(a), 1 / foley.SR)
    total = power[(hz > 20) & (hz < 20000)].sum() + 1e-12
    share = [100 * power[(hz >= lo) & (hz < hi)].sum() / total for _, lo, hi in BANDS]
    return {
        "seconds": len(a) / foley.SR, "peak_ms": top / foley.SR * 1000, "rise_ms": rise, "loud": foley.loudness(a),
        "top": 20 * np.log10(np.abs(a).max() + 1e-9), "bands": share, "pitch": [note_of(h) for h in pitches(a)],
    }


def sheet(items, out):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    cols = 4
    rows = (len(items) + cols - 1) // cols
    fig, axes = plt.subplots(rows * 2, cols, figsize=(cols * 4.4, rows * 3.3), gridspec_kw={"height_ratios": [1, 2.4] * rows}, squeeze=False)
    for ax in axes.flat:
        ax.axis("off")
    for i, (name, a) in enumerate(items):
        r, c = divmod(i, cols)
        t = np.arange(len(a)) / foley.SR
        wave, spec = axes[r * 2][c], axes[r * 2 + 1][c]
        wave.axis("on")
        spec.axis("on")
        wave.plot(t, a[:, 0], lw=0.4, color="#2a78d6")
        wave.plot(t, a[:, 1], lw=0.4, color="#eb6834", alpha=0.6)
        wave.set_xlim(0, t[-1])
        wave.set_ylim(-1, 1)
        wave.set_xticks([])
        wave.set_yticks([])
        wave.set_title(name, fontsize=9)
        size = 512
        x = np.pad(a.mean(axis=1), (size // 2, size))
        hop = max(32, len(a) // 500)
        frames = np.lib.stride_tricks.sliding_window_view(x, size)[::hop] * np.hanning(size)
        z = 20 * np.log10(np.abs(np.fft.rfft(frames, 2048, axis=1)) + 1e-6)
        f = np.fft.rfftfreq(2048, 1 / foley.SR)
        grid = np.geomspace(50, 20000, 180)
        image = np.stack([np.interp(grid, f, row) for row in z], axis=1)
        spec.imshow(image, origin="lower", aspect="auto", extent=(0, len(image[0]) * hop / foley.SR, 0, 1), cmap="magma", vmin=image.max() - 70, vmax=image.max())
        spec.set_yticks([np.log(h / 50) / np.log(400) for h in (100, 300, 1000, 3000, 10000)], ["100", "300", "1k", "3k", "10k"], fontsize=6)
        spec.tick_params(axis="x", labelsize=6)
        spec.set_xlim(0, t[-1])
    fig.tight_layout(pad=0.4)
    fig.savefig(out, dpi=80)
    print(out)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("files", nargs="+")
    parser.add_argument("--sheet")
    args = parser.parse_args()
    items = []
    print(f"{'':26s}  長さ   山   頭  大きさ  頂点   低 中低  中  高 最高  高さ")
    for path in args.files:
        a = load(path)
        name = os.path.splitext(os.path.basename(path))[0]
        items.append((name, a))
        m = measure(a)
        bands = " ".join(f"{v:3.0f}" for v in m["bands"])
        print(f"{name[:26]:26s} {m['seconds']:5.2f} {m['peak_ms']:4.0f} {m['rise_ms']:4.1f} {m['loud']:6.1f} {m['top']:5.1f}  {bands}  {' '.join(m['pitch'])}")
    if args.sheet:
        sheet(items, args.sheet)


if __name__ == "__main__":
    main()
