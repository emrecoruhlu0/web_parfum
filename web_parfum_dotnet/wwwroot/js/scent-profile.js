// Parfüm sayfasındaki koku profili kartı: görünüm seçimi ve çizim.
(function () {
    const STORAGE_KEY = 'koku.profilGorunumu';
    const Visuals = globalThis.ScentVisuals;

    function readChoice() {
        try { return localStorage.getItem(STORAGE_KEY); } catch { return null; }
    }

    function saveChoice(view) {
        try { localStorage.setItem(STORAGE_KEY, view); } catch { /* gizli pencere vb. */ }
    }

    function init(card) {
        const json = card.querySelector('script[data-scent-profile]');
        if (!json) return;
        const data = JSON.parse(json.textContent);
        const figure = card.querySelector('.scent-figure');
        const stage = figure.querySelector('.scent-stage');
        const legend = figure.querySelector('.scent-legend');
        const note = figure.querySelector('.scent-note');
        const group = card.querySelector('.scent-views');
        let view;

        function draw() {
            if (view === 'cark') return [Visuals.wheel(data.families)];
            if (view === 'imza') return [Visuals.signature(data.families)];
            if (data.layers.length) return [Visuals.noteBottle(data.layers)];
            const title = document.createElement('p');
            title.className = 'scent-title';
            title.textContent = 'Akorlar';
            return [title, Visuals.accordBottle(data.accords)];
        }

        // Dar kalan çarkta/imzada adlar numaraya döner ve liste açılır.
        function fit() {
            const svg = stage.querySelector('svg');
            const compact = view !== 'sise' && stage.clientWidth < Visuals.FULL_MIN_WIDTH;
            if (view !== 'sise') Visuals.setCompact(svg, compact);
            legend.hidden = !compact;
        }

        function show(next) {
            view = next;
            card.dataset.view = view;
            stage.replaceChildren(...draw());
            note.hidden = view === 'sise';
            group?.querySelectorAll('button').forEach(b =>
                b.setAttribute('aria-pressed', String(b.dataset.view === view)));
            fit();
        }

        data.families.forEach((weight, i) => {
            if (weight <= 0) return;
            const item = document.createElement('li');
            const swatch = document.createElement('span');
            swatch.className = 'scent-swatch';
            swatch.style.background = Visuals.FAMILIES[i].hex;
            item.append(swatch, `${i + 1}. ${Visuals.FAMILIES[i].name}`);
            legend.append(item);
        });

        figure.hidden = false;
        const saved = readChoice();
        show(data.views.includes(saved) ? saved : data.views[0]);

        if (group) {
            group.hidden = false;
            group.addEventListener('click', e => {
                const button = e.target.closest('button[data-view]');
                if (!button) return;
                show(button.dataset.view);
                saveChoice(view);
            });
        }
        new ResizeObserver(fit).observe(stage);
    }

    document.querySelectorAll('.scent-profile').forEach(init);
})();
