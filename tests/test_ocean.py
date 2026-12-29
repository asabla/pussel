"""Protect depth, coverage and sampling weights in the buoy summaries."""

import unittest

import annual_ocean

LAYOUT = {"station": "21", "name": "Boj", "parameter": "5"}


def archive(*readings):
    rows = [
        "Stationsnamn;Stationsid",
        "Boj;21",
        "",
        "Parameternamn;Enhet",
        "Havstemperatur;°C",
        "",
        "Datum Tid (UTC);Havstemperatur;Kvalitet;Mätdjup (m)",
        *readings,
    ]
    return "\n".join(rows).encode()


class BuoyObservations(unittest.TestCase):
    def test_equal_day_weights_preserve_extremes_and_exclude_unapproved_dates(self):
        raw = archive(
            "2024-02-28 01:00:00;-1;G;5",
            "2024-02-28 02:00:00;3;G;5",
            "2024-02-29 12:00:00;5;G;5",
            "2024-03-01 03:00:00;40;Y;5",
            "2024-03-02 04:00:00;41;O;5",
        )
        results = {
            axes[-1][1]: (value, unit)
            for axes, unit, _, value, _ in annual_ocean.observations(raw, LAYOUT)
        }
        self.assertEqual(
            results,
            {
                "mean": (3, "°C"),
                "min": (-1, "°C"),
                "max": (5, "°C"),
                "days": (2, "days"),
            },
        )

    def test_parallel_sensors_and_years_stay_separate(self):
        raw = archive(
            "2024-12-31 23:00:00;2;G;1",
            "2024-12-31 23:00:00;0;G;5",
            "2025-01-01 00:00:00;1;G;1",
            "2025-01-01 00:00:00;2;O;5",
        )
        means = {
            (axes[1][2], year): value
            for axes, _, year, value, _ in annual_ocean.observations(raw, LAYOUT)
            if axes[-1][1] == "mean"
        }
        self.assertEqual(means, {("1 m", 2024): 2, ("5 m", 2024): 0, ("1 m", 2025): 1})

    def test_invalid_archive_cannot_silently_change_a_summary(self):
        reading = "2024-01-01 12:00:00;2;G;5"
        raw = archive(reading)
        for invalid in (
            archive(reading, reading),
            raw.replace(b"Boj;21", b"Boj;22"),
            raw.replace("°C".encode(), b"PSU"),
            raw.replace(b";G;", b";X;"),
            raw.replace(b";2;", b";NaN;"),
            raw.replace(b";5", b";-1"),
        ):
            with self.assertRaises(ValueError):
                list(annual_ocean.observations(invalid, LAYOUT))

    def test_station_and_parameter_must_match_the_portal_link(self):
        root = annual_ocean.ROOT
        linked = {f"{root}/latest/parameter/5.json"}
        url = f"{root}/1.0/parameter/5/station/21/period/corrected-archive/data.csv"
        self.assertTrue(annual_ocean.archive_link(LAYOUT, url, linked))
        self.assertFalse(annual_ocean.archive_link(LAYOUT, url, set()))
        self.assertFalse(
            annual_ocean.archive_link(LAYOUT, url.replace("/21/", "/22/"), linked)
        )
        self.assertFalse(
            annual_ocean.archive_link(LAYOUT, url.replace("/5/", "/4/"), linked)
        )


if __name__ == "__main__":
    unittest.main()
