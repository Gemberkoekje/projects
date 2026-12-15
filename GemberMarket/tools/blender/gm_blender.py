"""Shared helpers for GemberMarket's hero-asset scripts (BUILD_BRIEF §8.4).

Every asset is modelled in code from simple closed solids with flat-colour materials: no textures, no
UV maps, and nothing made by generative AI. Units are metres. Blender's axes: Z up, and an asset's front
faces -Y, so the glTF exporter (+Y up) writes it facing +Z, which Godot calls the model front
(Vector3.ModelFront); +X is the asset's left as you face it, the right of someone looking at its front.

Only Python API that has been stable across Blender 4.x is used: Mesh.from_pydata, bmesh's
recalc_face_normals, Principled BSDF inputs by name, text curves turned into meshes through the
depsgraph, and the glTF exporter's long-standing options (any the running exporter doesn't know are
dropped, so a newer Blender still runs the scripts).

Each asset script runs as:

    blender --background --factory-startup --python-exit-code 1 --python <script> -- --out <file.glb>
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

# The GemberMarket folder: tools/blender/ is two levels down.
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def output_path():
    """The .glb path given after `--` as `--out <file>`."""
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(argv) != 2 or argv[0] != "--out":
        raise SystemExit("usage: blender --background --python <script> -- --out <file.glb>")
    return os.path.abspath(argv[1])


def reset():
    """An empty scene with factory settings, so nothing from a user's startup file leaks in."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def brand():
    """The chain's livery from the building kit (game/world/kit/buildings.json), so there is one source."""
    with open(os.path.join(ROOT, "game", "world", "kit", "buildings.json"), encoding="utf-8") as f:
        return json.load(f)["brand"]


def font_path(name):
    """A font bundled in game/fonts/ (SIL Open Font License, see game/fonts/SOURCES.md)."""
    path = os.path.join(ROOT, "game", "fonts", name)
    if not os.path.isfile(path):
        raise SystemExit(f"missing font {path}")
    return path


