"""Appending a later import preserves the installed observations."""

import gzip
import tempfile
import unittest
from datetime import date
from pathlib import Path
from unittest.mock import patch

import extend
from packages import encode, read_panel


class Extension(unittest.TestCase):
    def test_new_stations_and_report_parts_count_each_portal_record_once(self):
        existing = [{"portalUri": "temperature"}, {"parts": [{"portalUri": "report"}]}]
        added = [
            {"portalUri": "temperature"},
            {"portalUri": "rain"},
            {"portalUri": "rain"},
            {"parts": [{"portalUri": "report"}, {"portalUri": "supplement"}]},
            {"portalUri": None},
        ]
        self.assertEqual(
            extend.portal_links(added) - extend.portal_links(existing),
            {"rain", "supplement"},
        )

    def test_existing_plans_are_immutable(self):
        for changed in [{}, {"a": 2}, {"a": 1}]:
            with self.assertRaises(ValueError):
                extend.additions(changed, {"a": 1})
        self.assertEqual(extend.additions({"a": 1, "b": 2}, {"a": 1}), {"b": 2})

    @patch("extend.annual.build")
    def test_duplicate_failure_leaves_previous_panel_intact(self, build):
        day = date(2026, 12, 29)
        panel = dict(
            retrieved=str(day),
            records=[],
            sources=[dict(id="a")],
            series=[dict(id="first")],
        )
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "panel.gz"
            original = gzip.compress(encode(panel))
            path.write_bytes(original)
            build.return_value = dict(sources=[dict(id="b")], series=[dict(id="first")])
            with self.assertRaisesRegex(ValueError, "Previous plan keys"):
                extend.append(path, None, {"b": {}}, day, {})
            with self.assertRaisesRegex(ValueError, "predate"):
                extend.append(path, None, {"b": {}}, date(2026, 12, 28), {"a": {}})
            with self.assertRaisesRegex(ValueError, "Duplicate"):
                extend.append(path, None, {"b": {}}, day, {"a": {}})
            self.assertEqual(path.read_bytes(), original)
            build.return_value["series"] = [dict(id="second")]
            extend.append(path, None, {"b": {}}, date(2026, 12, 30), {"a": {}})
            header, *rows = read_panel(path)
            self.assertEqual(header["retrieved"], str(day))
            self.assertEqual(
                header["sources"], [dict(id="a"), dict(id="b", retrieved="2026-12-30")]
            )
            self.assertEqual(rows, [dict(id="first"), dict(id="second")])


if __name__ == "__main__":
    unittest.main()
