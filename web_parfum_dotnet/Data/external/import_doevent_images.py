"""Extract only image files referenced by the doevent perfume CSV."""

from __future__ import annotations

import csv
import shutil
import zipfile
from pathlib import Path, PurePosixPath


HERE = Path(__file__).resolve().parent
CSV_PATH = HERE / "doevent_perfumes_2024.csv"
ZIP_PATH = HERE / "doevent_images.zip"
OUTPUT_DIR = HERE.parent.parent / "wwwroot" / "images" / "perfumes" / "doevent"


def referenced_names() -> set[str]:
    with CSV_PATH.open("r", encoding="utf-8-sig", newline="") as handle:
        rows = csv.DictReader(handle, delimiter="|")
        names = {row["image_name"].strip() for row in rows if row.get("image_name", "").strip()}

    unsafe = {name for name in names if Path(name).name != name or name in {".", ".."}}
    if unsafe:
        raise ValueError(f"Unsafe image names in CSV: {sorted(unsafe)[:5]}")
    return names


def main() -> None:
    wanted = referenced_names()
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    extracted = 0
    skipped_existing = 0
    archive_names: set[str] = set()

    with zipfile.ZipFile(ZIP_PATH) as archive:
        for member in archive.infolist():
            if member.is_dir():
                continue
            basename = PurePosixPath(member.filename).name
            archive_names.add(basename)
            if basename not in wanted:
                continue

            destination = OUTPUT_DIR / basename
            if destination.exists() and destination.stat().st_size == member.file_size:
                skipped_existing += 1
                continue

            with archive.open(member) as source, destination.open("wb") as target:
                shutil.copyfileobj(source, target, length=1024 * 1024)
            extracted += 1

    missing = wanted - archive_names
    if missing:
        raise RuntimeError(f"{len(missing)} referenced images are missing from archive")

    print(f"Referenced: {len(wanted)}")
    print(f"Extracted: {extracted}")
    print(f"Already current: {skipped_existing}")
    print(f"Output: {OUTPUT_DIR}")


if __name__ == "__main__":
    main()
