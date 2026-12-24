// Koku çizimleri: her fonksiyon verilen veriden yeni bir SVG öğesi döndürür.
(function () {
    const SVG_NS = 'http://www.w3.org/2000/svg';
    const G = globalThis.ScentGeometry;

    // ScentFamily.All ile aynı sıra ve renkler (testle denetlenir).
    const FAMILIES = [
        { name: 'Narenciye', hex: '#f5b441' },
        { name: 'Meyvemsi', hex: '#e25c4a' },
        { name: 'Çiçeksi', hex: '#e688b5' },
        { name: 'Pudralı, misk', hex: '#dbb5ad' },
        { name: 'Tatlı', hex: '#e0c084' },
        { name: 'Amber', hex: '#c97f2e' },
        { name: 'Baharatlı', hex: '#c84630' },
        { name: 'Odunsu', hex: '#8b5e3c' },
        { name: 'Deri, duman', hex: '#6f6a75' },
        { name: 'Yeşil', hex: '#7bb661' },
        { name: 'Ferah', hex: '#4aa3df' },
    ];
    const RANK_WEIGHTS = [1.00, 0.84, 0.68, 0.52, 0.36];
    const UNKNOWN_HEX = '#b9b3c6';

    let clipId = 0;

    function el(tag, attrs, text) {
        const node = document.createElementNS(SVG_NS, tag);
        for (const [key, value] of Object.entries(attrs || {})) node.setAttribute(key, value);
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function svg(width, height, label) {
        return el('svg', { viewBox: `0 0 ${width} ${height}`, role: 'img', 'aria-label': label });
    }

    // Şişe: kapak, boyun ve katmanların kırpıldığı gövde. layers: [{ weight, colors }]
    function bottle(root, layers) {
        const body = { x: 10, y: 52, width: 130, height: 220, rx: 26 };
        const id = `scent-bottle-${++clipId}`;
        const clip = el('clipPath', { id });
        clip.append(el('rect', body));
        root.append(clip,
            el('rect', { class: 'scent-cap', x: 48, y: 4, width: 54, height: 30, rx: 6 }),
            el('rect', { class: 'scent-neck', x: 60, y: 34, width: 30, height: 18 }));

        const fill = el('g', { 'clip-path': `url(#${id})` });
        const total = layers.reduce((sum, l) => sum + l.weight, 0);
        const bands = [];
        let y = body.y;
        for (const layer of layers) {
            const height = body.height * layer.weight / total;
            const stripe = body.width / layer.colors.length;
            layer.colors.forEach((color, i) => fill.append(el('rect', {
                x: body.x + i * stripe, y, width: stripe + 0.5, height: height + 0.5, fill: color,
            })));
            if (bands.length) fill.append(el('line', { class: 'scent-divider', x1: body.x, x2: body.x + body.width, y1: y, y2: y }));
            bands.push({ y, height });
            y += height;
        }
        root.append(fill, el('rect', { class: 'scent-glass', ...body }));
        return bands;
    }

    function noteBottle(layers) {
        const root = svg(150, 280, `Nota şişesi: ${layers.map(l => l.label).join(', ')}`);
        bottle(root, layers.map(l => ({ weight: 1, colors: l.colors })));
        return root;
    }

    // Şişenin yanındaki yere sığmayan ad kısaltılır; tamı akor etiketlerinde yazar.
    const MAX_NAME = 20;
    const shorten = name => name.length > MAX_NAME ? `${name.slice(0, MAX_NAME - 1).trimEnd()}…` : name;

    // Akor şişesinde nota yazısı olmadığı için her katmanın adı yanına yazılır.
    // Küçük kartta yazı okunmayacağı için labels: false ile yalnız şişe çizilir.
    function accordBottle(accords, { labels = true } = {}) {
        const root = svg(labels ? 320 : 150, 280, `Akor şişesi: ${accords.map(a => a.name).join(', ')}`);
        const bands = bottle(root, accords.map((a, rank) => ({
            weight: RANK_WEIGHTS[rank],
            colors: [a.family === null ? UNKNOWN_HEX : FAMILIES[a.family].hex],
        })));
        if (labels) bands.forEach((band, i) => root.append(el('text', {
            class: 'scent-accord-name', x: 152, y: band.y + band.height / 2, 'dominant-baseline': 'central',
        }, shorten(accords[i].name))));
        return root;
    }

    // Çark ve imza ortak tuvali. Dar ekranda aile adları yerine numara gösterilir
    // (bkz. setCompact); numaraların karşılığı çizimin altındaki listededir.
    const CENTER = { x: 212, y: 150 };
    const INNER = 24;
    const OUTER = 104;
    const HALF = Math.PI / FAMILIES.length;
    const FULL_BOX = '0 18 424 264';
    const COMPACT_BOX = `${CENTER.x - 132} ${CENTER.y - 132} 264 264`;

    const point = (angle, radius, center = CENTER) =>
        [center.x + Math.cos(angle) * radius, center.y + Math.sin(angle) * radius];
    const xy = (angle, radius, center) => point(angle, radius, center).map(n => n.toFixed(2)).join(' ');

    function radial(families, title) {
        const present = families
            .map((weight, i) => ({ weight, i }))
            .filter(f => f.weight > 0)
            .sort((a, b) => b.weight - a.weight);
        const root = svg(424, 264, `${title}: ${present.map(f => FAMILIES[f.i].name).join(', ')}`);

        FAMILIES.forEach((family, i) => {
            const angle = G.sectorAngle(i);
            const on = families[i] > 0;
            const [x, y] = point(angle, OUTER + 12);
            const cos = Math.cos(angle);
            root.append(el('text', {
                class: on ? 'scent-label scent-label--on' : 'scent-label',
                x, y, 'dominant-baseline': 'central',
                'text-anchor': cos > 0.25 ? 'start' : cos < -0.25 ? 'end' : 'middle',
            }, family.name));
            if (on) {
                const [nx, ny] = point(angle, OUTER + 15);
                root.append(el('text', {
                    class: 'scent-number', x: nx, y: ny, 'dominant-baseline': 'central', 'text-anchor': 'middle',
                }, i + 1));
            }
        });
        return root;
    }

    function sector(angle, radius, inner = INNER, center = CENTER) {
        const a = angle - HALF + 0.02;
        const b = angle + HALF - 0.02;
        return `M ${xy(a, inner, center)} L ${xy(a, radius, center)} A ${radius} ${radius} 0 0 1 ${xy(b, radius, center)}`
            + ` L ${xy(b, inner, center)} A ${inner} ${inner} 0 0 0 ${xy(a, inner, center)} Z`;
    }

    function petal(angle, radius) {
        const side = radius * 0.62;
        return `M ${xy(angle, 0)} C ${xy(angle - HALF * 1.5, side)} ${xy(angle - HALF * 0.7, radius)} ${xy(angle, radius)}`
            + ` C ${xy(angle + HALF * 0.7, radius)} ${xy(angle + HALF * 1.5, side)} ${xy(angle, 0)} Z`;
    }

    function wheel(families) {
        const root = radial(families, 'Koku çarkı');
        const radii = G.fillRadii(families, INNER, OUTER);
        FAMILIES.forEach((family, i) => {
            const angle = G.sectorAngle(i);
            root.append(el('path', { d: sector(angle, OUTER), fill: family.hex, 'fill-opacity': 0.16 }));
            if (families[i] > 0) root.append(el('path', { d: sector(angle, radii[i]), fill: family.hex }));
        });
        return root;
    }

    function signature(families) {
        const root = radial(families, 'Koku imzası');
        const radii = G.fillRadii(families, INNER, OUTER);
        root.append(el('circle', { class: 'scent-ring', cx: CENTER.x, cy: CENTER.y, r: OUTER }));
        FAMILIES.forEach((family, i) => {
            const angle = G.sectorAngle(i);
            const [x2, y2] = point(angle, OUTER);
            root.append(el('line', { class: 'scent-ray', x1: CENTER.x, y1: CENTER.y, x2, y2 }));
        });
        FAMILIES.forEach((family, i) => {
            if (families[i] > 0) {
                root.append(el('path', { d: petal(G.sectorAngle(i), radii[i]), fill: family.hex, 'fill-opacity': 0.88 }));
            }
        });
        root.append(el('circle', { class: 'scent-core', cx: CENTER.x, cy: CENTER.y, r: 6 }));
        return root;
    }

    // Aile adları 11 px'in altına inecekse çizim numaralı, kare görünüme geçer.
    const FULL_MIN_WIDTH = Math.ceil(424 * 11 / 14);
    function setCompact(root, compact) {
        root.classList.toggle('scent-compact', compact);
        root.setAttribute('viewBox', compact ? COMPACT_BOX : FULL_BOX);
    }

    // --- Yakınlık sayfası: basılabilen noktalar ---

    const ORIGIN = { x: 0, y: 0 };
    const MAP_NEIGHBORS = 8;
    const LIGHT_TEXT = new Set([6, 7, 8]); // beyaz yazının daha iyi okunduğu koyu aileler
    const hexOf = family => family === null ? UNKNOWN_HEX : FAMILIES[family].hex;
    const fullName = perfume => `${perfume.name}, ${perfume.brand}`;

    // Dar ekranda çizim en az 300 px genişler: yazı 11 px'in, tıklama alanı 40 px'in altına inmez.
    const NARROW = 300;
    const textSize = (box, compact) => compact ? Math.max(14, 11.5 * box / NARROW) : 14;
    const hitRadius = (box, compact) => compact ? 21 * box / NARROW : 26;

    function pickableSvg(box, label, compact) {
        const root = svg(box.width, box.height, label);
        root.setAttribute('viewBox', `${box.x} ${box.y} ${box.width} ${box.height}`);
        root.setAttribute('role', 'group'); // img olsaydı içindeki düğmeler okunmazdı
        root.style.fontSize = `${textSize(box.width, compact)}px`;
        return root;
    }

    const emitPick = (node, id) =>
        node.dispatchEvent(new CustomEvent('scent-pick', { bubbles: true, detail: { id } }));

    // Alanlar üst üste gelebildiği için basılan öğe değil, en yakın nokta seçilir.
    // id'si null olan nokta seçilmez, yalnız altındakileri örter.
    function listenPicks(root, dots, background = []) {
        root.addEventListener('click', e => {
            // Ekran okuyucunun ya da click() çağrısının koordinatı yoktur (0, 0).
            if (!e.clientX && !e.clientY) {
                const target = e.target.closest('[data-id]');
                if (target) emitPick(root, Number(target.dataset.id));
                return;
            }
            const at = new DOMPoint(e.clientX, e.clientY).matrixTransform(root.getScreenCTM().inverse());
            const dot = G.pickDot(dots, background, at.x, at.y);
            if (dot && dot.id !== null) emitPick(root, dot.id);
        });
        root.addEventListener('keydown', e => {
            const target = e.target.closest('[data-id]');
            if (!target || (e.key !== 'Enter' && e.key !== ' ')) return;
            e.preventDefault();
            emitPick(root, Number(target.dataset.id));
        });
    }

    function numberedDot(perfume, number, { x, y, r, hit }) {
        const group = el('g', {
            class: 'scent-dot', tabindex: 0, role: 'button', 'aria-label': fullName(perfume), 'data-id': perfume.id,
        });
        group.append(
            el('title', {}, `${number}. ${fullName(perfume)}`),
            el('circle', { class: 'scent-hit', cx: x, cy: y, r: hit }),
            el('circle', { class: 'scent-dot-face', cx: x, cy: y, r, fill: hexOf(perfume.dominant) }),
            el('text', {
                class: LIGHT_TEXT.has(perfume.dominant) ? 'scent-dot-number scent-dot-number--light' : 'scent-dot-number',
                x, y, 'dominant-baseline': 'central', 'text-anchor': 'middle',
            }, number));
        return group;
    }

    // Orta dairenin yarıçapı en az bu kadar yazı boyudur (üç satır sığsın diye).
    const HUB_PER_FONT = 3.3;

    // Dar ekranda aile adları yerine harf yazar; karşılığı çizimin altındaki listededir.
    const familyLetter = family => String.fromCharCode(65 + family);

    function neighborWheel(data, compact = false) {
        const size = compact ? { inner: 60, outer: 135, dot: 13 } : { inner: 66, outer: 180, dot: 13 };
        const items = data.neighbors.map(n => ({
            similarity: n.similarity, dominant: n.perfume.dominant, families: n.perfume.families,
        }));
        let outer, points, rim, halfWidth, font;
        // Çizim genişledikçe yazı, yazı büyüdükçe orta daire büyür; birkaç turda durulur.
        for (; ;) {
            ({ outer, points } = G.placeNeighbors(items, size));
            rim = outer + size.dot + 3;
            halfWidth = rim + (compact ? 30 : 76);
            font = textSize(2 * halfWidth, compact);
            const needed = Math.ceil(HUB_PER_FONT * font) + size.dot + 6;
            if (needed <= size.inner) break;
            size.inner = needed;
        }
        const halfHeight = rim + (compact ? 30 : 34);
        const root = pickableSvg(
            { x: -halfWidth, y: -halfHeight, width: 2 * halfWidth, height: 2 * halfHeight },
            `Yakınlık çarkı: ${fullName(data.selected)}`, compact);
        const core = size.inner - size.dot - 4;

        FAMILIES.forEach((family, i) => {
            const angle = G.sectorAngle(i);
            const cos = Math.cos(angle);
            const [x, y] = point(angle, rim + (compact ? 17 : 16), ORIGIN);
            root.append(
                el('path', { d: sector(angle, rim, core + 3, ORIGIN), fill: family.hex, 'fill-opacity': 0.16 }),
                el('path', { d: sector(angle, rim + 6, rim, ORIGIN), fill: family.hex }));
            // İki parçalı adlar ("Deri, duman") çizimi genişletmesin diye iki satıra yazılır.
            const lines = compact ? [familyLetter(i)] : family.name.split(/(?<=,) /);
            lines.forEach((line, row) => root.append(el('text', {
                class: 'scent-label scent-label--on', x, y: y + (row - (lines.length - 1) / 2) * 16,
                'dominant-baseline': 'central',
                'text-anchor': compact || Math.abs(cos) <= 0.25 ? 'middle' : cos > 0 ? 'start' : 'end',
            }, line)));
        });

        root.append(el('circle', { class: 'scent-hub', cx: 0, cy: 0, r: core - 2, stroke: hexOf(data.selected.dominant) }));
        G.hubLines(data.selected.name, core - 4, font).forEach(({ text, y }) => root.append(el('text', {
            class: 'scent-hub-name', x: 0, y, 'dominant-baseline': 'central', 'text-anchor': 'middle',
        }, text)));

        const dots = [];
        points.forEach((p, i) => {
            if (!p) return;
            const { perfume } = data.neighbors[i];
            const dot = { ...p, id: perfume.id, r: size.dot, hit: hitRadius(2 * halfWidth, compact) };
            dots.push(dot);
            root.append(numberedDot(perfume, i + 1, dot));
        });
        listenPicks(root, dots);
        return root;
    }

    // points: 400 parfüm. Yeri bilinmeyen (x null) seçilen ya da komşu çizilmez.
    function map(points, data, compact = false) {
        const size = compact ? 340 : 600;
        const r = compact ? 13 : 15;
        const small = compact ? 3.5 : 5;
        const margin = r + 5;
        const at = p => ({ x: margin + p.x * (size - 2 * margin), y: margin + p.y * (size - 2 * margin) });
        const root = pickableSvg({ x: 0, y: 0, width: size, height: size },
            `Koku haritası: ${fullName(data.selected)}`, compact);

        const located = [{ perfume: data.selected, number: 0 },
            ...data.neighbors.slice(0, MAP_NEIGHBORS).map((n, i) => ({ perfume: n.perfume, number: i + 1 }))]
            .filter(entry => entry.perfume.x !== null);
        const front = G.spread(located.map(entry => at(entry.perfume)),
            { gap: 2 * r + 4, min: margin, max: size - margin })
            .map((spot, i) => ({ ...spot, ...located[i], id: located[i].perfume.id, r, hit: hitRadius(size, compact) }));
        const selected = front.find(dot => dot.number === 0);
        const neighbors = front.filter(dot => dot.number > 0);

        // Seçilenin üstüne basınca altındaki nokta seçilmesin.
        const covering = selected ? [...neighbors, { ...selected, id: null, hit: r }] : neighbors;
        const background = [];
        const shown = new Set(front.map(dot => dot.id));
        for (const perfume of points) {
            if (shown.has(perfume.id)) continue;
            const spot = at(perfume);
            const circle = el('circle', {
                class: 'scent-map-dot', cx: spot.x, cy: spot.y, r: small, fill: hexOf(perfume.dominant),
            });
            circle.append(el('title', {}, fullName(perfume)));
            root.append(circle);
            // Öne çıkan bir noktanın altında kalan seçilemez.
            if (front.every(dot => Math.hypot(dot.x - spot.x, dot.y - spot.y) > r + small)) {
                background.push({ ...spot, id: perfume.id, r: small, hit: hitRadius(size, compact) });
            }
        }

        if (selected) {
            neighbors.forEach(dot => root.append(el('line', {
                class: 'scent-map-line', x1: selected.x, y1: selected.y, x2: dot.x, y2: dot.y,
            })));
        }
        neighbors.forEach(dot => root.append(numberedDot(dot.perfume, dot.number, dot)));
        if (selected) {
            root.append(el('circle', {
                class: 'scent-map-selected', cx: selected.x, cy: selected.y, r, fill: hexOf(data.selected.dominant),
            }), mapLabel(selected, front, size, textSize(size, compact)));
        }
        listenPicks(root, covering, background);
        return root;
    }

    // Seçilenin adı, numaralı noktalara değmeyen en yakın satıra yazılır.
    function mapLabel(selected, front, size, font) {
        const name = shorten(selected.perfume.name);
        const half = name.length * font * 0.31 + 4;
        const x = Math.max(half, Math.min(size - half, selected.x));
        const free = y => y > font && y < size - font && front.every(dot =>
            Math.abs(dot.y - y) > dot.r + font * 0.7 || Math.abs(dot.x - x) > dot.r + half);
        let y = selected.y;
        for (let step = selected.r; step < size; step += 2) {
            const spot = [selected.y - step, selected.y + step].find(free);
            if (spot !== undefined) { y = spot; break; }
        }
        return el('text', {
            class: 'scent-map-name', x, y, 'dominant-baseline': 'central', 'text-anchor': 'middle',
        }, name);
    }

    globalThis.ScentVisuals = {
        FAMILIES, UNKNOWN_HEX, FULL_MIN_WIDTH, setCompact, familyLetter, fullName, emitPick,
        noteBottle, accordBottle, wheel, signature, neighborWheel, map,
    };
})();
