"""
TOV Lattice Guard

Generates a conformal lattice structure for a laptop guard using Autodesk Fusion 360's API.
"""

import math
import traceback
import adsk.core
import adsk.fusion


def get_path_length(u_frac, params):
    """
    Calculates the linear distance along the center spine for a given U-fraction.

    Args:
        u_frac (float): Normalized grid index along the U-axis.
        params (dict): Parametric dimensions and grid counts.

    Returns:
        float: Linear distance along the spine curve/path.
    """
    Nleg1 = params['Nleg1']
    Narc = params['Narc']
    Nleg2 = params['Nleg2']
    ext_len = params['ext_len']
    arc_len = params['arc_len']

    if u_frac <= Nleg1:
        return (u_frac / Nleg1) * ext_len if Nleg1 > 0 else 0.0
    elif u_frac <= Nleg1 + Narc:
        u_arc = u_frac - Nleg1
        return ext_len + (u_arc / Narc) * arc_len if Narc > 0 else ext_len
    else:
        u_leg2 = u_frac - (Nleg1 + Narc)
        return ext_len + arc_len + (u_leg2 / Nleg2) * ext_len if Nleg2 > 0 else ext_len + arc_len


def get_conformal_node(u_frac, v_frac, z_frac, params, cache):
    """
    Maps grid space indices (u, v, z) to 3D Cartesian coordinates (Point3D),
    accounting for conformal geometry, seating grooves, and hole clearances.
    Uses memoization to eliminate duplicate node coordinate evaluations.

    Args:
        u_frac (float): Grid coordinate along the spine path.
        v_frac (float): Grid coordinate across the radial thickness.
        z_frac (float): Grid coordinate along the vertical height.
        params (dict): Geometric parameters and configuration options.
        cache (dict): Coordinate lookup table for caching Point3D objects.

    Returns:
        adsk.core.Point3D: The transformed 3D spatial coordinate.
    """
    cache_key = (round(u_frac, 5), round(v_frac, 5), round(z_frac, 5))
    if cache_key in cache:
        return cache[cache_key]

    r_in = params['r_in']
    r_out = params['r_out']
    ext_len = params['ext_len']
    h = params['height']
    g_depth = params['groove_depth']
    g_height = params['groove_height']
    g_width = params['groove_width']
    h_diam = params['hole_diam']
    h_depth = params['hole_depth']
    Nv, Nz = params['Nv'], params['Nz']
    Nleg1, Narc, Nleg2 = params['Nleg1'], params['Narc'], params['Nleg2']
    hole_centers = params['hole_centers']

    z_real = (z_frac / Nz) * h

    s_pos = get_path_length(u_frac, params)
    s_center = params['total_len'] / 2.0
    s_min = s_center - (g_width / 2.0)
    s_max = s_center + (g_width / 2.0)

    z_groove_min = (h - g_height) / 2.0
    z_groove_max = (h + g_height) / 2.0
    cur_r_in = r_in
    if g_depth > 0 and g_height > 0:
        if (z_groove_min <= z_real <= z_groove_max) and (s_min <= s_pos <= s_max):
            cur_r_in = r_in + g_depth

    r_cur = cur_r_in + (v_frac / Nv) * (r_out - cur_r_in)
    x, y = 0.0, 0.0

    if u_frac <= Nleg1:
        dist = (1.0 - u_frac / Nleg1) * ext_len if Nleg1 > 0 else 0.0
        x = r_cur
        y = -dist
    elif u_frac <= Nleg1 + Narc:
        u_arc = u_frac - Nleg1
        theta = (u_arc / Narc) * (math.pi / 2.0)
        x = r_cur * math.cos(theta)
        y = r_cur * math.sin(theta)
    else:
        u_leg2 = u_frac - (Nleg1 + Narc)
        dist = (u_leg2 / Nleg2) * ext_len if Nleg2 > 0 else 0.0
        x = -dist
        y = r_cur

    if h_diam > 0 and h_depth > 0 and z_real >= (h - h_depth):
        h_radius = h_diam / 2.0
        for hc in hole_centers:
            dx = x - hc[0]
            dy = y - hc[1]
            dist_hole = math.hypot(dx, dy)
            if dist_hole < h_radius:
                norm_x = dx / dist_hole if dist_hole > 1e-6 else 1.0
                norm_y = dy / dist_hole if dist_hole > 1e-6 else 0.0
                x = hc[0] + norm_x * h_radius
                y = hc[1] + norm_y * h_radius

    pt = adsk.core.Point3D.create(x, y, z_real)
    cache[cache_key] = pt
    return pt


