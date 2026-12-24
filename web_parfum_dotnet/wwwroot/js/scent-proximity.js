// Koku yakınlığı sayfası: parfüm seçimi, dört görünüm ve numaralı liste.
(function () {
    const STORAGE_KEY = 'koku.yakinlikGorunumu';
    const Visuals = globalThis.ScentVisuals;
    const CARD_COUNT = 8;
    const MIN_SCALE = 11 / 14; // 14 birimlik yazı 11 px'in altına inmesin

    const VIEWS = {
        cark: { rows: 12, caption: 'Ortaya yakın olan daha çok benzer. Dilim, parfümün baskın koku ailesidir.' },
        sise: { rows: CARD_COUNT, caption: 'Şişelerdeki renkler akorların koku aileleridir.' },
        harita: { rows: CARD_COUNT, caption: 'Harita yaklaşıktır, kesin sıra listededir.' },
        imza: { rows: CARD_COUNT, caption: 'Şekli benzeyen parfümlerin kokusu yakındır.' },
    };

    const page = document.querySelector('.scent-proximity');
    if (!page) return;

    const search = page.querySelector('form[data-scent-search]');
    const views = page.querySelector('.scent-views');
    const card = page.querySelector('.scent-selected');
    const heading = card.querySelector('h2');
    const error = page.querySelector('.scent-error');
    const announce = page.querySelector('[data-scent-announce]');
    const body = page.querySelector('.scent-proximity-body');
    const figure = body.querySelector('.scent-figure');
    const caption = figure.querySelector('.scent-caption');
    const stage = figure.querySelector('.scent-stage');
    const extra = figure.querySelector('.scent-extra');
    const legend = figure.querySelector('.scent-legend');
    const list = body.querySelector('.scent-list');

    let data = JSON.parse(page.querySelector('script[data-scent-proximity]').textContent);
    let mapPoints = null;
    let mapLoading = null;
    let view = null;       // çizili görünüm
    let wantedView = null; // son istenen; harita verisi beklenirken view'dan farklıdır
    let fullWidth = 0;     // geniş çizimin sığması için gereken px
    let compact = false;

    function h(tag, props, ...children) {
        const node = document.createElement(tag);
        for (const [key, value] of Object.entries(props || {})) node.setAttribute(key, value);
        node.append(...children);
        return node;
    }

    function readChoice() {
        try { return localStorage.getItem(STORAGE_KEY); } catch { return null; }
    }

    function saveChoice(name) {
        try { localStorage.setItem(STORAGE_KEY, name); } catch { /* gizli pencere vb. */ }
    }

    async function getJson(path) {
        const response = await fetch(`${page.dataset.page}/${path}`, { headers: { Accept: 'application/json' } });
        if (!response.ok) throw new Error(`${path}: ${response.status}`);
        return response.json();
    }

    function loadMap() {
        mapLoading ??= getJson('Map').finally(() => { mapLoading = null; });
        return mapLoading;
    }

    // --- Hata yazısı ---

    let errorSource = null;
    function showError(source, retry) {
        errorSource = source;
        const button = h('button', { type: 'button' }, 'Yeniden dene.');
        button.addEventListener('click', retry);
        error.replaceChildren('Yakın parfümler yüklenemedi. ', button);
        error.hidden = false;
        error.scrollIntoView({ block: 'nearest' });
    }

    // Seçim ve harita ayrı yüklenir; biri düzelince ötekinin hatası silinmez.
    function clearError(source) {
        if (errorSource !== source) return;
        errorSource = null;
        error.hidden = true;
        error.replaceChildren();
    }

    // --- Çizim ---

    const numbered = () => data.neighbors.slice(0, VIEWS[view].rows)
        .map((neighbor, i) => ({ perfume: neighbor.perfume, number: i + 1 }));

    function pickButton(perfume, className, ...children) {
        const button = h('button', {
            type: 'button', class: className, 'aria-label': Visuals.fullName(perfume),
        }, ...children);
        button.addEventListener('click', () => Visuals.emitPick(button, perfume.id));
        return button;
    }

    function cards(drawing) {
        const content = (perfume, name) => [
            drawing(perfume),
            h('span', { class: 'scent-card-name' }, name),
            h('span', { class: 'scent-card-brand' }, perfume.brand),
        ];
        return h('div', { class: 'scent-cards' },
            h('div', { class: 'scent-card scent-card--selected' },
                h('span', { class: 'scent-card-tag' }, 'Seçilen'),
                ...content(data.selected, data.selected.name)),
            ...numbered().map(({ perfume, number }) =>
                pickButton(perfume, 'scent-card', ...content(perfume, `${number}. ${perfume.name}`))));
    }

    function smallSignature(perfume) {
        const svg = Visuals.signature(perfume.families);
        Visuals.setCompact(svg, true);
        return svg;
    }

    // Çark ve harita, yazılar küçülecekse dar ekran ölçüleriyle yeniden çizilir.
    function sized(draw) {
        const svg = draw(false);
        fullWidth = svg.viewBox.baseVal.width * MIN_SCALE;
        compact = stage.clientWidth < fullWidth;
        return compact ? draw(true) : svg;
    }

    const DRAWINGS = {
        cark: () => sized(small => Visuals.neighborWheel(data, small)),
        harita: () => sized(small => Visuals.map(mapPoints, data, small)),
        sise: () => cards(perfume => Visuals.accordBottle(perfume.accords, { labels: false })),
        imza: () => cards(smallSignature),
    };

    // Çizimde yeri olmayanlar: çarkta ailesiz komşular, haritada yeri bulunamayanlar.
    function extraContent() {
        if (view === 'cark') {
            const unknown = numbered().filter(({ perfume }) => perfume.dominant === null);
            return unknown.length ? [
                h('span', { class: 'scent-extra-title' }, 'Ailesi belirsiz'),
                ...unknown.map(({ perfume, number }) =>
                    pickButton(perfume, 'scent-extra-pick', `${number}. ${perfume.name}`)),
            ] : [];
        }
        if (view === 'harita') {
            const missing = numbered().filter(({ perfume }) => perfume.x === null)
                .map(({ perfume, number }) => `${number}. ${perfume.name}`);
            if (data.selected.x === null) missing.unshift(data.selected.name);
            return missing.length ? [`Haritaya yerleştirilemedi: ${missing.join(', ')}`] : [];
        }
        return [];
    }

    function legendItems() {
        // Geniş çarkta aile adları dilimlerin yanında yazar.
        if (view === 'cark' && !compact) return [];
        const shown = [data.selected, ...numbered().map(({ perfume }) => perfume)];
        const families = Visuals.FAMILIES.map((_, i) => i).filter(i =>
            view === 'cark' || view === 'harita' || shown.some(perfume => perfume.families[i] > 0));
        const items = families.map(i => {
            const letter = view === 'cark' ? `${Visuals.familyLetter(i)}. ` : '';
            return legendItem(Visuals.FAMILIES[i].hex, letter + Visuals.FAMILIES[i].name);
        });
        const unknown = view === 'sise' ? shown.some(perfume => perfume.accords.some(a => a.family === null))
            : view === 'harita' && [...shown, ...mapPoints].some(perfume => perfume.dominant === null);
        if (unknown) items.push(legendItem(Visuals.UNKNOWN_HEX, 'Ailesi belirsiz'));
        return items;
    }

    function legendItem(hex, text) {
        const swatch = h('span', { class: 'scent-swatch' });
        swatch.style.background = hex;
        return h('li', {}, swatch, text);
    }

    function fill(node, children) {
        node.replaceChildren(...children);
        node.hidden = children.length === 0;
    }

    function draw() {
        const hasNeighbors = data.neighbors.length > 0;
        views.hidden = !hasNeighbors;
        if (!hasNeighbors || !view) return;

        figure.hidden = false;
        page.dataset.view = view;
        caption.textContent = VIEWS[view].caption;
        stage.replaceChildren(DRAWINGS[view]());
        fill(extra, extraContent());
        fill(legend, legendItems());
        views.querySelectorAll('button').forEach(b =>
            b.setAttribute('aria-pressed', String(b.dataset.view === view)));
        [...list.children].forEach((row, i) => { row.hidden = i >= VIEWS[view].rows; });
    }

    // --- Sunucunun yazdığı bölümler (Views/Yakinlik/Index.cshtml ile aynı çıktı) ---

    const detailsUrl = id => `${page.dataset.details}/${id}`;

    function listRow({ perfume, shared }, i) {
        return h('li', {},
            h('span', { class: 'scent-rank', 'aria-hidden': 'true' }, String(i + 1)),
            h('div', { class: 'scent-item' },
                h('a', { class: 'scent-item-link', href: `${page.dataset.page}?id=${perfume.id}`, 'data-id': perfume.id },
                    h('span', { class: 'scent-item-name' }, perfume.name),
                    h('span', { class: 'scent-item-brand' }, perfume.brand)),
                h('span', { class: 'scent-shared' },
                    shared.length ? `Ortak: ${shared.join(', ')}` : 'Ortak akor yok')),
            h('a', {
                class: 'scent-page-link', href: detailsUrl(perfume.id), 'aria-label': `Parfüm sayfası: ${perfume.name}`,
            }, 'Parfüm sayfası'));
    }

    function writePage() {
        const { selected, neighbors } = data;
        const accords = card.querySelector('.scent-shared');
        heading.textContent = selected.name;
        card.querySelector('[data-scent-brand]').textContent = selected.brand;
        accords.textContent = `Akorlar: ${selected.accords.map(a => a.name).join(', ')}`;
        accords.hidden = !selected.accords.length;
        card.querySelector('.scent-page-link').href = detailsUrl(selected.id);

        const message = !selected.accords.length ? 'no-accords' : !neighbors.length ? 'no-neighbors' : null;
        page.querySelectorAll('[data-scent-message]').forEach(p => { p.hidden = p.dataset.scentMessage !== message; });
        body.hidden = !neighbors.length;
        list.replaceChildren(...neighbors.map(listRow));
    }

    // --- Seçim ---

    const loadData = globalThis.ScentGeometry.latestOnly(id => getJson(id ? `Data?id=${id}` : 'Data'));
    // Seçim geçmiş kaydında durur: adres /Yakinlik/Index/123 ya da id'siz de olabilir.
    history.replaceState({ id: data.selected.id }, '');

    // push: false geri/ileri tuşu içindir.
    async function select(id, push) {
        let next;
        try {
            next = await loadData(id);
        } catch {
            showError('data', () => select(id, push));
            return;
        }
        if (!next) return; // daha yeni bir seçim var

        const hadFocus = body.contains(document.activeElement) || error.contains(document.activeElement);
        data = next;
        clearError('data');
        if (push && history.state?.id !== id) history.pushState({ id }, '', `${page.dataset.page}?id=${id}`);
        writePage();
        draw();
        if (!data.neighbors.length) clearError('map');
        else if (view !== wantedView) showView(wantedView, false); // harita bekliyordu
        announce.textContent = `Seçilen parfüm: ${Visuals.fullName(data.selected)}`;
        search.reset();
        search.elements.id.value = '';
        // Basılan öğe silindi; klavye odağı yeni parfümün adından sürer.
        if (hadFocus) heading.focus();
    }

    async function showView(next, save) {
        wantedView = next;
        if (!data.neighbors.length) return; // çizilecek bir şey yok; seçim değişince bakılır
        if (next === 'harita' && !mapPoints) {
            try {
                mapPoints = await loadMap();
            } catch {
                if (wantedView !== next || !data.neighbors.length) return;
                showError('map', () => showView(next, save));
                if (!view) { view = 'cark'; draw(); }
                wantedView = view;
                return;
            }
            if (wantedView !== next) return;
        }
        const hadFocus = error.contains(document.activeElement);
        clearError('map');
        view = next;
        if (save) saveChoice(next);
        draw();
        // "Yeniden dene" silindi; odak açılan görünümün düğmesinden sürer.
        if (hadFocus && error.hidden) views.querySelector(`[data-view="${next}"]`).focus();
    }

    views.addEventListener('click', e => {
        const button = e.target.closest('button[data-view]');
        if (button) showView(button.dataset.view, true);
    });
    stage.addEventListener('scent-pick', e => select(e.detail.id, true));
    extra.addEventListener('scent-pick', e => select(e.detail.id, true));
    list.addEventListener('click', e => {
        const link = e.target.closest('.scent-item-link');
        if (!link || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        e.preventDefault();
        select(Number(link.dataset.id), true);
    });
    search.querySelector('.perfume-autocomplete').addEventListener('perfume-picked', e => {
        e.preventDefault(); // sayfa yenilenmeden değişir
        select(e.detail.id, true);
    });
    window.addEventListener('popstate', e => select(e.state?.id ?? null, false));

    const saved = readChoice();
    showView(Object.hasOwn(VIEWS, saved ?? '') ? saved : 'cark', false);

    new ResizeObserver(() => {
        const sizedView = view === 'cark' || view === 'harita';
        if (sizedView && stage.clientWidth && (stage.clientWidth < fullWidth) !== compact) draw();
    }).observe(stage);
})();
