"""Build the application-ready perfume CSV from downloaded source datasets.

Raw source files are never modified. The output uses the legacy semicolon schema
consumed by DbInitializer and deliberately sanitizes semicolons inside values.
"""

from __future__ import annotations

import csv
import json
import re
import unicodedata
from collections import defaultdict
from pathlib import Path

import pandas as pd


DATA = Path(__file__).resolve().parent.parent
EXTERNAL = DATA / "external"
OUTPUT = DATA / "fra_unified_cleaned.csv"
REPORT = EXTERNAL / "unified_dataset_report.json"

HEADERS = [
    "url", "Perfume", "Brand", "Country", "Gender", "Rating Value",
    "Rating Count", "Year", "Top", "Middle", "Base", "Perfumer1",
    "Perfumer2", "mainaccord1", "mainaccord2", "mainaccord3",
    "mainaccord4", "mainaccord5",
]

# Only aliases supported by substantial shared-product evidence are included.
BRAND_ALIASES = {
    "bulgari": "Bvlgari", "bvlgari": "Bvlgari",
    "paco rabanne": "Rabanne", "rabanne": "Rabanne",
    "by kilian": "Kilian", "kilian": "Kilian",
    "jo malone": "Jo Malone London", "jo malone london": "Jo Malone London",
    "ds durga": "D.S. & Durga",
    "pierre guillaume": "Pierre Guillaume Paris",
    "pierre guillaume paris": "Pierre Guillaume Paris",
    "the house of oud": "The House of Oud", "thoo": "The House of Oud",
    "stephane humbert lucas": "Stéphane Humbert Lucas 777",
    "stephane humbert lucas 777": "Stéphane Humbert Lucas 777",
    "liquides imaginaires": "Liquides Imaginaires",
    "les liquides imaginaires": "Liquides Imaginaires",
    "haute fragrance company": "Haute Fragrance Company HFC",
    "haute fragrance company hfc": "Haute Fragrance Company HFC",
    "maison mona di orio": "Mona di Orio", "mona di orio": "Mona di Orio",
    "dkny donna karan": "Donna Karan", "donna karan dkny": "Donna Karan",
    "donna karan": "Donna Karan",
    "j del pozo": "Jesus del Pozo", "jesus del pozo": "Jesus del Pozo",
    "100 bon": "100BON", "100bon": "100BON",
    "naf naf": "Naf Naf", "nafnaf": "Naf Naf",
    "tiffany": "Tiffany & Co.", "tiffany co": "Tiffany & Co.",
    "mac": "M·A·C", "m a c": "M·A·C",
    "french connection": "French Connection / FCUK",
    "french connection fcuk": "French Connection / FCUK",
    "bjork and berries": "Björk & Berries", "bjork berries": "Björk & Berries",
    "gloria vanderbilt": "Vanderbilt", "vanderbilt": "Vanderbilt",
    "cy zone": "Cyzone", "cyzone": "Cyzone",
    "riffs": "Riiffs", "riiffs": "Riiffs",
}


def text(value: object) -> str:
    if value is None or pd.isna(value):
        return ""
    result = str(value).strip()
    if result.lower() in {"nan", "n/a", "none", "null", "unknown"}:
        return ""
    return re.sub(r"\s+", " ", result).replace(";", ",").replace('"', "'")


def ascii_key(value: object) -> str:
    value = text(value)
    decomposed = unicodedata.normalize("NFKD", value)
    plain = "".join(c for c in decomposed if not unicodedata.combining(c))
    plain = plain.lower().replace("œ", "oe").replace("æ", "ae").replace("&", " and ").replace("·", " ").replace("°", " ")
    return re.sub(r"[^a-z0-9]+", " ", plain).strip()


def brand_key(value: object) -> str:
    key = ascii_key(value)
    key = re.sub(r"\s*/\s*[^a-z0-9].*$", "", key).strip()
    for suffix in (" perfumes", " perfume", " parfums", " fragrances", " fragrance"):
        if key.endswith(suffix):
            key = key[:-len(suffix)].strip()
    return ascii_key(BRAND_ALIASES.get(key, key))


def canonical_brand(value: object) -> str:
    key = brand_key(value)
    if key in BRAND_ALIASES:
        return BRAND_ALIASES[key]
    # Resolve aliases whose canonical spelling normalizes to this key.
    for canonical in set(BRAND_ALIASES.values()):
        if ascii_key(canonical) == key:
            return canonical
    raw = text(value).replace("-", " ")
    raw = re.sub(r"\s*/\s*[^A-Za-zÀ-ž0-9].*$", "", raw).strip()
    return raw