def add_strut(pA, pB, strut_pairs, seen, unique_nodes):
    """
    Registers a structural strut connection between two points, avoiding duplicate
    connections and zero-length struts.

    Args:
        pA (adsk.core.Point3D): Starting endpoint of the strut.
        pB (adsk.core.Point3D): Ending endpoint of the strut.
        strut_pairs (list): Output list storing unique point pairs.
        seen (set): Tracking set to filter duplicate line connections.
        unique_nodes (dict): Tracking dictionary storing unique node coordinates.
    """
    if pA.distanceTo(pB) < 1e-4:
        return

    tA = (round(pA.x, 4), round(pA.y, 4), round(pA.z, 4))
    tB = (round(pB.x, 4), round(pB.y, 4), round(pB.z, 4))

    unique_nodes[tA] = pA
    unique_nodes[tB] = pB

    if tA > tB:
        tA, tB = tB, tA

    pair_key = (tA, tB)
    if pair_key not in seen:
        seen.add(pair_key)
        strut_pairs.append((pA, pB))


def binary_union(temp_mgr, bodies):
    """
    Unions a list of B-Rep bodies using a binary tree divide-and-conquer strategy.
    Reduces Boolean operation time complexity from quadratic to logarithmic progression.

    Args:
        temp_mgr (adsk.fusion.TemporaryBRepManager): Active temporary B-Rep manager.
        bodies (list): List of adsk.fusion.BRepBody objects to union.

    Returns:
        adsk.fusion.BRepBody: Single consolidated B-Rep body.
    """
    if not bodies:
        return None

    while len(bodies) > 1:
        next_level = []
        for i in range(0, len(bodies), 2):
            if i + 1 < len(bodies):
                temp_mgr.booleanOperation(
                    bodies[i],
                    bodies[i + 1],
                    adsk.fusion.BooleanTypes.UnionBooleanType
                )
                next_level.append(bodies[i])
            else:
                next_level.append(bodies[i])
        bodies = next_level

    return bodies[0]


