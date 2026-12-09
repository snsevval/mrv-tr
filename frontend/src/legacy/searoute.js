// @ts-nocheck
/* Deniz rotası (yaklaşık): Natural Earth kara poligonları Mercator ızgarasına basılır, A* ile yalnız deniz hücrelerinden yol
   bulunur ve görüş hattıyla sadeleştirilir. Gerçek seyir izi (AIS) değildir; kayıtlardaki iki liman arasını karadan geçmeden çizer.
   Izgara Mercator'da olduğundan haritada düz çizilen her parça ızgarada da düzdür (karadan geçmez). */
const RAD = Math.PI / 180;
const mercY = lat => Math.log(Math.tan(Math.PI / 4 + Math.max(-85, Math.min(85, lat)) * RAD / 2)) / RAD;
const latOf = y => (2 * Math.atan(Math.exp(y * RAD)) - Math.PI / 2) / RAD;
const MAX_CELLS = 700;     // ızgaranın uzun kenarı (hücre)
const LAND_ALPHA = 150;    // kenar yumuşatmasında bu opaklığın üstü kara sayılır

let LAND = null;
/** Kara poligonlarını bir kez yükler (Mercator y ve sınır kutusuyla) */
export function loadLand(url) {
  if (!LAND) {
    LAND = fetch(url).then(r => r.ok ? r.json() : Promise.reject(new Error('land'))).then(gj => {
      const polys = [];
      for (const f of gj.features || []) {
        const g = f.geometry; if (!g) continue;
        for (const p of g.type === 'MultiPolygon' ? g.coordinates : g.type === 'Polygon' ? [g.coordinates] : []) {
          let x0 = Infinity, x1 = -Infinity, y0 = Infinity, y1 = -Infinity;
          const rings = p.map(r => r.map(([lon, lat]) => {
            const y = mercY(lat);
            if (lon < x0) x0 = lon; if (lon > x1) x1 = lon; if (y < y0) y0 = y; if (y > y1) y1 = y;
            return [lon, y];
          }));
          polys.push({ rings, x0, x1, y0, y1 });
        }
      }
      return polys;
    });
    LAND.catch(() => { LAND = null; });
  }
  return LAND;
}

const GRIDS = new Map();
function makeGrid(polys, x0, x1, y0, y1) {
  const key = `${x0},${x1},${y0},${y1}`;
  if (GRIDS.has(key)) return GRIDS.get(key);
  const cell = Math.max(x1 - x0, y1 - y0) / MAX_CELLS;
  const W = Math.ceil((x1 - x0) / cell), H = Math.ceil((y1 - y0) / cell), N = W * H;
  const cv = document.createElement('canvas'); cv.width = W; cv.height = H;
  const g = cv.getContext('2d', { willReadFrequently: true });
  g.fillStyle = '#000';
  for (const p of polys) {
    if (p.x1 < x0 || p.x0 > x1 || p.y1 < y0 || p.y0 > y1) continue;
    g.beginPath();
    for (const r of p.rings) r.forEach(([x, y], i) => { const px = (x - x0) / cell, py = (y1 - y) / cell; if (i) g.lineTo(px, py); else g.moveTo(px, py); });
    g.fill('evenodd');
  }
  const a = g.getImageData(0, 0, W, H).data;
  const land = new Uint8Array(N);
  for (let i = 0; i < N; i++) land[i] = a[i * 4 + 3] > LAND_ALPHA ? 1 : 0;
  // kıyı: karaya komşu deniz hücresi; rota mümkünse bunlardan uzak durur ve sadeleştirmede bunların içinden kestirmez
  const coast = new Uint8Array(N);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const i = y * W + x; if (land[i]) continue;
    for (let dy = -1; dy <= 1 && !coast[i]; dy++) for (let dx = -1; dx <= 1; dx++) {
      const xx = x + dx, yy = y + dy;
      if (xx >= 0 && yy >= 0 && xx < W && yy < H && land[yy * W + xx]) { coast[i] = 1; break; }
    }
  }
  // deniz bileşenleri: göller ve kapalı koylar ana denizden ayrılır; liman en büyük deniz bileşenine bağlanır
  const comp = new Int32Array(N).fill(-1), stack = new Int32Array(N);
  let main = -1, best = 0, id = 0;
  for (let s = 0; s < N; s++) {
    if (land[s] || comp[s] >= 0) continue;
    let top = 0, size = 0; stack[top++] = s; comp[s] = id;
    while (top) {
      const i = stack[--top], x = i % W; size++;
      const nb = [x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1, i - W, i + W];
      for (const j of nb) if (j >= 0 && j < N && !land[j] && comp[j] < 0) { comp[j] = id; stack[top++] = j; }
    }
    if (size > best) { best = size; main = id; }
    id++;
  }
  // satır başına gerçek uzunluk katsayısı (Mercator'da hücre boyu cos(enlem) ile küçülür)
  const k = new Float64Array(H);
  for (let y = 0; y < H; y++) k[y] = Math.cos(latOf(y1 - (y + 0.5) * cell) * RAD);
  const G = { x0, y1, cell, W, H, land, coast, comp, main, k, kMin: Math.min(...k) };
  GRIDS.set(key, G);
  return G;
}

