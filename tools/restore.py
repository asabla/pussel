"""Restore pinned compiler inputs for reconciliation and legacy export tools."""

import json
import os
import shutil
import tempfile
import urllib.request
from pathlib import Path

from packages import ROOT, digest


def restore(directory: Path, release: str, filename: str, checksum: str) -> None:
    target = directory / filename
    if target.exists():
        if digest(target) != checksum:
            raise ValueError(
                f"{target} differs from the manifest. Preserve local work before restoring."
            )
        return
    if os.getenv("PUSSEL_OFFLINE") == "1":
        raise FileNotFoundError(f"Missing offline compiler input {target}")
    base = os.getenv(
        "PUSSEL_PACKAGE_URL", "https://github.com/asabla/pussel/releases/download"
    )
    if not base.startswith("https://"):
        raise ValueError("Compiler downloads require HTTPS")
    url = f"{base.rstrip('/')}/{release}/{filename}"
    with tempfile.TemporaryDirectory(dir=directory) as tmp:
        staged = Path(tmp) / filename
        with (
            urllib.request.urlopen(url, timeout=300) as response,
            staged.open("wb") as stream,
        ):
            shutil.copyfileobj(response, stream)
        if digest(staged) != checksum:
            raise ValueError(f"Unexpected checksum for {filename}")
        staged.replace(target)


if __name__ == "__main__":
    data = ROOT / "Data"
    manifest = json.loads((data / "packages.json").read_text())
    for name, key in (("national", "revision"), ("semantics", "version")):
        restore(data, manifest["release"], f"{name}.json.gz", manifest[key])
