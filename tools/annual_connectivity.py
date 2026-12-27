"""Publish national network availability and aggregate survey responses separately."""

from collections import Counter
from decimal import Decimal
from urllib.parse import parse_qs, unquote, urlsplit

from annual_public import cell, sheet, table


def workbook_link(url, links):
    # The portal points at an Office viewer with the PTS distribution encoded in src.
    # Only match metadata here. Downloads use the pinned, allowlisted publisher URL.
    if urlsplit(url).netloc != "statistik.pts.se":
        return False
    for link in links:
        viewer = urlsplit(link)
        if viewer.netloc == "view.officeapps.live.com" and viewer.scheme == "https":
            if parse_qs(viewer.query).get("src") in ([url], [unquote(url)]):
                return True
            if any(
                unquote(src) == unquote(url)
                for src in parse_qs(viewer.query).get("src", [])
            ):
                return True
    return False


def percentage(token):
    share = Decimal(token)
    if not share.is_finite() or not 0 <= share <= 1:
        raise ValueError("Invalid network coverage share")
    return round(float(share * 100), 6)


def networks(raw, spec):
    if "mobile" in spec:
        rows = dict(sheet(raw, 2))
        if rows[1]["A"] != spec["reference"] or rows[2] != spec["header"]:
            raise ValueError("Mobile coverage year or columns changed")
        (national,) = [r for r in rows.values() if r.get("B") == "riket"]
        if national["A"] != "Hela landet":
            raise ValueError("Expected national mobile coverage")
        for col, (service, loss) in spec["mobile"].items():
            yield cell(
                dict(Service=service, Loss=loss),
                spec["year"],
                "percent",
                percentage(national[col]),
            )
        return

    for tab in spec["sheets"]:
        rows = iter(sheet(raw, tab["index"]))
        if next(rows) != (1, tab["headers"]):
            raise ValueError("Broadband mapping table changed")
        seen = set()
        for _, row in rows:
            if (
                row["A"] != tab["base"]
                or row["B"] != "riksnivå"
                or row[spec["country"]] != "Sverige"
            ):
                raise ValueError("Expected national broadband coverage")
            year = int(row[spec["year"]])
            area = {
                "glesbyggt": "Sparsely built",
                "tätbyggt": "Densely built",
                "total": "All",
            }[row["C"]]
            if (year, area) in seen:
                raise ValueError("Duplicate national broadband total")
            seen.add((year, area))
            for col, metric in spec["metrics"].items():
                token = row.get(col)
                if token not in (None, "", "n.a."):
                    yield cell(
                        dict(Population=tab["population"], Area=area, Metric=metric),
                        year,
                        "percent",
                        percentage(token),
                    )


def participation(raw, spec):
    # Never publish individual rows or free-text answers. Each denominator is
    # specific to a question and includes explicit unsure responses.
    totals = Counter()
    for row in table(raw, spec):
        age = spec["ages"][row[38]]
        for index, (question, options) in spec["questions"].items():
            answer = row[int(index)]
            if not answer:
                continue
            category = options[answer]
            for group in ("All", age) if age else ("All",):
                totals[question, group, category] += 1
                totals[question, group, "Answered"] += 1
    for (question, age, answer), count in totals.items():
        yield cell(
            dict(Question=question, Age=age, Answer=answer),
            spec["year"],
            "responses",
            count,
        )
