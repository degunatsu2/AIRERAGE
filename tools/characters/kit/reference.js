// 手本のモデルを、公開のビューワー（phoshco.github.io/model-viewer）の画面で見る道具。
// ★ 画面で見て、比率を測って学ぶだけに使う。形・絵のデータを保存したり、輪郭をなぞったりしない。撮った画像はリポジトリに入れない（docs/27 の 2 章）。
// node reference.js 出力の頭 "棚:名前[:何番目]" …    棚: 0 原神・1 スターレイル・2 ゼンレスゾーンゼロ・w 鳴潮・n NTE
//   できる絵: _list（検索の結果。違うモデルを開いていないか確かめる）・_a 正面・_b 骨の点つき・_45・_90（横）。1 体 約 90 秒
//   VIEWS=0,30,45,60,90 で向きを、SIZE=1500x3200 で大きさを変える
const { chromium } = require('playwright');
const SHELF = t => t === 'w' ? [173, 155] : t === 'n' ? [221, 155] : [230 + 178 * Number(t), 50];
(async () => {
  const [, , out, ...chars] = process.argv;
  const [W, H] = (process.env.SIZE || '1500x3200').split('x').map(Number), views = (process.env.VIEWS || '0,45,90').split(',').map(Number), wait = Number(process.env.WAIT || 3500);
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-webgl', '--ignore-gpu-blocklist', '--enable-unsafe-swiftshader'] });
  for (const c of chars) {
    const p = await b.newPage({ viewport: { width: 1000, height: 700 } });
    try {
      const [shelf, name, idx = '0'] = c.split(':'), i = Number(idx), n = `${out}_${name.replace(/[ .]/g, '')}`;
      await p.goto('https://phoshco.github.io/model-viewer/', { waitUntil: 'domcontentloaded', timeout: 60000 });
      await p.waitForTimeout(6000);
      await p.mouse.click(35, 35); await p.waitForTimeout(1200);                                              // 左上のメニュー
      await p.mouse.click(...SHELF(shelf)); await p.waitForTimeout(2200);
      await p.mouse.click(315, 155); await p.waitForTimeout(300); await p.keyboard.type(name, { delay: 40 }); await p.waitForTimeout(1200);
      await p.screenshot({ path: n + '_list.png' });
      await p.mouse.click(215 + 142 * (i % 5), 255 + 142 * Math.floor(i / 5)); await p.waitForTimeout(9000);
      const shot = async s => { await p.setViewportSize({ width: W, height: H }); await p.waitForTimeout(wait); await p.screenshot({ path: `${n}_${s}.png` }); };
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
        await shot(v === 0 ? 'a' : String(v));
        if (v === 0) { await p.mouse.click(85, 185); await p.waitForTimeout(wait); await p.screenshot({ path: n + '_b.png' }); await p.mouse.click(85, 185); await p.waitForTimeout(600); }   // 骨の点を出す・消す
      }
      console.log(n, new Date().toISOString().slice(11, 19));
    } catch (e) { console.log(c, String(e).slice(0, 200)); }
    await p.close();
  }
  await b.close();
})();
