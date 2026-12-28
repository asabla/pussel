"""Protect catalogue scope when upstream records and classifications change."""

import unittest

import catalogue_counts as counts


def search_response():
    return f"""
    <result xmlns:h="{counts.HERITAGE[1:-1]}">
      <echo><method>search</method><query>serviceOrganizationFull="Museum"</query></echo>
      <totalHits>120</totalHits>
      <records><record><h:serviceOrganizationFull>Museum</h:serviceOrganizationFull></record></records>
    </result>
    """


def register(records):
    return f"""
    <rdf:RDF xmlns:rdf="{counts.RDF[1:-1]}" xmlns:s="{counts.SPECIFICATIONS[1:-1]}">
      <rdf:Description rdf:about="supporting-document" />
      {records}
    </rdf:RDF>
    """


def specification(identifier, *areas):
    tags = "".join(
        f'<s:hslomr rdf:resource="{counts.AREA_PREFIX}{area}" />' for area in areas
    )
    return f"""
    <rdf:Description rdf:about="{identifier}">
      <rdf:type rdf:resource="{counts.STANDARD}" />
      {tags}
    </rdf:Description>
    """


class HeritageCollections(unittest.TestCase):
    def test_one_sample_identifies_the_collection_but_does_not_limit_the_total(self):
        self.assertEqual(counts.collection_size(search_response(), "Museum"), 120)

    def test_rejects_another_search_or_another_institutions_record(self):
        for field in ('"Museum"', ">Museum<"):
            with self.subTest(field=field), self.assertRaises(ValueError):
                counts.collection_size(
                    search_response().replace(field, field.replace("Museum", "Other")),
                    "Museum",
                )

    def test_rejects_an_empty_result_with_a_sample_record(self):
        with self.assertRaises(ValueError):
            counts.collection_size(search_response().replace("120", "0"), "Museum")

    def test_link_must_restrict_the_search_to_the_named_institution(self):
        url = (
            counts.HERITAGE_API
            + "?method=search&query=serviceOrganizationFull%3D%22Museum%22&hitsPerPage=1"
        )
        linked = [counts.HERITAGE_API]
        self.assertTrue(counts.collection_link(url, linked, "Museum"))
        self.assertFalse(counts.collection_link(url, linked, "Other"))
        self.assertFalse(counts.collection_link(url, [], "Museum"))


class CareSpecifications(unittest.TestCase):
    def test_total_ignores_supporting_documents_and_counts_multiple_areas_once(self):
        records = specification("one", "a", "b") + specification("two", "b")
        self.assertEqual(
            counts.care_specifications(register(records)), (2, {"a": 1, "b": 2})
        )

    def test_rejects_repeated_identities_and_incomplete_or_repeated_areas(self):
        for records in (
            "",
            specification("", "a"),
            specification("one", "a") * 2,
            specification("one"),
            specification("one", "a", "a"),
            specification("one", "a").replace(counts.AREA_PREFIX, "urn:unknown:"),
        ):
            with self.subTest(records=records), self.assertRaises(ValueError):
                counts.care_specifications(register(records))


if __name__ == "__main__":
    unittest.main()