def halve_rating(value: object) -> str:
    """Convert Parfumo's 0-10 rating to the 0-5 scale used by every other source."""
    raw = text(value).replace(",", ".")
    return f"{float(raw) / 2:.2f}" if raw else ""


def parse_year(value: object) -> str:
    match = re.search(r"\b(1[5-9]\d{2}|20\d{2})\b", text(value))
    return match.group(1) if match else ""


def perfume_key(value: object, year: str) -> str:
    raw = text(value)
    # A trailing + or - is meaningful in Commodity's product naming.
    raw = re.sub(r"\+$", " PLUS", raw)
    raw = re.sub(r"-$", " MINUS", raw)
    key = ascii_key(raw)
    # Avoid counting a release year twice when it is also a terminal name suffix.
    if year:
        key = re.sub(rf"\s+{re.escape(year)}$", "", key).strip()
    return key


def display_name(value: object, year: str) -> str:
    value = text(value).replace("-", " ")
    if year:
        value = re.sub(rf"\s*\(?{re.escape(year)}\)?$", "", value).strip()
    return value


def clean_parfumo_name(value: object, brand: object, year: object) -> str:
    """Remove Parfumo's repeated trailing `Brand Year Concentration` metadata."""
    name = text(value)
    brand_text = text(brand)
    year_text = parse_year(year)
    if not brand_text or not year_text:
        return name
    pattern = rf"\s+{re.escape(brand_text)}\s+{re.escape(year_text)}(?:\s+.*)?$"
    cleaned = re.sub(pattern, "", name, flags=re.IGNORECASE).strip()
    return cleaned or name


def split_values(value: object) -> list[str]:
    raw = text(value).strip("[]")
    values = [text(v).strip(" '\"") for v in re.split(r"\s*[,|]\s*", raw)]
    return [v for v in values if v]


def read_csv(path: Path, sep: str = ",", encoding: str = "utf-8") -> pd.DataFrame:
    return pd.read_csv(
        path, sep=sep, dtype=str, engine="python", on_bad_lines="skip",
        encoding=encoding, encoding_errors="replace",
    )


def record(source: str, priority: int, **values: object) -> dict[str, object]:
    row = {header: text(values.get(header, "")) for header in HEADERS}
    row["_source"] = source
    row["_priority"] = priority
    row["Year"] = parse_year(row["Year"])
    row["Brand"] = canonical_brand(row["Brand"])
    row["Perfume"] = display_name(row["Perfume"], row["Year"])
    accords = split_values(values.get("accords", ""))[:5]
    for index, accord in enumerate(accords, 1):
        if not row[f"mainaccord{index}"]:
            row[f"mainaccord{index}"] = accord
    return row


records: list[dict[str, object]] = []

current = read_csv(DATA / "fra_cleaned.csv", ";", encoding="latin-1")
for _, r in current.iterrows():
    records.append(record("current", 100, **r.to_dict()))

tidy = read_csv(EXTERNAL / "parfumo_tidytuesday_2024.csv")
for _, r in tidy.iterrows():
    numbered_name = " ".join(part for part in (text(r.Number), text(r.Name)) if part)
    records.append(record(
        "parfumo_tidytuesday", 90, url=r.URL,
        Perfume=clean_parfumo_name(numbered_name, r.Brand, r.Release_Year), Brand=r.Brand,
        Year=r.Release_Year, **{"Rating Value": halve_rating(r.Rating_Value),
        "Rating Count": r.Rating_Count, "Top": r.Top_Notes,
        "Middle": r.Middle_Notes, "Base": r.Base_Notes,
        "Perfumer1": r.Perfumers, "accords": r.Main_Accords},
    ))

doevent = read_csv(EXTERNAL / "doevent_perfumes_2024.csv", "|")
for _, r in doevent.iterrows():
    image_name = text(r.image_name)
    local_image = f"/images/perfumes/doevent/{image_name}" if image_name else ""
    records.append(record(
        "doevent", 70, Perfume=r.name_perfume, Brand=r.brand, Country=r.origin,
        Gender=r.gender, Year=r.years, Middle=r.ingredients, url=local_image,
        accords=r.fragrances,
    ))

clean = read_csv(EXTERNAL / "scentatlas_cleaned.csv")
for _, r in clean.iterrows():
    records.append(record(
        "scentatlas_cleaned", 60, Perfume=r.perfume_name, Brand=r.brand,
        Gender=r.gender, Year=r.year, Top=r.top_note, Middle=r.middle_note,
        Base=r.base_note, url=r.image,
    ))

