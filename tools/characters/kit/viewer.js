// VRM ビューワー（3d-modely.com）で、動きの決まった時刻を撮る。時計を自分で進めるので、描画の遅さに左右されない。
// node viewer.js 出力の頭 ファイル.vrm 動き "高さ,距離" 向き "秒,秒,…"   （モデルはこの PC の中で開くだけで、送られない）
// カメラは約 10 度見下ろす。画面の真ん中に来る高さは「高さ − 距離 × 0.18」（目 1.41 m を真ん中にするなら、距離 0.6 で高さ 1.52）
const { chromium } = require('playwright');
(async () => {
  const [, , out, file, mo, cam, view, ts] = process.argv;
  const W = Number(process.env.VW || 1300), H = Number(process.env.VH || 900);
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-webgl', '--ignore-gpu-blocklist', '--enable-unsafe-swiftshader'] });
  const p = await b.newPage({ viewport: { width: W, height: H }, deviceScaleFactor: Number(process.env.DSF || 1), locale: 'ja-JP' });
  await p.addInitScript(() => {
    let t = 0, manual = false; const real = performance.now.bind(performance); const q = [];
    window.__step = (ms, n) => new Promise(res => {
      let i = 0;
      const f = () => { if (i++ >= n) return res(); t += ms; const c = q.splice(0); c.forEach(g => g(t)); setTimeout(f, 1); };
      f();
    });
    window.__manual = () => { t = real(); manual = true; };
    performance.now = () => manual ? t : (t = real());
    window.requestAnimationFrame = cb => { if (manual) { q.push(cb); return q.length; } return setTimeout(() => { if (manual) q.push(cb); else cb(performance.now()); }, 120); };
    window.cancelAnimationFrame = id => clearTimeout(id);
  });
  await p.goto('https://3d-modely.com/vrm-viewer/', { waitUntil: 'domcontentloaded', timeout: 60000 });
  await p.waitForTimeout(3500);
  for (const x of await p.$$('input[type=file]')) {
    const a = (await x.getAttribute('accept')) || '';
    if (a.split(',').map(s => s.trim()).includes('.vrm')) { await x.setInputFiles(file); break; }
  }
  await p.waitForTimeout(Number(process.env.LOAD || 9000));
  const btn = t => p.locator('button').filter({ hasText: new RegExp('^\\s*' + t + '\\s*$') }).first();
  await btn('カメラ').click(); await p.waitForTimeout(200); await btn(view).click(); await p.waitForTimeout(300);
  const [h, d] = cam.split(',');
  for (const [k, v] of [['カメラの高さ', h], ['モデルからの距離', d]]) {
    const e = p.locator('input[type=number][aria-label="' + k + '"]');
    await e.fill(v); await e.press('Enter'); await p.waitForTimeout(200);
  }
  await btn('動き').click(); await p.waitForTimeout(200);
  await p.evaluate(() => window.__manual());
  await btn(mo).click(); await p.waitForTimeout(900);          // 動きのファイルを読む間、時計は止まる
  let now = 0;
  for (const s of ts.split(',').map(Number)) {
    const n = Math.round((s - now) * 1000 / 50);
    await p.evaluate(k => window.__step(50, k), n); now = s;
    await p.screenshot({ path: `${out}_${String(s).replace('.', 'p')}.png`, clip: { x: 376, y: 0, width: W - 376, height: H - 70 } });
  }
  await b.close();
})().catch(e => { console.log(String(e).slice(0, 300)); process.exit(1); });
