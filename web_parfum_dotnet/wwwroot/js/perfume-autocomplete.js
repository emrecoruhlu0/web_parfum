// Parfüm autocomplete — herhangi bir input'a data-perfume-autocomplete eklenince
// /Perfumes/Search endpoint'inden öneri çeker ve seçileni gizli inputa yazar.
//
// Markup:
//   <div class="perfume-autocomplete">
//     <input type="text" class="form-control" data-perfume-autocomplete
//            data-target="perfumeId" placeholder="Parfüm ara..." />
//     <input type="hidden" name="perfumeId" id="perfumeId" />
//     <div class="perfume-autocomplete-results"></div>
//   </div>

(function () {
    const PLACEHOLDER = '/images/bottle.svg';

    // Aramanın sırası: satırlar hep kutudaki yazınındır, eski yanıtlar atılır.
    // load null dönerse arama başarısız sayılır. DOM'a dokunmaz, node testinde de çalışır.
    function createSearch({ text, load, show, hide, pick, delay = 200 }) {
        let turn = 0;         // her yeni arama ya da iptal eskisini geçersiz kılar
        let timer;
        let waiting = false;  // kutudaki yazının sonucu henüz gelmedi
        let entered = false;  // beklerken Enter'a basıldı
        let closed = false;   // seçim yapıldı ya da liste kapatıldı; Enter formu göndermesin
        let rows = [];
        let asked = '';       // bekleyen aramanın ya da satırların yazısı

        function cancel() {
            turn++;
            clearTimeout(timer);
            waiting = entered = closed = false;
            rows = [];
            hide();
        }

        function close() {
            cancel();
            closed = true;
        }

        function choose(item) {
            close();
            pick(item);
        }

        function start() {
            const query = text();
            if (!query.trim()) {
                cancel();
                return;
            }
            const mine = ++turn;
            asked = query;
            clearTimeout(timer);
            waiting = true;
            entered = closed = false;
            rows = [];
            timer = setTimeout(async () => {
                const items = await load(query);
                if (mine !== turn) return;
                if (text() !== query) cancel(); // kutuyu sayfa değiştirdi
                else if (!items) close();
                else if (entered && items.length) choose(items[0]);
                else {
                    waiting = entered = false;
                    rows = items;
                    show(items);
                }
            }, delay);
        }

        // true: Enter aramanındır, form gönderilmez.
        function enter(index) {
            // Kutuyu sayfa değiştirdiyse satırlar artık onun değildir.
            if ((waiting || rows.length) && text() !== asked) cancel();
            if (waiting) entered = true;
            else if (rows[index]) choose(rows[index]);
            else return closed;
            return true;
        }

        return { start, cancel, close, choose, enter, waiting: () => waiting };
    }

    globalThis.PerfumeSearch = { createSearch };
    if (typeof document === 'undefined') return;

    // Adres dışarıdan gelir; HTML olarak değil, özellik olarak yazılır.
    function perfumeImage(url) {
        const img = document.createElement('img');
        img.alt = '';
        img.addEventListener('error', () => { img.src = PLACEHOLDER; }, { once: true });
        img.src = url || PLACEHOLDER;
        return img;
    }

    // Seçilen parfümün etiketi; sayfalar da bunu kullanır.
    function createChip(p, onClear) {
        const chip = document.createElement('span');
        chip.className = 'perfume-chip-selected';
        chip.innerHTML = `
            <span class="pc-text"></span>
            <button type="button" class="pc-clear" aria-label="Kaldır">&times;</button>`;
        chip.prepend(perfumeImage(p.imageUrl));
        chip.querySelector('.pc-text').textContent = `${p.name} — ${p.brand || ''}`;
        chip.querySelector('.pc-clear').addEventListener('click', onClear);
        return chip;
    }
    globalThis.PerfumeSearch.createChip = createChip;

    function renderResults(container, items, onPick) {
        container.innerHTML = '';
        if (!items || items.length === 0) {
            container.innerHTML = '<div class="perfume-autocomplete-empty">Sonuç bulunamadı</div>';
            container.classList.add('show');
            return;
        }
        items.forEach((p, idx) => {
            const row = document.createElement('div');
            row.className = 'perfume-autocomplete-item' + (idx === 0 ? ' active' : '');
            row.dataset.id = p.id;
            row.dataset.name = p.name;
            row.dataset.brand = p.brand || '';
            row.dataset.image = p.imageUrl || '';
            row.innerHTML = `
                <div class="pa-meta">
                    <div class="pa-name"></div>
                    <div class="pa-brand"></div>
                </div>`;
            row.prepend(perfumeImage(p.imageUrl));
            row.querySelector('.pa-name').textContent = p.name;
            row.querySelector('.pa-brand').textContent = p.brand || '';
            row.addEventListener('mousedown', (e) => {
                e.preventDefault();
                onPick(p);
            });
            container.appendChild(row);
        });
        container.classList.add('show');
    }

    function setupAutocomplete(input) {
        if (input.dataset.acInit === '1') return;
        input.dataset.acInit = '1';

        const wrap = input.closest('.perfume-autocomplete');
        if (!wrap) return;
        const results = wrap.querySelector('.perfume-autocomplete-results');
        const targetName = input.dataset.target;
        const hidden = wrap.querySelector(`input[type="hidden"][name="${targetName}"]`)
            || document.getElementById(targetName);
        const chipHolder = wrap.querySelector('.perfume-chip-holder');

        function clearSelection() {
            if (hidden) hidden.value = '';
            if (chipHolder) chipHolder.innerHTML = '';
        }

        function showChip(p) {
            if (!chipHolder) return;
            const chip = createChip(p, () => {
                clearSelection();
                search.cancel();
                input.value = '';
                input.style.display = '';
                chipHolder.innerHTML = '';
                input.focus();
            });
            chipHolder.innerHTML = '';
            chipHolder.appendChild(chip);
        }

        async function load(query) {
            try {
                const res = await fetch(`/Perfumes/Search?q=${encodeURIComponent(query)}&limit=10`, {
                    headers: { 'Accept': 'application/json' },
                });
                return res.ok ? await res.json() : null;
            } catch (err) {
                console.error('Autocomplete failed:', err);
                return null;
            }
        }

        function pick(p) {
            if (hidden) hidden.value = p.id;
            input.value = `${p.name} — ${p.brand || ''}`;
            if (chipHolder) {
                input.value = '';
                showChip(p);
            }
            wrap.dispatchEvent(new CustomEvent('perfume-picked', {
                bubbles: true, cancelable: true, detail: { id: p.id },
            }));
        }

        const search = createSearch({
            text: () => input.value,
            load,
            show: items => renderResults(results, items, search.choose),
            hide: () => results.classList.remove('show'),
            pick,
        });

        // Yeni sonuç gelene kadar eski satırlar görünür ama hiçbiri Enter'ın seçimi değildir.
        function startSearch() {
            search.start();
            results.querySelector('.perfume-autocomplete-item.active')?.classList.remove('active');
        }

        input.addEventListener('input', () => {
            if (hidden && hidden.value) hidden.value = '';
            startSearch();
        });

        input.addEventListener('focus', () => {
            if (input.value.trim().length >= 1) startSearch();
        });

        input.addEventListener('blur', () => {
            setTimeout(() => results.classList.remove('show'), 150);
        });

        input.form?.addEventListener('reset', search.cancel);

        // Klavye navigasyonu
        input.addEventListener('keydown', (e) => {
            const items = Array.from(results.querySelectorAll('.perfume-autocomplete-item'));
            if (e.key === 'Enter') {
                if (search.enter(items.findIndex(i => i.classList.contains('active')))) e.preventDefault();
                return;
            }
            if (e.key === 'Escape') {
                search.close();
                return;
            }
            if (items.length === 0 || search.waiting()) return;
            let idx = items.findIndex(i => i.classList.contains('active'));
            if (e.key === 'ArrowDown') {
                e.preventDefault();
                if (idx < items.length - 1) idx++;
                items.forEach(i => i.classList.remove('active'));
                items[idx].classList.add('active');
                items[idx].scrollIntoView({ block: 'nearest' });
            } else if (e.key === 'ArrowUp') {
                e.preventDefault();
                if (idx > 0) idx--;
                items.forEach(i => i.classList.remove('active'));
                items[idx].classList.add('active');
                items[idx].scrollIntoView({ block: 'nearest' });
            }
        });
    }

    function init() {
        document.querySelectorAll('input[data-perfume-autocomplete]').forEach(setupAutocomplete);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }

    // Modal/dinamik içerikler için global hook
    window.initPerfumeAutocomplete = init;
})();
