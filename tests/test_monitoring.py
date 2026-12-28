"""Protect coverage, coordinate order and public scope in the monitoring register."""

import unittest
from uuid import UUID

import monitoring


def site(number=1, **properties):
    return dict(
        type="Feature",
        geometry=dict(type="Point", coordinates=[18.2, 59.4]),
        properties=dict(
            {
                "uuid": str(UUID(int=number)),
                "name": None,
                "classified": False,
                "datahost_id": 7,
            },
            **properties,
        ),
    )


def collection(*sites):
    return dict(
        type="FeatureCollection",
        crs=dict(properties=dict(name="urn:ogc:def:crs:EPSG::4326")),
        numberMatched=len(sites),
        numberReturned=len(sites),
        features=sites,
    )


class Monitoring(unittest.TestCase):
    def test_colocated_sites_are_distinct_and_unmapped_records_are_excluded(self):
        missing = dict(site(3), geometry=None)
        points = monitoring.locations(collection(site(2), missing, site()), 7)
        self.assertEqual(len(points), 2)
        self.assertEqual(points[0]["id"], str(UUID(int=1)))
        self.assertEqual(points[1]["longitude"], 18.2)
        self.assertEqual(points[1]["latitude"], 59.4)

    def test_rejects_repeated_private_and_unrelated_sites(self):
        for other in (site(), site(2, classified=True), site(2, datahost_id=8)):
            with self.subTest(other=other), self.assertRaises(ValueError):
                monitoring.locations(collection(site(), other), 7)

    def test_rejects_truncation_or_another_reference_system(self):
        for data in (
            dict(collection(site()), numberMatched=2),
            dict(collection(site()), crs=dict(properties=dict(name="EPSG:3006"))),
        ):
            with self.subTest(data=data), self.assertRaises(ValueError):
                monitoring.locations(data, 7)

    def test_rejects_swapped_and_nonfinite_coordinates(self):
        for values in ([59.4, 18.2], [float("nan"), 59.4]):
            with self.subTest(values=values), self.assertRaises(ValueError):
                monitoring.point(dict(type="Point", coordinates=values))


if __name__ == "__main__":
    unittest.main()