def linear(hex_colour):
    """An sRGB hex colour such as #1F5C4A as linear RGBA, which is what Blender and glTF store."""
    text = hex_colour.lstrip("#")
    channels = [int(text[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels) + (1.0,)


class Palette:
    """Named flat-colour materials, made once each."""

    def __init__(self):
        self.specs = {}
        self.made = {}

    def define(self, name, hex_colour, roughness=0.85, metallic=0.0):
        self.specs[name] = (hex_colour, roughness, metallic)

    def get(self, name):
        if name not in self.made:
            hex_colour, roughness, metallic = self.specs[name]
            material = bpy.data.materials.new(name)
            if not material.use_nodes:
                material.use_nodes = True
            shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
            shader.inputs["Base Color"].default_value = linear(hex_colour)
            shader.inputs["Roughness"].default_value = roughness
            shader.inputs["Metallic"].default_value = metallic
            material.diffuse_color = linear(hex_colour)
            self.made[name] = material
        return self.made[name]


class Plane:
    """A flat frame to draw 2D shapes on: a point, two axes in the plane (a, b) and its outward normal n."""

    def __init__(self, origin, a, b, n):
        self.origin = Vector(origin)
        self.a = Vector(a).normalized()
        self.b = Vector(b).normalized()
        self.n = Vector(n).normalized()

    def at(self, a, b, n=0.0):
        return self.origin + (self.a * a) + (self.b * b) + (self.n * n)

    def matrix(self):
        """Maps (a, b, n) coordinates to the world, e.g. for a text mesh laid out in its own XY plane."""
        return Matrix((
            (self.a.x, self.b.x, self.n.x, self.origin.x),
            (self.a.y, self.b.y, self.n.y, self.origin.y),
            (self.a.z, self.b.z, self.n.z, self.origin.z),
            (0, 0, 0, 1)))


class Part:
    """The geometry of one object, gathered as closed solids and turned into a mesh by build()."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.materials = []
        self.facing = []

    def _points(self, points, matrix=None):
        base = len(self.verts)
        for p in points:
            v = Vector(p)
            if matrix is not None:
                v = matrix @ v
            self.verts.append((v.x, v.y, v.z))
        return base

    def _faces(self, base, faces, material, facing=None):
        for face in faces:
            self.faces.append(tuple(base + i for i in face))
            self.materials.append(material)
            self.facing.append(facing)

    def box(self, lo, hi, material, chamfer=0.0, matrix=None):
        """An axis-aligned box from corner lo to corner hi, its edges chamfered by `chamfer` metres."""
        x = (lo[0], hi[0])
        y = (lo[1], hi[1])
        z = (lo[2], hi[2])
        c = min(chamfer, (x[1] - x[0]) / 2.05, (y[1] - y[0]) / 2.05, (z[1] - z[0]) / 2.05)
        if c <= 0.0005:
            points = [(x[i], y[j], z[k]) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
            base = self._points(points, matrix)
            faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
            self._faces(base, faces, material)
            return
        inset = lambda axis, i: axis[i] + c if i == 0 else axis[i] - c  # noqa: E731
        points = []
        for i in (0, 1):
            for j in (0, 1):
                for k in (0, 1):
                    points.append((x[i], inset(y, j), inset(z, k)))
                    points.append((inset(x, i), y[j], inset(z, k)))
                    points.append((inset(x, i), inset(y, j), z[k]))

        def idx(i, j, k, t):
            return ((i * 2 + j) * 2 + k) * 3 + t

        corners = [(0, 0), (1, 0), (1, 1), (0, 1)]
        faces = []
        for i in (0, 1):
            faces.append(tuple(idx(i, j, k, 0) for j, k in corners))
        for j in (0, 1):
            faces.append(tuple(idx(i, j, k, 1) for i, k in corners))
        for k in (0, 1):
            faces.append(tuple(idx(i, j, k, 2) for i, j in corners))
        for i in (0, 1):
            for j in (0, 1):
                faces.append((idx(i, j, 0, 0), idx(i, j, 0, 1), idx(i, j, 1, 1), idx(i, j, 1, 0)))
        for i in (0, 1):
            for k in (0, 1):
                faces.append((idx(i, 0, k, 0), idx(i, 0, k, 2), idx(i, 1, k, 2), idx(i, 1, k, 0)))
        for j in (0, 1):
            for k in (0, 1):
                faces.append((idx(0, j, k, 1), idx(0, j, k, 2), idx(1, j, k, 2), idx(1, j, k, 1)))
        for i in (0, 1):
            for j in (0, 1):
                for k in (0, 1):
                    faces.append((idx(i, j, k, 0), idx(i, j, k, 1), idx(i, j, k, 2)))
        base = self._points(points, matrix)
        self._faces(base, faces, material)

    def cylinder(self, centre, axis, radius, length, material, segments=16, matrix=None):
        """A cylinder around an axis ('x', 'y' or 'z') through `centre`, `length` long."""
        cx, cy, cz = centre
        points = []
        for end in (-0.5, 0.5):
            for s in range(segments):
                angle = 2 * math.pi * (s + 0.5) / segments
                p, q = radius * math.cos(angle), radius * math.sin(angle)
                h = end * length
                if axis == "x":
                    points.append((cx + h, cy + p, cz + q))
                elif axis == "y":
                    points.append((cx + p, cy + h, cz + q))
                else:
                    points.append((cx + p, cy + q, cz + h))
        faces = [tuple(range(segments)), tuple(range(segments, 2 * segments))]
        for s in range(segments):
            t = (s + 1) % segments
            faces.append((s, t, segments + t, segments + s))
        base = self._points(points, matrix)
        self._faces(base, faces, material)

    def prism(self, plane, polygon, n0, n1, material):
        """A 2D polygon on a plane, extruded along the plane's normal from n0 to n1."""
        count = len(polygon)
        points = [plane.at(a, b, n0) for a, b in polygon] + [plane.at(a, b, n1) for a, b in polygon]
        faces = [tuple(range(count)), tuple(range(count, 2 * count))]
        for s in range(count):
            t = (s + 1) % count
            faces.append((s, t, count + t, count + s))
        base = self._points(points)
        self._faces(base, faces, material)

    def stroke(self, plane, line, width, n0, n1, material):
        """A polyline drawn as one band `width` wide, with mitred corners and squared-off ends."""
        half = width / 2
        points = [Vector((a, b)) for a, b in line]
        directions = [(q - p).normalized() for p, q in zip(points, points[1:])]
        # Square ends: push the first and last points out along the line by half the width.
        points[0] = points[0] - directions[0] * half
        points[-1] = points[-1] + directions[-1] * half
        left, right = [], []
        for i, p in enumerate(points):
            before = directions[max(0, i - 1)]
            after = directions[min(len(directions) - 1, i)]
            normal = Vector((-before.y, before.x)) + Vector((-after.y, after.x))
            normal.normalize()
            scale = half / max(0.2, normal.dot(Vector((-after.y, after.x))))
            left.append(tuple(p + normal * scale))
            right.append(tuple(p - normal * scale))
        self.prism(plane, left + list(reversed(right)), n0, n1, material)

    def loft(self, rings, materials, cap_first=True, cap_last=True):
        """
        A tube through rings of points (each the same length): quads between neighbouring rings and,
        optionally, a cap on each end ring. `materials` names a material per strip (ring point i to
        i + 1), or one for all; the caps take the first.
        """
        count = len(rings[0])
        strips = materials if isinstance(materials, list) else [materials] * count
        base = self._points([p for ring in rings for p in ring])
        for r in range(len(rings) - 1):
            for s in range(count):
                t = (s + 1) % count
                face = (r * count + s, r * count + t, (r + 1) * count + t, (r + 1) * count + s)
                self._faces(base, [face], strips[s])
        if cap_first:
            self._faces(base, [tuple(range(count))], strips[0])
        if cap_last:
            last = (len(rings) - 1) * count
            self._faces(base, [tuple(last + s for s in range(count))], strips[0])
        return base

    def bridge(self, outer_base, inner_base, count, material):
        """Quads joining two rings already added by loft(), point for point (e.g. the rim of an opening)."""
        for s in range(count):
            t = (s + 1) % count
            self._faces(0, [(outer_base + s, outer_base + t, inner_base + t, inner_base + s)], material)

    def text(self, text, font, size, plane, material, lift=0.004, align="CENTER"):
        """
        Flat lettering, `lift` metres off a surface: the text's baseline middle (or left end) at the
        plane's origin, reading along a, up b, facing n. Returns its width. Single-sided to keep it cheap.
        """
        curve = bpy.data.curves.new("Lettering", "FONT")
        curve.body = text
        curve.font = bpy.data.fonts.load(font, check_existing=True)
        curve.size = size
        curve.extrude = 0.0
        curve.resolution_u = 2
        curve.align_x = align
        curve.fill_mode = "BOTH"
        holder = bpy.data.objects.new("Lettering", curve)
        bpy.context.scene.collection.objects.link(holder)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        mesh = bpy.data.meshes.new_from_object(holder.evaluated_get(depsgraph))
        matrix = plane.matrix() @ Matrix.Translation((0, 0, lift))
        base = self._points([v.co for v in mesh.vertices], matrix)
        self._faces(base, [tuple(p.vertices) for p in mesh.polygons], material, plane.n.copy())
        width = max(v.co.x for v in mesh.vertices) - min(v.co.x for v in mesh.vertices)
        bpy.data.objects.remove(holder)
        bpy.data.curves.remove(curve)
        bpy.data.meshes.remove(mesh)
        return width

    def build(self, name, palette, parent=None, location=(0.0, 0.0, 0.0)):
        """Makes the object: one material slot per material used, in first-use order; flat shaded."""
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        used = []
        for material in self.materials:
            if material not in used:
                used.append(material)
        for material in used:
            mesh.materials.append(palette.get(material))
        mesh.polygons.foreach_set("material_index", [used.index(m) for m in self.materials])
        # Every piece but lettering is a closed solid, so consistent outward normals follow from the shape;
        # lettering is flat and turned to face the way it was drawn.
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.faces.ensure_lookup_table()
        flip = [bm.faces[i] for i, n in enumerate(self.facing) if n is not None and bm.faces[i].normal.dot(n) < 0]
        if flip:
            bmesh.ops.reverse_faces(bm, faces=flip)
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.location = location
        if parent is not None:
            obj.parent = parent
        return obj


def rounded_rect(width, height, radius, steps=4, centre=(0.0, 0.0)):
    """A rectangle with rounded corners as a polygon, centred on `centre`."""
    cx, cy = centre
    hw, hh = width / 2, height / 2
    r = min(radius, hw, hh)
    points = []
    for (sx, sy, start) in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        ox, oy = cx + sx * (hw - r), cy + sy * (hh - r)
        for i in range(steps + 1):
            angle = math.radians(start + 90 * i / steps)
            points.append((ox + r * math.cos(angle), oy + r * math.sin(angle)))
    return points


def logo(part, plane, size, depth, palette_names=("brand-green", "brand-orange", "white")):
    """
    The GemberMarket mark from the design canvas (docs/reference): a green rounded square with an orange
    roof line and a white door, drawn from the canvas's 34-unit SVG. Centred on the plane's origin.
    """
    green, orange, white = palette_names
    unit = size / 34

    def p(x, y):
        return ((x - 17) * unit, (17 - y) * unit)

    part.prism(plane, rounded_rect(size, size, 9 * unit), 0, depth, green)
    part.stroke(plane, [p(9, 23), p(9, 14), p(17, 9), p(25, 14), p(25, 23)], 2.6 * unit, depth * 0.5, depth * 1.6, orange)
    part.stroke(plane, [p(14, 23), p(14, 17), p(20, 17), p(20, 23)], 2.0 * unit, depth * 0.5, depth * 1.6, white)


def export(path):
    """Writes every object in the scene to one binary glTF, with settings fixed so builds repeat."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    wanted = {
        "filepath": path,
        "export_format": "GLB",
        "use_selection": False,
        "export_yup": True,
        "export_apply": True,
        "export_texcoords": False,
        "export_normals": True,
        "export_tangents": False,
        "export_materials": "EXPORT",
        "export_vertex_color": "NONE",
        "export_attributes": False,
        "export_extras": False,
        "export_cameras": False,
        "export_lights": False,
        "export_animations": False,
        "export_skins": False,
        "export_morph": False,
    }
    known = {p.identifier for p in bpy.ops.export_scene.gltf.get_rna_type().properties}
    dropped = sorted(set(wanted) - known)
    if dropped:
        print(f"gm_blender: this exporter has no {', '.join(dropped)}; left at its defaults")
    bpy.ops.export_scene.gltf(**{k: v for k, v in wanted.items() if k in known})
    print(f"gm_blender: wrote {path} ({os.path.getsize(path)} bytes)")


def triangles():
    """How many triangles the scene's meshes make, for the build log."""
    total = 0
    for obj in bpy.context.scene.objects:
        if obj.type == "MESH":
            obj.data.calc_loop_triangles()
            total += len(obj.data.loop_triangles)
    return total
