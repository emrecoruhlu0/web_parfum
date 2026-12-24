"""Resolve missing Fragrantica URLs through a rate-limited search-engine query.

The script never crawls Fragrantica pages. It queries DuckDuckGo HTML, scores
indexed Fragrantica result URLs, and caches accepted/rejected decisions so runs
can safely resume. Only high-confidence, non-ambiguous matches are accepted.
"""

from __future__ import annotations

import argparse
import csv
import html
import re
import time
import unicodedata
from datetime import datetime, timezone
from difflib import SequenceMatcher
from pathlib import Path
from urllib.parse import quote_plus, unquote, urlparse, parse_qs
from urllib.request import Request, urlopen

import pandas as pd


DATA = Path(__file__).resolve().parent.parent
DATASET = DATA / "fra_unified_cleaned.csv"
CACHE = Path(__file__).resolve().parent / "fragrantica_url_matches.csv"
FIELDS = [
    "Brand", "Perfume", "Year", "FragranticaUrl", "ImageUrl",
    "Confidence", "Status", "CheckedAt",
]


def key(value: object) -> str:
    value = unicodedata.normalize("NFKD", str(value or ""))
    value = "".join(c for c in value if not unicodedata.combining(c)).lower()
    value = value.replace("&", " and ")
    return re.sub(r"[^a-z0-9]+", " ", value).strip()


def is_effective_image_url(value: object) -> bool:
    value = str(value or "").strip()
    return bool(
        re.match(r"(?i)^https?://.*\.(?:avif|gif|jpe?g|png|webp)(?:\?.*)?$", value)
        or re.match(r"(?i)^https?://.*-\d+\.html$", value)
    )


def candidates_from_html(body: str) -> list[str]:
    found: list[str] = []
    # DuckDuckGo often embeds the target as a percent-encoded redirect value.
    for encoded in re.findall(
        r"https?%3A%2F%2F(?:www\.)?fragrantica\.com%2Fperfume%2F[^&\"']+?\.html",
        body,
        flags=re.IGNORECASE,
    ):
        url = unquote(html.unescape(encoded))
        if url not in found:
            found.append(url)
    for href in re.findall(r'href=["\']([^"\']+)["\']', body):
        href = html.unescape(href)
        if "uddg=" in href:
            href = unquote(parse_qs(urlparse(href).query).get("uddg", [""])[0])
        else:
            href = unquote(href)
        match = re.search(
            r"https?://(?:www\.|beta\.)?fragrantica\.com/perfume/[^\s?#\"']+-\d+\.html",
            href,
            flags=re.IGNORECASE,
        )
        if match:
            url = match.group(0).replace("beta.fragrantica.com", "www.fragrantica.com")
            if url not in found:
                found.append(url)
    return found


def score_url(url: str, brand: str, perfume: str) -> tuple[float, float, float]:
    parts = urlparse(url).path.strip("/").split("/")
    if len(parts) < 4:
        return 0.0, 0.0, 0.0
    candidate_brand = key(parts[-2])
    candidate_name = key(re.sub(r"-\d+\.html$", "", parts[-1], flags=re.IGNORECASE))
    brand_score = SequenceMatcher(None, key(brand), candidate_brand).ratio()
    name_score = SequenceMatcher(None, key(perfume), candidate_name).ratio()
    total = 0.38 * brand_score + 0.62 * name_score
    return total, brand_score, name_score


def resolve(brand: str, perfume: str, year: str) -> tuple[str, float, str]:
    query = quote_plus(f"site:fragrantica.com/perfume {brand} {perfume} {year}")
    request = Request(
        f"https://html.duckduckgo.com/html/?q={query}",
        headers={"User-Agent": "Mozilla/5.0"},
    )
    with urlopen(request, timeout=30) as response:
        body = response.read().decode("utf-8", errors="replace")
    scored = sorted(
        ((score_url(url, brand, perfume)[0], url, score_url(url, brand, perfume))
         for url in candidates_from_html(body)),
        reverse=True,
    )
    if not scored:
        return "", 0.0, "not_found"
    best_score, best_url, (_, brand_score, name_score) = scored[0]
    second_score = scored[1][0] if len(scored) > 1 else 0.0
    if brand_score < 0.68 or name_score < 0.76 or best_score < 0.80:
        return best_url, best_score, "low_confidence"
    if second_score >= best_score - 0.025:
        return best_url, best_score, "ambiguous"
    return best_url, best_score, "accepted"


def load_cache() -> list[dict[str, str]]:
    if not CACHE.exists():
        return []
    with CACHE.open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))


def save_cache(rows: list[dict[str, str]]) -> None:
    with CACHE.open("w", encoding="utf-8-sig", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=FIELDS)
        writer.writeheader()
        writer.writerows(rows)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--limit", type=int, default=20)
    parser.add_argument("--delay", type=float, default=2.5)
    parser.add_argument("--min-rating-count", type=int, default=0)
    args = parser.parse_args()

    dataset = pd.read_csv(DATASET, sep=";", dtype=str, keep_default_na=False)
    dataset["_rating_count"] = pd.to_numeric(dataset["Rating Count"], errors="coerce").fillna(0)
    missing = dataset[~dataset["url"].map(is_effective_image_url)].copy()
    missing = missing[missing["_rating_count"] >= args.min_rating_count]
    missing = missing.sort_values("_rating_count", ascending=False)

    cache = load_cache()
    checked = {(key(r["Brand"]), key(r["Perfume"]), str(r["Year"])) for r in cache}
    queue = [
        r for _, r in missing.iterrows()
        if (key(r.Brand), key(r.Perfume), str(r.Year)) not in checked
    ][:args.limit]

    accepted = 0
    for index, row in enumerate(queue, 1):
        brand, perfume, year = str(row.Brand), str(row.Perfume), str(row.Year)
        try:
            url, confidence, status = resolve(brand, perfume, year)
        except Exception as exc:  # A failed request remains retryable on the next run.
            print(f"[{index}/{len(queue)}] ERROR {brand} — {perfume}: {exc}")
            time.sleep(args.delay)
            continue
        image_id = re.search(r"-(\d+)\.html$", url)
        image_url = (
            f"https://fimgs.net/mdimg/perfume/375x500.{image_id.group(1)}.jpg"
            if status == "accepted" and image_id else ""
        )
        cache.append({
            "Brand": brand, "Perfume": perfume, "Year": year,
            "FragranticaUrl": url if status == "accepted" else "",
            "ImageUrl": image_url, "Confidence": f"{confidence:.4f}",
            "Status": status,
            "CheckedAt": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        })
        save_cache(cache)
        accepted += status == "accepted"
        print(f"[{index}/{len(queue)}] {status.upper()} {confidence:.3f} {brand} — {perfume} {url}")
        if index < len(queue):
            time.sleep(args.delay)

    print(f"Checked={len(queue)} Accepted={accepted} CacheRows={len(cache)}")


if __name__ == "__main__":
    main()