// limana en yakın ana deniz hücresi (genişleyen kare halkalarla)
function snap(G, lon, y) {
  const { W, H } = G;
  const cx = Math.min(W - 1, Math.max(0, Math.floor((lon - G.x0) / G.cell))), cy = Math.min(H - 1, Math.max(0, Math.floor((G.y1 - y) / G.cell)));
  for (let r = 0; r < Math.max(W, H); r++) {
    let hit = -1, hd = Infinity;
    for (let dy = -r; dy <= r; dy++) for (let dx = -r; dx <= r; dx++) {
      if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
      const x = cx + dx, yy = cy + dy;
      if (x < 0 || yy < 0 || x >= W || yy >= H) continue;
      const i = yy * W + x;
      if (G.comp[i] === G.main && dx * dx + dy * dy < hd) { hd = dx * dx + dy * dy; hit = i; }
    }
    if (hit >= 0) return hit;
  }
  return -1;
}

function astar(G, s, t) {
  const { W, H, k, coast, land } = G, N = W * H;
  const gs = new Float64Array(N).fill(Infinity), from = new Int32Array(N).fill(-1), done = new Uint8Array(N);
  const hi = new Int32Array(N * 4), hf = new Float64Array(N * 4); let hn = 0;
  const push = (i, f) => { let c = hn++; hi[c] = i; hf[c] = f; while (c) { const p = (c - 1) >> 1; if (hf[p] <= hf[c]) break; [hi[p], hi[c]] = [hi[c], hi[p]]; [hf[p], hf[c]] = [hf[c], hf[p]]; c = p; } };
  const pop = () => {
    const r = hi[0]; hn--; hi[0] = hi[hn]; hf[0] = hf[hn];
    let c = 0;
    for (;;) { const l = 2 * c + 1, rr = l + 1; let m = c; if (l < hn && hf[l] < hf[m]) m = l; if (rr < hn && hf[rr] < hf[m]) m = rr; if (m === c) break; [hi[m], hi[c]] = [hi[c], hi[m]]; [hf[m], hf[c]] = [hf[c], hf[m]]; c = m; }
    return r;
  };
  const tx = t % W, ty = (t / W) | 0;
  const h = i => Math.hypot(i % W - tx, ((i / W) | 0) - ty) * G.kMin;
  gs[s] = 0; push(s, h(s));
  while (hn) {
    const i = pop(); if (done[i]) continue; done[i] = 1;
    if (i === t) break;
    if (hn > N * 4 - 9) return null;
    const x = i % W, y = (i / W) | 0;
    for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
      if (!dx && !dy) continue;
      const xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
      const j = yy * W + xx; if (land[j] || done[j]) continue;
      if (dx && dy && (land[y * W + xx] || land[yy * W + x])) continue;   // köşeden karaya sürtünme yok
      const c = gs[i] + (dx && dy ? Math.SQRT2 : 1) * k[yy] * (coast[j] ? 1.8 : 1);
      if (c < gs[j]) { gs[j] = c; from[j] = i; push(j, c + h(j)); }
    }
  }
  if (from[t] < 0 && s !== t) return null;
  const path = []; for (let i = t; i >= 0; i = i === s ? -1 : from[i]) path.push(i);
  return path.reverse();
}

// iki hücre arasındaki düz parça kara ya da kıyı hücresine değmiyor mu
function clear(G, a, b) {
  const { W } = G, ax = a % W + 0.5, ay = ((a / W) | 0) + 0.5, bx = b % W + 0.5, by = ((b / W) | 0) + 0.5;
  const n = Math.ceil(Math.hypot(bx - ax, by - ay) * 2);
  for (let s = 1; s < n; s++) {
    const i = Math.floor(ay + (by - ay) * s / n) * W + Math.floor(ax + (bx - ax) * s / n);
    if (i !== a && i !== b && (G.land[i] || G.coast[i])) return false;
  }
  return true;
}

function routeIn(polys, a, b, margin) {
  const ya = mercY(a[1]), yb = mercY(b[1]);
  const span = Math.max(Math.abs(a[0] - b[0]), Math.abs(ya - yb));
  const m = Math.max(2, span * margin);
  const x0 = Math.floor(Math.min(a[0], b[0]) - m), x1 = Math.ceil(Math.max(a[0], b[0]) + m);
  const y0 = Math.floor(Math.max(mercY(-80), Math.min(ya, yb) - m)), y1 = Math.ceil(Math.min(mercY(80), Math.max(ya, yb) + m));
  const G = makeGrid(polys, x0, x1, y0, y1);
  const s = snap(G, a[0], ya), t = snap(G, b[0], yb);
  if (s < 0 || t < 0) return null;
  const path = astar(G, s, t); if (!path) return null;
  const keep = [path[0]];
  for (let i = 0; i < path.length - 1;) {
    let j = i + 1;
    while (j + 1 < path.length && clear(G, path[i], path[j + 1])) j++;
    keep.push(path[j]); i = j;
  }
  const pt = i => [G.x0 + (i % G.W + 0.5) * G.cell, latOf(G.y1 - (((i / G.W) | 0) + 0.5) * G.cell)];
  return [a, ...keep.map(pt), b];
}

const ROUTES = new Map();
/** a → b ([boylam, enlem]) arası deniz rotası; bulunamazsa düz parça. Kara verisi yüklenmiş olmalı (loadLand) */
export function seaRoute(polys, a, b) {
  const key = `${a[0]},${a[1]}|${b[0]},${b[1]}`, rev = `${b[0]},${b[1]}|${a[0]},${a[1]}`;
  if (ROUTES.has(key)) return ROUTES.get(key);
  if (ROUTES.has(rev)) return ROUTES.get(rev).slice().reverse();
  let r = null;
  if (polys && (a[0] !== b[0] || a[1] !== b[1])) {
    try { r = routeIn(polys, a, b, 0.6) || routeIn(polys, a, b, 1.5); } catch { r = null; }
  }
  r = r || [a, b];
  ROUTES.set(key, r);
  return r;
}
