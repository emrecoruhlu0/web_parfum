import test from 'node:test';
import assert from 'node:assert/strict';
import '../../web_parfum_dotnet/wwwroot/js/scent-geometry.js';
const G = globalThis.ScentGeometry;

test('first family points up and order is clockwise', () => {
  assert.ok(Math.abs(G.sectorAngle(0) + Math.PI / 2) < 1e-9);
  assert.ok(G.sectorAngle(1) > G.sectorAngle(0));
  assert.ok(Math.abs(G.sectorAngle(11) - G.sectorAngle(0) - 2 * Math.PI) < 1e-9);
});
test('fill radii', () => {
  assert.deepEqual(G.fillRadii([4, 1, 0], 20, 100), [100, 60, 20]);
  assert.deepEqual(G.fillRadii([0, 0], 20, 100), [20, 20]);
});
