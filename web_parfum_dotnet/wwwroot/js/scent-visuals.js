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
    function accordBottle(accords) {
        const root = svg(320, 280, `Akor şişesi: ${accords.map(a => a.name).join(', ')}`);
        const bands = bottle(root, accords.map((a, rank) => ({
            weight: RANK_WEIGHTS[rank],
            colors: [a.family === null ? UNKNOWN_HEX : FAMILIES[a.family].hex],
        })));
        bands.forEach((band, i) => root.append(el('text', {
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

    const point = (angle, radius) =>
        [CENTER.x + Math.cos(angle) * radius, CENTER.y + Math.sin(angle) * radius];
    const xy = (angle, radius) => point(angle, radius).map(n => n.toFixed(2)).join(' ');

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

    function sector(angle, radius) {
        const a = angle - HALF + 0.02;
        const b = angle + HALF - 0.02;
        return `M ${xy(a, INNER)} L ${xy(a, radius)} A ${radius} ${radius} 0 0 1 ${xy(b, radius)}`
            + ` L ${xy(b, INNER)} A ${INNER} ${INNER} 0 0 0 ${xy(a, INNER)} Z`;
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

    globalThis.ScentVisuals = { FAMILIES, FULL_MIN_WIDTH, setCompact, noteBottle, accordBottle, wheel, signature };
})();
