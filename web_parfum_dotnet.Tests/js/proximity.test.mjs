import test from 'node:test';
import assert from 'node:assert/strict';
import '../../web_parfum_dotnet/wwwroot/js/scent-geometry.js';
const G = globalThis.ScentGeometry;

const SIZE = { inner: 80, outer: 230, dot: 15 };
const HALF = Math.PI / 11;
const radius = p => Math.hypot(p.x, p.y);
const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);

function item(similarity, dominant, neighbour) {
  const families = Array(11).fill(0);
  if (dominant !== null) families[dominant] = 1.5;
  if (neighbour !== undefined) families[neighbour] = 1.2;
  return { similarity, dominant, families };
}

function assertInSector(point, family) {
  const turn = Math.atan2(point.y, point.x) - G.sectorAngle(family);
  const off = Math.atan2(Math.sin(turn), Math.cos(turn));
  assert.ok(Math.abs(off) <= HALF, `family ${family}: ${off}`);
}

function assertApart(points, least) {
  points.forEach((a, i) => points.slice(i + 1).forEach((b, j) =>
    assert.ok(distance(a, b) >= least, `${i} and ${i + 1 + j}: ${distance(a, b)}`)));
}

test('dot stays inside its family sector', () => {
  const dominants = [0, 0, 0, 5, 5, 10, 10, 10, 10, 7, 3, 1];
  const items = dominants.map((d, i) => item(0.95 - i * 0.04, d, (d + (i % 2 ? 1 : 10)) % 11));
  const { points } = G.placeNeighbors(items, SIZE);
  points.forEach((p, i) => assertInSector(p, dominants[i]));
  assertApart(points, 2 * SIZE.dot);
});

test('closer perfume is nearer the centre', () => {
  const { points, outer } = G.placeNeighbors([item(0.9, 1), item(0.6, 5), item(0.3, 8)], SIZE);
  const [a, b, c] = points.map(radius);
  assert.ok(a < b && b < c);
  assert.ok(Math.abs(a - 80) < 1e-6 && Math.abs(b - 155) < 1e-6 && Math.abs(c - 230) < 1e-6);
  assert.equal(outer, 230);
});

test('a crowded sector never puts a closer perfume further out', () => {
  // Kalabalık dilim dışa taşar; başka dilimdeki daha az benzeyen yine dışarıda kalmalı.
  const items = [...Array(8)].map((_, i) => item(0.9 - i * 0.001, 4)).concat(item(0.88, 9), item(0.5, 2));
  const radii = G.placeNeighbors(items, SIZE).points.map(radius);
  radii.slice(1).forEach((r, i) => assert.ok(r >= radii[i] - 1e-6, `${i + 1}: ${r} < ${radii[i]}`));
});

test('equal similarity gives finite distinct positions', () => {
  const { points, outer } = G.placeNeighbors([...Array(12)].map(() => item(0.8, 6)), SIZE);
  points.forEach(p => {
    assert.ok(Number.isFinite(p.x) && Number.isFinite(p.y));
    assertInSector(p, 6);
    assert.ok(radius(p) <= outer + 1e-6);
  });
  assertApart(points, 26);
});

test('two equal perfumes separate by angle before moving out', () => {
  const { points } = G.placeNeighbors([item(0.9, 1), item(0.5, 6), item(0.5, 6)], SIZE);
  assert.ok(Math.abs(radius(points[1]) - 230) < 1e-6);
  assert.ok(Math.abs(radius(points[2]) - 230) < 1e-6);
});

test('unknown family returns null', () => {
  const { points } = G.placeNeighbors([item(0.9, null), item(0.8, 2)], SIZE);
  assert.equal(points[0], null);
  assert.ok(points[1]);
  assert.deepEqual(G.placeNeighbors([item(0.9, null)], SIZE), { outer: 230, points: [null] });
});

test('spread keeps the first point and separates the rest inside the box', () => {
  const points = G.spread([...Array(9)].map(() => ({ x: 20, y: 20 })), { gap: 32, min: 20, max: 580 });
  assert.deepEqual(points[0], { x: 20, y: 20 });
  assertApart(points, 32);
  points.forEach(p => assert.ok(p.x >= 20 && p.x <= 580 && p.y >= 20 && p.y <= 580));
});

test('nearest picks the closest dot whose touch area holds the point', () => {
  const dots = [{ x: 0, y: 0, r: 10, hit: 20 }, { x: 25, y: 0, r: 10, hit: 20 }];
  assert.equal(G.nearest(dots, 11, 0), dots[0]);
  assert.equal(G.nearest(dots, 14, 0), dots[1]);
  assert.equal(G.nearest(dots, 60, 0), null);
});

test('a numbered dot wins over a nearer background dot, nothing under the selected one is picked', () => {
  const numbered = { id: 1, x: 0, y: 0, r: 13, hit: 24 };
  const selected = { id: null, x: 100, y: 0, r: 13, hit: 13 };
  const small = [{ id: 2, x: 20, y: 0, r: 3.5, hit: 24 }, { id: 3, x: 50, y: 0, r: 3.5, hit: 24 }, { id: 4, x: 105, y: 0, r: 3.5, hit: 24 }];
  const pick = x => G.pickDot([numbered, selected], small, x, 0)?.id;
  assert.equal(pick(20), 1);
  assert.equal(pick(30), 2);
  assert.equal(pick(38), 3);
  assert.equal(pick(104), null);
  assert.equal(pick(300), undefined);
});

test('hub name lines fit the hub at every font size', () => {
  const names = ['Alien', 'cool water ocean radiance', 'narciso rodriguez for her eau de parfum',
    'Emporio Armani   Stronger With You', 'Supercalifragilistic', 'Sauvage'];
  for (const font of [14, 17, 20.4]) {
    for (const name of names) {
      const radius = 3.2 * font;
      const lines = G.hubLines(name, radius, font);
      assert.ok(lines.length >= 1 && lines.length <= 3);
      lines.forEach(({ text, y }, i) => {
        const reach = Math.hypot(text.length * font * 0.3, Math.abs(y) + font * 0.36);
        assert.ok(reach <= radius, `${text} (${font}): ${reach} > ${radius}`);
        if (i) assert.ok(y - lines[i - 1].y >= 1.1 * font);
      });
    }
  }
  const texts = (name, font) => G.hubLines(name, 3.2 * font, font).map(l => l.text);
  assert.deepEqual(texts('Alien', 14), ['Alien']);
  assert.deepEqual(texts('cool water', 20), ['cool water']);
  assert.match(texts('narciso rodriguez for her eau de parfum', 14).at(-1), /…$/);
  assert.match(texts('Supercalifragilistic', 14)[0], /…$/);
});

test('latestOnly drops stale results', async () => {
  const jobs = [];
  const run = G.latestOnly(name => new Promise((resolve, reject) => jobs.push({ name, resolve, reject })));
  const first = run('a');
  const second = run('b');
  const third = run('c');
  jobs[2].resolve('c');
  jobs[0].resolve('a');
  jobs[1].reject(new Error('stale'));
  assert.deepEqual(await Promise.all([first, second, third]), [undefined, undefined, 'c']);
  const failing = run('d');
  jobs[3].reject(new Error('offline'));
  await assert.rejects(failing, /offline/);
});
