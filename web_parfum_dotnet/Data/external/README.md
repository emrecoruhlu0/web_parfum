# External perfume datasets

This directory contains independently published datasets downloaded for data
coverage analysis. Each dataset remains subject to its original source and
license or terms of use. Do not redistribute a combined database without
reviewing those terms.

Downloaded sources:

| Local file | Original source | Stated license / caution |
| --- | --- | --- |
| `parfumo_tidytuesday_2024.csv` | https://github.com/rfordatascience/tidytuesday/tree/main/data/2024/2024-12-10 | Derived from scraped Parfumo data; review source terms before redistribution. |
| `parfumo_crawl_2026.parquet` | https://huggingface.co/datasets/junyeong-nero/perfume-dataset | License is not specified. |
| `doevent_perfumes_2024.csv` | https://huggingface.co/datasets/doevent/perfume | Dataset card states MIT. |
| `scentatlas_cleaned.csv` | https://github.com/dimitris-thomopoulos/scentatlas | Repository does not clearly state a data license. |
| `scentatlas_enriched.csv` | https://github.com/dimitris-thomopoulos/scentatlas | Repository does not clearly state a data license. |
| `kaggle_ayushghawana_perfume.zip` | https://www.kaggle.com/datasets/ayushghawana/perfume-dataset | Review the Kaggle dataset license before redistribution. |

`dataset_audit.json` and `dataset_audit.csv` contain row counts and normalized
brand-name uniqueness results. Run `python analyze_datasets.py` to reproduce
the audit after adding or replacing source files.

## Unified application dataset

Run `python build_unified_dataset.py` to regenerate
`../fra_unified_cleaned.csv`. The builder standardizes high-confidence brand
aliases, preserves meaningful `+`/`-` product suffixes, keeps releases from
different years separate, fixes the Latin-1 encoding of the original source,
and enriches duplicates with non-empty fields from other sources.

The current build contains 90,549 unique brand/name/year records. Raw source
files remain unchanged.

## Fragrantica image URL resolver

`resolve_fragrantica_urls.py` processes image-missing records by rating count.
It queries search-engine-indexed Fragrantica results at a controlled rate,
rejects weak or ambiguous name/brand matches, and resumes from
`fragrantica_url_matches.csv`. Example pilot command:

`python resolve_fragrantica_urls.py --limit 20 --delay 2.5`

Run `build_unified_dataset.py` afterwards to apply accepted URLs. The resolver
does not crawl Fragrantica pages directly.
