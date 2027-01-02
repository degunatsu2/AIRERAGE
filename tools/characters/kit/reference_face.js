// 手本のモデルの顔を、公開のビューワー（phoshco.github.io/model-viewer）の画面で、顔の高さのカメラから見る道具。
// ★ 画面で見て、比率を測って学ぶだけに使う。形・絵のデータを保存したり、輪郭をなぞったりしない。撮った画像はリポジトリに入れない（docs/27 2.2）
// node reference_face.js 出力の頭 "棚:名前[:何番目]" …    棚: 0 原神・1 スターレイル・2 ゼンレスゾーンゼロ・w 鳴潮・n NTE
//   reference.js はカメラが腰の高さにあり、顔を見上げた絵になる（あごが短く、目が低く見える）。こちらは、右ボタンで引いてカメラを目の高さまで上げ、
//   ホイールで近づけてから撮る。できる絵: 出力_名前_<角度>.png（1000 × 1080。顔が真ん中で、カメラの高さは上から 620 画素）。VIEWS で角度、ZOOM でホイールの回数（2 = 距離 1.6 m ほど）
//   画角は縦 45.8 度（0.8 ラジアン）、距離は 30 単位（1 単位 = 8 cm）から始まる。自分のモデルは、facecheck.py が同じカメラの条件に直して比べる
const { chromium } = require('playwright');
const SHELF = t => t === 'w' ? [173, 155] : t === 'n' ? [221, 155] : [230 + 178 * Number(t), 50];
const UNIT = 25.367;                                           // 始めの画面の縦に映る高さ（単位）

// 画面の絵から、真ん中の列で肌の色が続く所（顔）を探す。返り値は、縦の割合（0 = 上）
const findFace = async (probe, png) => probe.evaluate(async url => {
  const im = new Image(); im.src = url; await im.decode();
  const c = document.createElement('canvas'); c.width = im.width; c.height = im.height;
  const g = c.getContext('2d'); g.drawImage(im, 0, 0);
  const W = im.width, H = im.height, x0 = Math.round(W / 2 - H * .012), n = Math.round(H * .024), d = g.getImageData(x0, 0, n, H).data;
  let run = 0, best = null;
  for (let y = 0; y < H * .6; y++) {
    let k = 0;
    for (let x = 0; x < n; x++) { const i = (y * n + x) * 4, [r, v, b] = [d[i], d[i + 1], d[i + 2]]; if (r > 170 && r >= v + 7 && v >= b - 4 && v - b < 26 && b > 110) k++; }
    run = k > n * .55 ? run + 1 : 0;
    if (run > H * .012) { best = (y - run / 2) / H; break; }
  }
  return best;
}, 'data:image/png;base64,' + png.toString('base64'));

(async () => {
  const [, , out, ...chars] = process.argv;
  const views = (process.env.VIEWS || '0,30,45,60,90').split(',').map(Number), zoom = Number(process.env.ZOOM || 2), wait = Number(process.env.WAIT || 3500), S = 1400, V = 3600;
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-webgl', '--ignore-gpu-blocklist', '--enable-unsafe-swiftshader'] });
  const probe = await b.newPage();
  for (const c of chars) {
    const p = await b.newPage({ viewport: { width: 1000, height: 700 } });
    try {
      const [shelf, name, idx = '0'] = c.split(':'), i = Number(idx), n = `${out}_${name.replace(/[ .]/g, '')}`;
      await p.goto('https://phoshco.github.io/model-viewer/', { waitUntil: 'domcontentloaded', timeout: 60000 });
      await p.waitForTimeout(6000);
      await p.mouse.click(35, 35); await p.waitForTimeout(1200);
      await p.mouse.click(...SHELF(shelf)); await p.waitForTimeout(2200);
      await p.mouse.click(315, 155); await p.waitForTimeout(300); await p.keyboard.type(name, { delay: 40 }); await p.waitForTimeout(1200);
      await p.screenshot({ path: n + '_list.png' });
      await p.mouse.click(215 + 142 * (i % 5), 255 + 142 * Math.floor(i / 5)); await p.waitForTimeout(9000);
      const pan = async dy => {                                 // 右ボタンで dy 単位だけ、カメラを上げる（1 単位 = 58 画素）
        for (let left = dy * 58; Math.abs(left) > 2;) {
          const q = Math.max(-300, Math.min(300, left)), y0 = q > 0 ? 200 : 520;
          await p.mouse.move(700, y0); await p.mouse.down({ button: 'right' });
          for (let k = 1; k <= 12; k++) { await p.mouse.move(700, y0 + q * k / 12); await p.waitForTimeout(40); }
          await p.mouse.up({ button: 'right' }); await p.waitForTimeout(1600);
          left -= q;
        }
      };
      const at = async () => { const q = await findFace(probe, await p.screenshot()); return q === null ? null : (.5 - q) * UNIT; };
      for (let k = 0; k < 3; k++) {
        const d = await at();
        if (d === null) { if (!k) await pan(8.5); continue; }
        if (Math.abs(d) < .12) break;
        await pan(d);
      }
      await p.mouse.move(500, 350);
      for (let k = 0; k < zoom; k++) { await p.mouse.wheel(0, -120); await p.waitForTimeout(500); }
      await p.waitForTimeout(1200);
      const turn = async deg => {                                                                           // 左ボタンで引くと回る。小さい画面で回すと速い
        await p.setViewportSize({ width: 300, height: 300 }); await p.waitForTimeout(700);
        for (let left = -deg / .28648; Math.abs(left) > .5;) {                                                // 1 画素 = 0.005 ラジアン（ビューワーのカメラの式。1 周で元に戻ることを確かめた）
          const dx = Math.max(-260, Math.min(260, left)), x = 150 - dx / 2;
          await p.mouse.move(x, 150); await p.mouse.down();
          for (let q = 1; q <= 10; q++) { await p.mouse.move(x + dx * q / 10, 150); await p.waitForTimeout(40); }
          await p.mouse.up(); await p.waitForTimeout(1800);
          left -= dx;
        }
      };
      let now = 0;
      for (const v of views) {
        if (v !== now) { await turn(v - now); now = v; }
        await p.setViewportSize({ width: S, height: V }); await p.waitForTimeout(wait);
        await p.screenshot({ path: `${n}_${v}.png`, clip: { x: (S - 1000) / 2, y: V / 2 - 620, width: 1000, height: 1080 } });
      }
      console.log(n, new Date().toISOString().slice(11, 19));
    } catch (e) { console.log(c, String(e).slice(0, 200)); }
    await p.close();
  }
  await b.close();
})();
