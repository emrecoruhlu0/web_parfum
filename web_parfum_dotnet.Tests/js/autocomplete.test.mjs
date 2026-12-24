import test from 'node:test';
import assert from 'node:assert/strict';
import '../../web_parfum_dotnet/wwwroot/js/perfume-autocomplete.js';
const { createSearch } = globalThis.PerfumeSearch;

const tick = () => new Promise(resolve => setTimeout(resolve, 5));

// Kutunun yerine geçen düz nesne; jobs yanıtların sırasını testin seçmesini sağlar.
function setup() {
  const box = { text: '', shown: null, picked: [], jobs: {} };
  box.search = createSearch({
    text: () => box.text,
    load: query => new Promise((resolve, reject) => { box.jobs[query] = { resolve, reject }; }),
    show: items => { box.shown = items; },
    hide: () => { box.shown = null; },
    pick: item => { box.picked.push(item); },
    delay: 0,
  });
  box.type = async text => { box.text = text; box.search.start(); await tick(); };
  box.answer = async (query, items) => { box.jobs[query].resolve(items); await tick(); };
  return box;
}

test('shows results and Enter picks the highlighted row', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1', 'a2']);
  assert.deepEqual(box.shown, ['a1', 'a2']);
  assert.equal(box.search.enter(1), true);
  assert.deepEqual(box.picked, ['a2']);
});

test('a slow old response does not replace newer rows', async () => {
  const box = setup();
  await box.type('sauvage');
  await box.type('alien');
  await box.answer('alien', ['a1']);
  await box.answer('sauvage', ['s1']);
  assert.deepEqual(box.shown, ['a1']);
});

test('Enter during a pending query waits and picks its first row', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1', 'a2']);
  await box.type('sauvage');
  assert.equal(box.search.enter(1), true);
  assert.deepEqual(box.picked, []);
  await box.answer('sauvage', ['s1', 's2']);
  assert.deepEqual(box.picked, ['s1']);
  assert.equal(box.search.waiting(), false);
});

test('typing on after Enter forgets the Enter', async () => {
  const box = setup();
  await box.type('ali');
  box.search.enter(0);
  await box.type('alien');
  await box.answer('ali', ['x']);
  await box.answer('alien', ['a1']);
  assert.deepEqual(box.picked, []);
  assert.deepEqual(box.shown, ['a1']);
});

test('clearing the box drops the pending response and the rows', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1']);
  await box.type('sauvage');
  await box.type('');
  await box.answer('sauvage', ['s1']);
  assert.equal(box.shown, null);
  assert.equal(box.search.enter(0), false); // boş kutuda Enter formundur
  assert.deepEqual(box.picked, []);
});

test('reset, pick and a box emptied by the page drop the pending response', async () => {
  const box = setup();
  await box.type('alien');
  box.search.cancel();
  await box.answer('alien', ['a1']);
  assert.equal(box.shown, null);

  await box.type('sauvage');
  box.text = '';
  box.search.enter(0);
  await box.answer('sauvage', ['s1']);
  assert.equal(box.shown, null);
  assert.deepEqual(box.picked, []);
});

test('a second Enter after a pick neither picks again nor submits the form', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1']);
  box.search.enter(0);
  assert.equal(box.search.enter(0), true);
  assert.deepEqual(box.picked, ['a1']);
});

test('a failed query hides the old rows and leaves none to pick', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1']);
  await box.type('sauvage');
  box.search.enter(0);
  await box.answer('sauvage', null);
  assert.equal(box.shown, null);
  box.search.enter(0);
  assert.deepEqual(box.picked, []);
  // Yeniden yazınca arama sürer.
  await box.type('dior');
  await box.answer('dior', ['d1']);
  assert.deepEqual(box.shown, ['d1']);
});

test('no results are shown even when Enter waited', async () => {
  const box = setup();
  await box.type('zzz');
  box.search.enter(0);
  await box.answer('zzz', []);
  assert.deepEqual(box.shown, []);
  assert.deepEqual(box.picked, []);
});

test('Enter in a box emptied by the page does not pick an old row', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1']);
  box.text = ''; // pencere kapanıp başka bir parfümle açıldı
  assert.equal(box.search.enter(0), false);
  assert.deepEqual(box.picked, []);
  assert.equal(box.shown, null);
});

test('Enter right after a pick that empties the box does not submit the form', async () => {
  const box = setup();
  await box.type('alien');
  await box.answer('alien', ['a1']);
  box.search.enter(0);
  box.text = ''; // seçim etikete taşındı
  assert.equal(box.search.enter(0), true);
  assert.deepEqual(box.picked, ['a1']);
});
