"""Audit downloaded perfume datasets without modifying their raw files."""

from __future__ import annotations

import json
import re
import unicodedata
from pathlib import Path

import pandas as pd


ROOT = Path(__file__).resolve().parent
LOCAL = ROOT.parent / "fra_cleaned.csv"


def normalize(value: object) -> str:
    if pd.isna(value):
        return ""
    text = unicodedata.normalize("NFKD", str(value))
    text = "".join(char for char in text if not unicodedata.combining(char))
    return re.sub(r"[^a-z0-9]+", " ", text.lower()).strip()


def load_csv(path: Path, sep: str = ",") -> pd.DataFrame:
    return pd.read_csv(
        path,
        sep=sep,
        dtype=str,
        encoding_errors="replace",
        engine="python",
        on_bad_lines="skip",
    )


sources = [
    ("current_fra_cleaned", LOCAL, lambda p: load_csv(p, ";"), "Brand", "Perfume"),
    (
        "parfumo_tidytuesday_2024",
        ROOT / "parfumo_tidytuesday_2024.csv",
        load_csv,
        "Brand",
        "Name",
    ),
    (
        "parfumo_crawl_2026",
        ROOT / "parfumo_crawl_2026.parquet",
        pd.read_parquet,
        "brand_name",
        "perfume_name",
    ),
    (
        "doevent_perfumes_2024",
        ROOT / "doevent_perfumes_2024.csv",
        lambda p: load_csv(p, "|"),
        "brand",
        "name_perfume",
    ),
    (
        "scentatlas_cleaned",
        ROOT / "scentatlas_cleaned.csv",
        load_csv,
        "brand",
        "perfume_name",
    ),
    (
        "scentatlas_enriched",
        ROOT / "scentatlas_enriched.csv",
        load_csv,
        "brand",
        "name",
    ),
    (
        "kaggle_ayushghawana",
        ROOT / "kaggle_ayushghawana_perfume" / "Perfumes_dataset.csv",
        load_csv,
        "brand",
        "perfume",
    ),
]

report: list[dict[str, object]] = []
all_keys: set[str] = set()

for source, path, loader, brand_col, name_col in sources:
    frame = loader(path)
    keys = {
        f"{normalize(brand)}|{normalize(name)}"
        for brand, name in zip(frame[brand_col], frame[name_col])
        if normalize(brand) and normalize(name)
    }
    before = len(all_keys)
    all_keys.update(keys)
    report.append(
        {
            "source": source,
            "file": path.name,
            "rows_loaded": len(frame),
            "unique_brand_name": len(keys),
            "new_unique_vs_previous": len(all_keys) - before,
            "columns": list(frame.columns),
        }
    )

output = {"combined_unique_brand_name": len(all_keys), "sources": report}
(ROOT / "dataset_audit.json").write_text(
    json.dumps(output, ensure_ascii=False, indent=2), encoding="utf-8"
)
pd.DataFrame([{k: v for k, v in row.items() if k != "columns"} for row in report]).to_csv(
    ROOT / "dataset_audit.csv", index=False, encoding="utf-8-sig"
)
print(json.dumps(output, ensure_ascii=False, indent=2))