enriched = read_csv(EXTERNAL / "scentatlas_enriched.csv")
for _, r in enriched.iterrows():
    records.append(record(
        "scentatlas_enriched", 55, Perfume=r["name"], Brand=r.brand,
        Gender=r.gender, Year=r.year, Top=r.top_note, Middle=r.middle_note,
        Base=r.base_note, url=r.image, **{"Rating Value": r.rate,
        "Rating Count": r.rating_count},
    ))

kaggle = read_csv(EXTERNAL / "kaggle_ayushghawana_perfume" / "Perfumes_dataset.csv")
for _, r in kaggle.iterrows():
    records.append(record(
        "kaggle_ayushghawana", 40, Perfume=r.perfume, Brand=r.brand,
        Gender=r.target_audience,
    ))

matches_path = EXTERNAL / "fragrantica_url_matches.csv"
if matches_path.exists():
    matches = read_csv(matches_path)
    for _, r in matches[matches.Status.eq("accepted")].iterrows():
        records.append(record(
            "fragrantica_url_resolver", 110, url=r.FragranticaUrl,
            Perfume=r.Perfume, Brand=r.Brand, Year=r.Year,
        ))

records = [r for r in records if r["Brand"] and r["Perfume"]]

# If a yearless record has exactly one dated match, attach it to that release.
known_years: dict[tuple[str, str], set[str]] = defaultdict(set)
for r in records:
    base = (brand_key(r["Brand"]), perfume_key(r["Perfume"], str(r["Year"])))
    if r["Year"]:
        known_years[base].add(str(r["Year"]))


def identity(r: dict[str, object]) -> tuple[str, str, str]:
    brand = brand_key(r["Brand"])
    name = perfume_key(r["Perfume"], str(r["Year"]))
    year = str(r["Year"])
    if not year and len(known_years[(brand, name)]) == 1:
        year = next(iter(known_years[(brand, name)]))
    # A yearless "Name 2023" is the known 2023 release of "Name".
    suffix = re.fullmatch(r"(.+) (1[5-9]\d{2}|20\d{2})", name) if not year else None
    if suffix and suffix.group(2) in known_years.get((brand, suffix.group(1)), ()):
        name, year = suffix.groups()
    return brand, name, year


def name_quality(value: str) -> tuple[int, int, int]:
    return (int(any(c.isupper() for c in value)), int("-" not in value), len(value))


merged: dict[tuple[str, str, str], dict[str, object]] = {}
sources_per_key: dict[tuple[str, str, str], set[str]] = defaultdict(set)
for incoming in sorted(records, key=lambda r: int(r["_priority"]), reverse=True):
    key = identity(incoming)
    sources_per_key[key].add(str(incoming["_source"]))
    if key not in merged:
        merged[key] = incoming.copy()
        if not merged[key]["Year"] and key[2]:
            merged[key]["Year"] = key[2]
        continue
    target = merged[key]
    if name_quality(str(incoming["Brand"])) > name_quality(str(target["Brand"])):
        target["Brand"] = incoming["Brand"]
    if name_quality(str(incoming["Perfume"])) > name_quality(str(target["Perfume"])):
        target["Perfume"] = incoming["Perfume"]
    for field in HEADERS:
        if not target[field] and incoming[field]:
            target[field] = incoming[field]
    # Keep the rating backed by the largest vote count.
    try:
        old_count = int(float(str(target["Rating Count"]).replace(",", ".") or 0))
    except ValueError:
        old_count = 0
    try:
        new_count = int(float(str(incoming["Rating Count"]).replace(",", ".") or 0))
    except ValueError:
        new_count = 0
    if new_count > old_count:
        target["Rating Count"] = incoming["Rating Count"]
        target["Rating Value"] = incoming["Rating Value"]

rows = sorted(merged.values(), key=lambda r: (brand_key(r["Brand"]), perfume_key(r["Perfume"], str(r["Year"])), str(r["Year"])))
with OUTPUT.open("w", encoding="utf-8-sig", newline="") as handle:
    writer = csv.DictWriter(handle, fieldnames=HEADERS, delimiter=";", quoting=csv.QUOTE_MINIMAL)
    writer.writeheader()
    writer.writerows({header: row[header] for header in HEADERS} for row in rows)

report = {
    "input_rows": len(records),
    "output_unique_rows": len(rows),
    "merged_rows": len(records) - len(rows),
    "multi_source_rows": sum(1 for sources in sources_per_key.values() if len(sources) > 1),
    "brand_alias_rules": len(BRAND_ALIASES),
    "output": str(OUTPUT),
}
REPORT.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
print(json.dumps(report, ensure_ascii=False, indent=2))
