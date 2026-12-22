"""Other people's cars: a small city car, a hatchback, an estate car and a plain panel van.

One script for all four; the name of the output file says which one to make. They are nobody's make: simple
bodies with the proportions of cars on a Dutch street. The paint is white: the world gives every car its own
colour (the material "paint"), so one model makes a varied street.

Nodes, for the world's street life (game/world/Traffic/):
- Body: the car, its middle on the origin and its wheels on z = 0. The axles lie as far before the middle as
  behind it (wheelBase in game/world/kit/life.json, with the length and the width).
- Wheel: one wheel, its origin at its centre and its outer face at +X; all four are the same. Turning it about
  its local X axis by a positive angle rolls it forwards.
- BrakeLights, SignalLeft, SignalRight: the glasses of those lamps, a little proud of the body, to be shown lit
  when the car brakes or signals. Left is the driver's left, +X.

    blender --background --factory-startup --python-exit-code 1 --python tools/blender/cars.py -- --out game/art/models/car-hatchback.glb
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gm_blender as gm  # noqa: E402

# Lengths in metres; y runs from the nose (negative) to the tail. The cabin's outline is given at the belt line and
# at the roof: where the windscreen starts, and where the rear window ends.
CARS = {
    "car-city": dict(length=3.60, width=1.65, wheel_base=2.35, bottom=0.20, nose=0.62, bonnet=0.86, belt=0.94, tail=0.92,
                     roof=1.50, screen=(-1.02, -0.36), back=(1.70, 1.42), pillars=(0.42,), wheel=0.29, tumble=0.17),
    "car-hatchback": dict(length=4.20, width=1.78, wheel_base=2.60, bottom=0.19, nose=0.62, bonnet=0.88, belt=0.95, tail=0.93,
                          roof=1.46, screen=(-0.98, -0.20), back=(1.96, 1.42), pillars=(0.50, 1.34), wheel=0.31, tumble=0.20),
    "car-estate": dict(length=4.65, width=1.82, wheel_base=2.75, bottom=0.19, nose=0.62, bonnet=0.89, belt=0.96, tail=0.94,
                       roof=1.47, screen=(-1.05, -0.24), back=(2.22, 1.94), pillars=(0.50, 1.38), wheel=0.32, tumble=0.20),
    "car-van": dict(length=4.95, width=1.92, wheel_base=3.00, bottom=0.24, nose=0.72, bonnet=1.06, belt=1.12, tail=1.12,
                    roof=1.95, screen=(-1.72, -0.98), back=(2.44, 2.40), pillars=(-0.10,), wheel=0.33, tumble=0.09),
}


def palette():
    p = gm.Palette()
    p.define("paint", "#FFFFFF", roughness=0.42)
    p.define("trim", "#24292C", roughness=0.85)
    p.define("well", "#141718", roughness=0.95)
    p.define("glass", "#2C3A42", roughness=0.12, metallic=0.2)
    p.define("tyre", "#1E2225", roughness=0.95)
    p.define("rim", "#B9BEC2", roughness=0.45, metallic=0.3)
    p.define("headlight", "#EFEDE4", roughness=0.2)
    p.define("tail", "#8E2A22", roughness=0.35)
    p.define("indicator", "#D9923A", roughness=0.35)
    p.define("plate", "#F2C21B", roughness=0.6)
    p.define("brake-lit", "#FF3B25", roughness=0.3)
    p.define("signal-lit", "#FFA62B", roughness=0.3)
    return p


def lower_body(part, c):
    """From the sills to the bonnet and the belt line: one loft from the nose to the tail."""
    half = c["width"] / 2
    end = c["length"] / 2
    screen = c["screen"][0]
    b = c["bottom"]
    # (y, bottom, top, half width, chamfer of the top edge)
    stations = [
        (-end, b + 0.12, c["nose"] - 0.06, half * 0.74, 0.05),
        (-end + 0.07, b + 0.04, c["nose"] + 0.02, half * 0.88, 0.07),
        (-end + 0.24, b, c["nose"] + 0.09, half * 0.97, 0.09),
        (-end + 0.42, b, c["nose"] + 0.13, half, 0.10),
        (screen - 0.02, b, c["bonnet"], half, 0.09),
        (screen + 0.45, b, c["belt"], half, 0.05),
        (end - 0.40, b, c["belt"], half, 0.05),
        (end - 0.14, b + 0.02, c["tail"], half * 0.97, 0.06),
        (end - 0.03, b + 0.06, c["tail"] - 0.05, half * 0.90, 0.07),
        (end, b + 0.14, c["tail"] - 0.16, half * 0.82, 0.05),
    ]

    def ring(y, bottom, top, h, chamfer):
        # Starts on a side: the nose and the tail take the colour of the first strip, the paint.
        return [(h, y, bottom + 0.09), (h, y, top - chamfer), (h - chamfer * 1.2, y, top), (-h + chamfer * 1.2, y, top),
                (-h, y, top - chamfer), (-h, y, bottom + 0.09), (-h + 0.07, y, bottom), (h - 0.07, y, bottom)]

    part.loft([ring(*s) for s in stations], ["paint", "paint", "paint", "paint", "paint", "trim", "trim", "trim"])


def cabin(part, c, van):
    """Windows and roof: the outline at the belt line, drawn in to the outline of the roof."""
    half = c["width"] / 2
    belt = c["belt"] - 0.03
    edge = c["roof"] - 0.09
    lean = c["tumble"]
    (y0, r0), (y1, r1) = c["screen"], c["back"]

    # Round the car from the windscreen's left edge: the left side to the rear, the rear window, the right side back.
    def outline(z, screen, back, h, narrow):
        side = [(h - narrow * 1.6, screen), (h - narrow * 0.2, screen + 0.11 + narrow)]
        for pillar in c["pillars"]:
            # Under a sloping rear window the last pillar leans forward with it.
            y = min(pillar, back - narrow - 0.29)
            side += [(h, y - 0.045), (h, y + 0.045)]
        side += [(h - narrow * 0.2, back - 0.17 - narrow), (h - narrow * 1.6, back)]
        return [(x, y, z) for x, y in side] + [(-x, y, z) for x, y in reversed(side)]

    rings = [
        outline(belt, y0, y1, half - 0.035, 0.05),
        outline(edge, r0, r1, half - 0.035 - lean, 0.05),
        outline(c["roof"] - 0.025, r0 + 0.10, r1 - 0.07, half - 0.12 - lean, 0.06),
        outline(c["roof"], r0 + 0.34, r1 - 0.28, half - 0.30 - lean, 0.06),
    ]
    count = len(rings[0])
    windows = ["paint"] * count
    side = count // 2
    for s in range(1, side - 2, 2):
        # From a pillar to the next: glass; a van has glass in its front doors only.
        if not van or s == 1:
            windows[s] = windows[count - 2 - s] = "glass"
    windows[side - 1] = "paint" if van else "glass"
    windows[count - 1] = "glass"
    part.loft(rings[:2], windows, cap_first=False, cap_last=False)
    part.loft(rings[1:], "paint", cap_first=False, cap_last=True)

    # Mirrors.
    for x in (1, -1):
        lo, hi = sorted((x * (half - 0.02), x * (half + 0.13)))
        part.box((lo, y0 + 0.30, belt + 0.05), (hi, y0 + 0.39, belt + 0.19), "paint" if not van else "trim", 0.025)


def arch(axle, radius, wheel, bottom, steps=12):
    """The top of a wheel arch on a side, as (y, z) points from front to back above `bottom`."""
    lift = math.asin(max(-1.0, min(1.0, (bottom - wheel) / radius)))
    points = []
    for i in range(steps + 1):
        angle = math.pi - lift + (2 * lift - math.pi) * i / steps
        points.append((axle + radius * math.cos(angle), wheel + radius * math.sin(angle)))
    return points


def details(part, c, van):
    half = c["width"] / 2
    end = c["length"] / 2
    axles = (-c["wheel_base"] / 2, c["wheel_base"] / 2)
    radius = c["wheel"] + 0.065
    for side in (1, -1):
        plane = gm.Plane((side * (half + 0.001), 0, 0), (0, side, 0), (0, 0, 1), (side, 0, 0))

        def flat(points, n0, n1, material):
            part.prism(plane, [(side * y, z) for y, z in points], n0, n1, material)

        for axle in axles:
            flat(arch(axle, radius, c["wheel"], c["bottom"] + 0.02), 0.0, 0.003, "well")
        # The sill, the door lines and the handles.
        flat([(axles[0] + radius + 0.02, c["bottom"] + 0.09), (axles[1] - radius - 0.02, c["bottom"] + 0.09),
              (axles[1] - radius - 0.02, c["bottom"] + 0.17), (axles[0] + radius + 0.02, c["bottom"] + 0.17)], 0.0, 0.006, "trim")
        top = c["belt"] - 0.07
        doors = [c["screen"][0] + 0.32, *c["pillars"][:2]]
        for y in doors:
            if abs(y - axles[1]) > radius and abs(y - axles[0]) > radius:
                flat([(y - 0.008, c["bottom"] + 0.18), (y + 0.008, c["bottom"] + 0.18), (y + 0.008, top), (y - 0.008, top)], 0.0, 0.003, "trim")
        for y in doors[1:]:
            flat([(y - 0.24, top - 0.09), (y - 0.08, top - 0.09), (y - 0.08, top - 0.055), (y - 0.24, top - 0.055)], 0.0, 0.016, "trim" if van else "paint")

        # Lights at the corners, front and rear.
        x0, x1 = sorted((side * half * 0.50, side * half * 0.86))
        part.box((x0, -end + 0.015, c["nose"] - 0.12), (x1, -end + 0.20, c["nose"] - 0.01), "headlight", 0.02)
        x0, x1 = sorted((side * half * 0.66, side * half * 0.90))
        tall = 0.34 if van else 0.17
        part.box((x0, end - 0.16, c["tail"] - 0.14 - tall), (x1, end - 0.004, c["tail"] - 0.14), "tail", 0.012)
        part.box((x0, end - 0.16, c["tail"] - 0.21 - tall), (x1, end - 0.004, c["tail"] - 0.15 - tall), "indicator", 0.01)

    # Bumpers, a closed grille and the yellow plates.
    part.box((-half * 0.70, -end - 0.015, c["bottom"] + 0.10), (half * 0.70, -end + 0.10, c["bottom"] + 0.23), "trim", 0.02)
    part.box((-half * 0.42, -end - 0.004, c["nose"] - 0.13), (half * 0.42, -end + 0.06, c["nose"] - 0.09), "trim", 0.01)
    part.box((-0.26, -end - 0.025, c["bottom"] + 0.13), (0.26, -end - 0.01, c["bottom"] + 0.24), "plate")
    part.box((-half * 0.80, end - 0.12, c["bottom"] + 0.10), (half * 0.80, end + 0.015, c["bottom"] + 0.24), "trim", 0.02)
    part.box((-0.26, end - 0.05, c["tail"] - 0.37), (0.26, end + 0.012, c["tail"] - 0.26), "plate")
    if van:
        # The rear doors' middle line, and their windows.
        part.box((-0.008, end - 0.05, c["bottom"] + 0.26), (0.008, end + 0.004, c["tail"] - 0.18), "trim")


def lamp(c, name, colours, van, sides, material, z0, z1):
    half = c["width"] / 2
    end = c["length"] / 2
    part = gm.Part()
    for side in sides:
        x0, x1 = sorted((side * (half * 0.66 - 0.004), side * (half * 0.90 + 0.004)))
        part.box((x0, end - 0.10, z0), (x1, end + 0.004, z1), material, 0.012)
        if material == "signal-lit":
            # And at the front.
            x0, x1 = sorted((side * half * 0.78, side * (half * 0.87 + 0.004)))
            part.box((x0, -end + 0.010, c["nose"] - 0.125), (x1, -end + 0.20, c["nose"] - 0.005), material, 0.02)
    return part.build(name, colours)


def wheel(c, colours):
    part = gm.Part()
    r = c["wheel"]
    width = 0.19
    part.cylinder((0, 0, 0), "x", r, width, "tyre", segments=16)
    for face in (width / 2 + 0.004, -width / 2 - 0.004):
        part.cylinder((face, 0, 0), "x", r * 0.66, 0.012, "rim", segments=10)
        # Dark gaps between the spokes, so that one sees it turn.
        for i in range(5):
            angle = 2 * math.pi * i / 5
            y, z = r * 0.40 * math.cos(angle), r * 0.40 * math.sin(angle)
            part.cylinder((face + (0.004 if face > 0 else -0.004), y, z), "x", r * 0.13, 0.012, "well", segments=6)
    return part.build("Wheel", colours, location=(0, 0, r))


def main():
    out = gm.output_path()
    name = os.path.splitext(os.path.basename(out))[0]
    if name not in CARS:
        raise SystemExit(f"cars.py makes {', '.join(CARS)}, not '{name}'")
    c = CARS[name]
    van = name == "car-van"
    gm.reset()
    colours = palette()
    part = gm.Part()
    lower_body(part, c)
    cabin(part, c, van)
    details(part, c, van)
    part.build("Body", colours)
    tall = 0.34 if van else 0.17
    lamp(c, "BrakeLights", colours, van, (1, -1), "brake-lit", c["tail"] - 0.145 - tall, c["tail"] - 0.135)
    lamp(c, "SignalLeft", colours, van, (1,), "signal-lit", c["tail"] - 0.215 - tall, c["tail"] - 0.145 - tall)
    lamp(c, "SignalRight", colours, van, (-1,), "signal-lit", c["tail"] - 0.215 - tall, c["tail"] - 0.145 - tall)
    wheel(c, colours)
    print(f"{name}: {gm.triangles()} triangles")
    gm.export(out)


main()
