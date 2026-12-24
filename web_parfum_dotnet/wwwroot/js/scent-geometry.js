// Koku çizimlerinin saf geometrisi; DOM'a dokunmaz, node testinde de yüklenir.
(function () {
    const FAMILY_COUNT = 11;

    // 0. aile yukarıda, sonrakiler saat yönünde (SVG'de açı saat yönünde artar).
    const sectorAngle = family => -Math.PI / 2 + family * (2 * Math.PI / FAMILY_COUNT);

    // Alan ağırlıkla orantılı görünsün diye karekök; ağırlığı olmayan aile iç yarıçapta kalır.
    function fillRadii(weights, inner, outer) {
        const max = Math.max(...weights);
        return weights.map(w => w > 0 ? inner + (outer - inner) * Math.sqrt(w / max) : inner);
    }

    const clamp = (value, min, max) => Math.max(min, Math.min(max, value));

    // Aynı dilimdeki noktaları yarıçapları sabitken açıyla ayırır; sığmazsa false.
    function separate(dots, gap, room) {
        for (let round = 0; round < 80; round++) {
            let clear = true;
            for (let i = 0; i < dots.length; i++) {
                for (let j = i + 1; j < dots.length; j++) {
                    const a = dots[i];
                    const b = dots[j];
                    const turn = b.offset - a.offset;
                    const missing = gap - Math.sqrt(a.r * a.r + b.r * b.r - 2 * a.r * b.r * Math.cos(turn));
                    if (missing <= 0) continue;
                    clear = false;
                    const push = (turn >= 0 ? 1 : -1) * (missing / 2 + 0.1);
                    a.offset = clamp(a.offset - push / a.r, -room(a.r), room(a.r));
                    b.offset = clamp(b.offset + push / b.r, -room(b.r), room(b.r));
                }
            }
            if (clear) return true;
        }
        return false;
    }

    // Yakınlık çarkı: dilim baskın aile, merkeze uzaklık benzerlik (merkez 0,0).
    // items: [{ similarity, dominant, families }]. Ailesi olmayan null döner; outer gerekirse büyür.
    function placeNeighbors(items, { inner, outer, dot }) {
        const points = items.map(() => null);
        const ranked = items
            .map((item, i) => ({ ...item, i }))
            .filter(item => item.dominant !== null)
            .sort((a, b) => b.similarity - a.similarity || a.i - b.i);
        if (!ranked.length) return { outer, points };

        const highest = ranked[0].similarity;
        const range = highest - ranked[ranked.length - 1].similarity;
        const half = Math.PI / FAMILY_COUNT;
        const gap = 2 * dot + 2;
        // Noktanın tamamı dilimde kalsın diye kenardan pay bırakılır.
        const room = r => Math.max(0, half - Math.asin(Math.min(1, (dot + 1) / r)));

        const sectors = new Map();
        let level = highest;
        let floor = inner;
        let farthest = inner;
        for (const item of ranked) {
            // Dışa kaymış daha benzer bir noktanın içinde kalınmaz: merkeze yakın olan hep daha benzerdir.
            if (item.similarity < level) {
                level = item.similarity;
                floor = farthest;
            }
            const distance = range > 0 ? (outer - inner) * (highest - item.similarity) / range : 0;
            const placed = sectors.get(item.dominant) || [];
            const next = { i: item.i, r: Math.max(floor, inner + distance), offset: 0 };
            const lean = leaning(item) * 0.6;
            let trial;
            for (; ; next.r += 2) {
                next.offset = lean * room(next.r);
                trial = [...placed, next].map(d => ({ ...d }));
                if (separate(trial, gap, room)) break;
            }
            sectors.set(item.dominant, trial);
            farthest = Math.max(farthest, next.r);
        }

        sectors.forEach((dots, family) => dots.forEach(d => {
            const angle = sectorAngle(family) + d.offset;
            points[d.i] = { x: d.r * Math.cos(angle), y: d.r * Math.sin(angle) };
        }));
        return { outer: Math.max(outer, farthest), points };
    }

    // Parfümün öteki ailelerinin durduğu yan: -1 (geri) ile 1 (saat yönü) arası.
    function leaning({ dominant, families }) {
        const sum = families.reduce((total, weight, family) => {
            const steps = (family - dominant + FAMILY_COUNT) % FAMILY_COUNT;
            return steps === 0 ? total : total + (steps <= FAMILY_COUNT / 2 ? weight : -weight);
        }, 0);
        return clamp(sum / 2, -1, 1);
    }

    // Haritadaki öne çıkan noktalar: ilki yerinde kalır, üst üste gelenler en yakın boş yere kayar.
    function spread(points, { gap, min, max }) {
        const placed = [];
        for (const point of points) {
            const x0 = clamp(point.x, min, max);
            const y0 = clamp(point.y, min, max);
            let spot = { x: x0, y: y0 };
            for (let step = 1; placed.some(p => Math.hypot(p.x - spot.x, p.y - spot.y) < gap); step++) {
                const reach = 2 * Math.sqrt(step);
                const x = x0 + reach * Math.cos(step * 2.4);
                const y = y0 + reach * Math.sin(step * 2.4);
                if (x >= min && x <= max && y >= min && y <= max) spot = { x, y };
            }
            placed.push(spot);
        }
        return placed;
    }

    // Tıklama alanı (hit) noktayı içeren, kenarı en yakın olan daire; yoksa null.
    function nearest(dots, x, y) {
        let best = null;
        let least = Infinity;
        for (const dot of dots) {
            const distance = Math.hypot(dot.x - x, dot.y - y);
            if (distance <= dot.hit && distance - dot.r < least) {
                best = dot;
                least = distance - dot.r;
            }
        }
        return best;
    }

    // Numaralı noktanın alanı arka plandakilerden önce gelir; altta başka nokta olsa da o seçilir.
    const pickDot = (numbered, background, x, y) => nearest(numbered, x, y) ?? nearest(background, x, y);

    // Adı ortadaki daireye en çok üç satırda sığdırır: [{ text, y }]. Satır aralığı ve
    // satıra düşen harf, yazı boyundan ve dairenin o yükseklikteki eninden gelir.
    function hubLines(name, radius, font) {
        const room = y => {
            const half = Math.sqrt(Math.max(0, radius ** 2 - (Math.abs(y) + 0.36 * font) ** 2));
            return Math.floor(2 * half / (0.6 * font)); // kalın harfin ortalama eni
        };
        const cut = (text, width) => text.length > width ? `${text.slice(0, width - 1).trimEnd()}…` : text;
        const step = 1.15 * font;
        const words = name.trim().split(/\s+/).map(word => cut(word, room(step / 2)));

        for (let count = 1; ; count++) {
            let rest = words;
            const lines = [...Array(count)].map((_, i) => {
                const y = (i - (count - 1) / 2) * step;
                let taken = 0;
                while (taken < rest.length && rest.slice(0, taken + 1).join(' ').length <= room(y)) taken++;
                // Üçüncü satır da yetmezse kalan kısalır.
                if (count === 3) taken = i === 2 ? rest.length : Math.max(taken, 1);
                const text = cut(rest.slice(0, taken).join(' '), room(y));
                rest = rest.slice(taken);
                return { text, y };
            });
            if (!rest.length) return lines.filter(line => line.text);
        }
    }

    // Yalnız son çağrının sonucu (ya da hatası) geçerlidir; eskiler undefined döner.
    function latestOnly(fn) {
        let last = 0;
        return async (...args) => {
            const call = ++last;
            try {
                const result = await fn(...args);
                return call === last ? result : undefined;
            } catch (error) {
                if (call === last) throw error;
                return undefined;
            }
        };
    }

    globalThis.ScentGeometry = {
        sectorAngle, fillRadii, placeNeighbors, spread, nearest, pickDot, hubLines, latestOnly,
    };
})();