def run(context):
    ui = None
    try:
        app = adsk.core.Application.get()
        ui = app.userInterface
        design = adsk.fusion.Design.cast(app.activeProduct)

        rootComp = design.rootComponent
        newOcc = rootComp.occurrences.addNewComponent(adsk.core.Matrix3D.create())
        comp = newOcc.component
        comp.name = "TOV Lattice Guard"

        params = {
            'r_in': 2.5,          # Inner Radius (cm)
            'r_out': 3.5,         # Outer Radius (cm)
            'ext_len': 1.5,       # Extension Length (cm)
            'height': 3.0,        # Total Height (cm)
            'groove_depth': 0.3,  # Groove Depth (cm)
            'groove_height': 0.8, # Groove Height (cm)
            'hole_diam': 0.4,     # Hole Diameter (cm)
            'hole_depth': 1.5,    # Hole Depth (cm)
            'cell_size': 0.8,     # Target Cell Size (cm)
            'strut_radius': 0.07  # Strut Radius (cm)
            
            # You can optionally specify groove_width or edit the percentage of the total length
            # 'groove_width': 3   # Groove Width (cm)
        }
        
        r_thick = params['r_out'] - params['r_in']
        r_mid = (params['r_in'] + params['r_out']) / 2.0
        arc_len = r_mid * (math.pi / 2.0)
        s = params['cell_size']

        params['arc_len'] = arc_len
        params['total_len'] = 2.0 * params['ext_len'] + arc_len

        if 'groove_width' not in params:
            params['groove_width'] = params['total_len'] * 0.5

        params['Nv'] = max(1, round(r_thick / s))
        params['Nz'] = max(1, round(params['height'] / s))
        params['Narc'] = max(1, round(arc_len / s))
        params['Nleg1'] = max(1, round(params['ext_len'] / s)) if params['ext_len'] > 0 else 0
        params['Nleg2'] = params['Nleg1']
        Nu = params['Nleg1'] + params['Narc'] + params['Nleg2']

        if params['ext_len'] > 0:
            params['hole_centers'] = [
                (r_mid, -params['ext_len'] / 2.0),
                (-params['ext_len'] / 2.0, r_mid)
            ]
        else:
            params['hole_centers'] = [
                (r_mid * math.cos(math.radians(22.5)), r_mid * math.sin(math.radians(22.5))),
                (r_mid * math.cos(math.radians(67.5)), r_mid * math.sin(math.radians(67.5)))
            ]

        strut_pairs = []
        seen = set()
        unique_nodes = {}
        node_cache = {}

        for iu in range(Nu):
            for iv in range(params['Nv']):
                for iz in range(params['Nz']):
                    c_oct = get_conformal_node(iu + 0.5, iv + 0.5, iz + 0.5, params, node_cache)

                    fc_list = [
                        get_conformal_node(iu + 0.5, iv + 0.5, iz, params, node_cache),
                        get_conformal_node(iu + 0.5, iv + 0.5, iz + 1.0, params, node_cache),
                        get_conformal_node(iu + 0.5, iv, iz + 0.5, params, node_cache),
                        get_conformal_node(iu + 0.5, iv + 1.0, iz + 0.5, params, node_cache),
                        get_conformal_node(iu, iv + 0.5, iz + 0.5, params, node_cache),
                        get_conformal_node(iu + 1.0, iv + 0.5, iz + 0.5, params, node_cache)
                    ]
                    for fc in fc_list:
                        add_strut(c_oct, fc, strut_pairs, seen, unique_nodes)

                    for cx in [0, 1]:
                        for cy in [0, 1]:
                            for cz in [0, 1]:
                                corner = get_conformal_node(iu + cx, iv + cy, iz + cz, params, node_cache)
                                fc_xy = get_conformal_node(iu + 0.5, iv + 0.5, iz + cz, params, node_cache)
                                fc_xz = get_conformal_node(iu + 0.5, iv + cy, iz + 0.5, params, node_cache)
                                fc_yz = get_conformal_node(iu + cx, iv + 0.5, iz + 0.5, params, node_cache)

                                tet_centroid = get_conformal_node(
                                    iu + (cx / 2.0) + 0.25,
                                    iv + (cy / 2.0) + 0.25,
                                    iz + (cz / 2.0) + 0.25,
                                    params,
                                    node_cache
                                )

                                for v in [corner, fc_xy, fc_xz, fc_yz]:
                                    add_strut(tet_centroid, v, strut_pairs, seen, unique_nodes)

        temp_mgr = adsk.fusion.TemporaryBRepManager.get()
        strut_radius = params['strut_radius']

        # Construct batch geometric primitives
        sphere_bodies = [temp_mgr.createSphere(pt, strut_radius) for pt in unique_nodes.values()]
        cylinder_bodies = [temp_mgr.createCylinderOrCone(pA, strut_radius, pB, strut_radius) for pA, pB in strut_pairs]

        # Consolidate via pairwise binary trees
        master_spheres = binary_union(temp_mgr, sphere_bodies)
        master_cylinders = binary_union(temp_mgr, cylinder_bodies)

        # Merge final sphere and cylinder master bodies
        master_body = None
        if master_spheres and master_cylinders:
            temp_mgr.booleanOperation(
                master_spheres,
                master_cylinders,
                adsk.fusion.BooleanTypes.UnionBooleanType
            )
            master_body = master_spheres
        elif master_spheres:
            master_body = master_spheres
        elif master_cylinders:
            master_body = master_cylinders

        base_feature = comp.features.baseFeatures.add()
        base_feature.startEdit()
        if master_body:
            comp.bRepBodies.add(master_body, base_feature)
        base_feature.finishEdit()

        ui.messageBox(f"Generated Conformal TOV Lattice Guard with {len(strut_pairs)} struts.")

    except:
        if ui:
            ui.messageBox('Failed:\n{}'.format(traceback.format_exc()))
