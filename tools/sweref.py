"""Convert SWEREF 99 TM metres to geographic degrees for western Sweden."""

from math import atan, cos, cosh, degrees, pi, sin, sinh, sqrt, tan


def geographic(northing, easting):
    # EPSG:3006 uses GRS80 with central meridian 15° E. Regional bounds catch
    # swapped CSV axes before the inverse Transverse Mercator calculation.
    if not (6300000 < northing < 6600000 and 250000 < easting < 500000):
        raise ValueError("Outside the reviewed western Sweden grid")
    flattening = 1 / 298.257222101
    e2 = flattening * (2 - flattening)
    n = flattening / (2 - flattening)
    radius = 6378137 / (1 + n) * (1 + n**2 / 4 + n**4 / 64)
    xi = northing / (0.9996 * radius)
    eta = (easting - 500000) / (0.9996 * radius)
    # Fourth-order Krüger inverse series, using the original grid angles
    # in every term before recovering latitude on the ellipsoid.
    coefficients = (
        n / 2 - 2 * n**2 / 3 + 37 * n**3 / 96 - n**4 / 360,
        n**2 / 48 + n**3 / 15 - 437 * n**4 / 1440,
        17 * n**3 / 480 - 37 * n**4 / 840,
        4397 * n**4 / 161280,
    )
    north, east = xi, eta
    for order, beta in enumerate(coefficients, 1):
        harmonic = 2 * order
        north -= beta * sin(harmonic * xi) * cosh(harmonic * eta)
        east -= beta * cos(harmonic * xi) * sinh(harmonic * eta)
    longitude = 15 + degrees(atan(sinh(east) / cos(north)))
    conformal = atan(sin(north) / sqrt(sinh(east) ** 2 + cos(north) ** 2))
    # Solve the conformal latitude relation to sub-microdegree precision.
    eccentricity = sqrt(e2)
    latitude = conformal
    for _ in range(5):
        offset = eccentricity * sin(latitude)
        factor = ((1 + offset) / (1 - offset)) ** (eccentricity / 2)
        latitude = 2 * atan(tan(conformal / 2 + pi / 4) * factor) - pi / 2
    return round(degrees(latitude), 6), round(longitude, 6)
