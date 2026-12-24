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

    globalThis.ScentGeometry = { sectorAngle, fillRadii };
})();
