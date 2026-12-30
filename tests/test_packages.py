"""Contract checks for the transition from compiler output to selective installs."""

import gzip
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import packages
import restore


class DataPackages(unittest.TestCase):
    def test_measure_cannot_reuse_an_annual_view_path(self):
        path = "sweden.energy.production"
        supply = dict(owner="energy", paths=[path], measures=[])
        generation = dict(owner="energy", paths=[path], measures=[])
        packages.check_measure_paths([supply, generation])
        generation["measures"].append("production")
        with self.assertRaisesRegex(ValueError, path):
            packages.check_measure_paths([supply, generation])

    def test_manifest_covers_the_canonical_subjects(self):
        data = packages.ROOT / "Data"
        manifest = json.loads((data / "packages.json").read_text())
        model = json.loads((data / "domain-model.json").read_text())
        packages.check_measure_paths(model)
        self.assertEqual(set(manifest["subjects"]), {c["owner"] for c in model})
        for key in ("series", "observations"):
            total = sum(p[key] for p in manifest["subjects"].values())
            self.assertEqual(total, manifest["catalogue"][key])
        self.assertEqual(manifest["model"], packages.digest(data / "domain-model.json"))
        self.assertEqual(
            manifest["schema"], packages.digest(packages.ROOT / "schema.graphql")
        )

    def test_alternate_publications_follow_the_canonical_owner(self):
        group = dict(field="wind", items=[dict(id="first")])
        rule = dict(target="old.wind", alternatives=[dict(series="other")])
        metadata = dict(topics=[dict(field="old", groups=[group])], evidence=[rule])
        model = [dict(owner="energy", measures=["wind"])]
        with patch.object(Path, "read_text", return_value='{"old.wind":"first"}'):
            assignments = packages.partition(metadata, model)
        self.assertEqual(assignments["first"][:3], ("energy", "wind", 0))
        self.assertEqual(assignments["other"], ("energy", "wind", -1, None))
        self.assertNotIn("items", group)

    def test_projection_preserves_missing_years_and_publications(self):
        row = dict(
            id="x",
            sourceId="source",
            label="test",
            unit="%",
            points=[
                dict(year=2023, value=None, flag="b"),
                dict(year=2024, value=0, publication="successor"),
            ],
        )
        projected = packages.projection(row, ("work", "rate", 0, {}))
        self.assertEqual(projected["years"], [2024])
        self.assertEqual(projected["publications"], ["successor"])
        self.assertNotIn("points", projected)
        row["points"].append(row["points"][-1])
        with self.assertRaisesRegex(ValueError, "repeated"):
            packages.projection(row, ("work", "rate", 0, {}))

    def test_panel_reader_handles_a_split_utf8_row_and_rejects_truncation(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "panel.gz"
            header = {"title": "År"}
            rows = [{"id": "å" * (4 << 20)}, {"id": "two"}]
            encoded = packages.encode(dict(header, series=rows))
            path.write_bytes(gzip.compress(encoded))
            self.assertEqual(list(packages.read_panel(path)), [header, *rows])
            path.write_bytes(gzip.compress(encoded[:-2]))
            with self.assertRaises(ValueError):
                list(packages.read_panel(path))

    def test_compiler_restore_preserves_unreviewed_local_changes(self):
        with tempfile.TemporaryDirectory() as tmp:
            target = Path(tmp) / "changes.gz"
            target.write_bytes(b"edits")
            with self.assertRaisesRegex(ValueError, "differs"):
                restore.restore(target.parent, "test", target.name, "wrong")
            self.assertEqual(target.read_bytes(), b"edits")


if __name__ == "__main__":
    unittest.main()
