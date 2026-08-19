FeatureScript 3044;
import(path : "onshape/std/common.fs", version : "3044.0");

/*
 * Enum defining selectable internal lattice topologies.
 */
export enum LatticeType
{
    annotation { "Name" : "BCC (Body-Centered Cubic)" }
    BCC,
    annotation { "Name" : "Double Octagon" }
    DOUBLE_OCTAGON
}

/*
 * Laptop Corner Lattice Guard
 * Parametric protective corner guard with switchable internal lattice structures.
 */
annotation { "Feature Type Name" : "Laptop Corner Lattice Guard" }
export const laptopCornerGuard = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Lattice Type", "UIHint" : "SHOW_LABEL" }
        definition.latticeType is LatticeType;

        annotation { "Name" : "Outer Radius", "Description" : "Outer radial arc of the protective corner guard" }
        isLength(definition.outerRadius, { (millimeter) : [10, 35, 100] } as LengthBoundSpec);

        annotation { "Name" : "Inner Radius", "Description" : "Inner radius fitting the laptop corner curvature" }
        isLength(definition.innerRadius, { (millimeter) : [5, 25, 80] } as LengthBoundSpec);

        annotation { "Name" : "Total Height", "Description" : "Total vertical extrusion height" }
        isLength(definition.height, { (millimeter) : [5, 30, 100] } as LengthBoundSpec);

        annotation { "Name" : "Inner Groove Depth", "Description" : "Horizontal depth of the laptop bezel seating channel" }
        isLength(definition.grooveDepth, { (millimeter) : [0.5, 3, 10] } as LengthBoundSpec);

        annotation { "Name" : "Inner Groove Height", "Description" : "Vertical clearance height of the laptop seating channel" }
        isLength(definition.grooveHeight, { (millimeter) : [1, 8, 25] } as LengthBoundSpec);

        annotation { "Name" : "Solid Skin Thickness", "Description" : "Wall thickness for the solid outer protective boundary" }
        isLength(definition.skinThickness, { (millimeter) : [0.5, 1.5, 5] } as LengthBoundSpec);

        annotation { "Name" : "Lattice Cell Size", "Description" : "Bounding cube length for individual unit cells" }
        isLength(definition.cellSize, { (millimeter) : [5, 10, 25] } as LengthBoundSpec);

        annotation { "Name" : "Lattice Strut Radius", "Description" : "Cross-sectional cylinder radius for internal lattice struts" }
        isLength(definition.strutRadius, { (millimeter) : [0.3, 0.8, 3] } as LengthBoundSpec);
    }
    {
        println("=== STARTING QUARTER-GUARD GENERATION ===");
        println("Selected Lattice Topology: " ~ definition.latticeType);

        // Outer quarter-cylinder shell creation
        var skMain = newSketchOnPlane(context, id + "skMain", {
            "sketchPlane" : plane(vector(0, 0, 0) * meter, vector(0, 0, 1))
        });

        var p1_m = vector(definition.innerRadius, 0 * meter);
        var p2_m = vector(definition.outerRadius, 0 * meter);
        var p3_m = vector(0 * meter, definition.outerRadius);
        var p4_m = vector(0 * meter, definition.innerRadius);
        var midOut_m = vector(definition.outerRadius * cos(45 * degree), definition.outerRadius * sin(45 * degree));
        var midIn_m = vector(definition.innerRadius * cos(45 * degree), definition.innerRadius * sin(45 * degree));

        skLineSegment(skMain, "L1_m", { "start" : p1_m, "end" : p2_m });
        skArc(skMain, "AOut_m", { "start" : p2_m, "mid" : midOut_m, "end" : p3_m });
        skLineSegment(skMain, "L2_m", { "start" : p3_m, "end" : p4_m });
        skArc(skMain, "AIn_m", { "start" : p4_m, "mid" : midIn_m, "end" : p1_m });
        skSolve(skMain);

        opExtrude(context, id + "extMain", {
            "entities" : qSketchRegion(id + "skMain"),
            "direction" : vector(0, 0, 1),
            "endBound" : BoundingType.BLIND,
            "endDepth" : definition.height
        });

        // Seating groove cutout creation
        var zGroove = (definition.height - definition.grooveHeight) / 2;
        var skGroove = newSketchOnPlane(context, id + "skGroove", {
            "sketchPlane" : plane(vector(0, 0, zGroove), vector(0, 0, 1))
        });

        var rGrooveOut = definition.innerRadius + definition.grooveDepth;
        var p2_g = vector(rGrooveOut, 0 * meter);
        var p3_g = vector(0 * meter, rGrooveOut);
        var midOut_g = vector(rGrooveOut * cos(45 * degree), rGrooveOut * sin(45 * degree));

        skLineSegment(skGroove, "L1_g", { "start" : p1_m, "end" : p2_g });
        skArc(skGroove, "AOut_g", { "start" : p2_g, "mid" : midOut_g, "end" : p3_g });
        skLineSegment(skGroove, "L2_g", { "start" : p3_g, "end" : p4_m });
        skArc(skGroove, "AIn_g", { "start" : p4_m, "mid" : midIn_m, "end" : p1_m });
        skSolve(skGroove);

        opExtrude(context, id + "extGroove", {
            "entities" : qSketchRegion(id + "skGroove"),
            "direction" : vector(0, 0, 1),
            "endBound" : BoundingType.BLIND,
            "endDepth" : definition.grooveHeight
        });

        opBoolean(context, id + "cutGroove", {
            "tools" : qCreatedBy(id + "extGroove", EntityType.BODY),
            "targets" : qCreatedBy(id + "extMain", EntityType.BODY),
            "operationType" : BooleanOperationType.SUBTRACTION
        });

        // Cavity definition body for shell hollowing and lattice clipping
        var rCavityIn = definition.innerRadius + definition.grooveDepth + definition.skinThickness;
        var rCavityOut = definition.outerRadius - definition.skinThickness;
        var zCavity = definition.skinThickness;

        var skCavity = newSketchOnPlane(context, id + "skCavity", {
            "sketchPlane" : plane(vector(0, 0, zCavity), vector(0, 0, 1))
        });

        var p1_c = vector(rCavityIn, 0 * meter);
        var p2_c = vector(rCavityOut, 0 * meter);
        var p3_c = vector(0 * meter, rCavityOut);
        var p4_c = vector(0 * meter, rCavityIn);
        var midOut_c = vector(rCavityOut * cos(45 * degree), rCavityOut * sin(45 * degree));
        var midIn_c = vector(rCavityIn * cos(45 * degree), rCavityIn * sin(45 * degree));

        skLineSegment(skCavity, "L1_c", { "start" : p1_c, "end" : p2_c });
        skArc(skCavity, "AOut_c", { "start" : p2_c, "mid" : midOut_c, "end" : p3_c });
        skLineSegment(skCavity, "L2_c", { "start" : p3_c, "end" : p4_c });
        skArc(skCavity, "AIn_c", { "start" : p4_c, "mid" : midIn_c, "end" : p1_c });
        skSolve(skCavity);

        opExtrude(context, id + "extCavity", {
            "entities" : qSketchRegion(id + "skCavity"),
            "direction" : vector(0, 0, 1),
            "endBound" : BoundingType.BLIND,
            "endDepth" : definition.height - (2 * definition.skinThickness)
        });

        var cavityBody = qCreatedBy(id + "extCavity", EntityType.BODY);

        opBoolean(context, id + "hollowShell", {
            "tools" : cavityBody,
            "targets" : qCreatedBy(id + "extMain", EntityType.BODY),
            "operationType" : BooleanOperationType.SUBTRACTION,
            "keepTools" : true
        });

        // Unit cell spatial iteration loop
        var s = definition.cellSize;
        var r = definition.strutRadius;
        var zMax = definition.height - definition.skinThickness;
        var strutBodies = [];
        var strutCount = 0;

        var xSteps = ceil(rCavityOut / s);
        var ySteps = ceil(rCavityOut / s);
        var zSteps = ceil((zMax - zCavity) / s);

        for (var ix = 0; ix <= xSteps; ix += 1)
        {
            for (var iy = 0; iy <= ySteps; iy += 1)
            {
                for (var iz = 0; iz <= zSteps; iz += 1)
                {
                    var cellOrigin = vector(ix * s, iy * s, zCavity + iz * s);
                    var cellRadius = sqrt(cellOrigin[0] * cellOrigin[0] + cellOrigin[1] * cellOrigin[1]);

                    if (cellRadius + (1.5 * s) >= rCavityIn && cellRadius - (1.5 * s) <= rCavityOut)
                    {
                        var cCenter = cellOrigin + vector(0.5, 0.5, 0.5) * s;

                        if (definition.latticeType == LatticeType.BCC)
                        {
                            // Body-Centered Cubic (BCC) Topology
                            var corners = [
                                cellOrigin + vector(0, 0, 0) * s,
                                cellOrigin + vector(1, 0, 0) * s,
                                cellOrigin + vector(1, 1, 0) * s,
                                cellOrigin + vector(0, 1, 0) * s,
                                cellOrigin + vector(0, 0, 1) * s,
                                cellOrigin + vector(1, 0, 1) * s,
                                cellOrigin + vector(1, 1, 1) * s,
                                cellOrigin + vector(0, 1, 1) * s
                            ];

                            for (var c = 0; c < 8; c += 1)
                            {
                                var strutId = id + ("strut" ~ strutCount);
                                fCylinder(context, strutId, {
                                    "bottomCenter" : cCenter,
                                    "topCenter" : corners[c],
                                    "radius" : r
                                });
                                strutBodies = append(strutBodies, qCreatedBy(strutId, EntityType.BODY));
                                strutCount += 1;
                            }
                        }
                        else if (definition.latticeType == LatticeType.DOUBLE_OCTAGON)
                        {
                            // Double Octagon Structural Topology
                            var offset = 0.25;
                            var botRing = [
                                cellOrigin + vector(offset, 0, 0) * s,
                                cellOrigin + vector(1 - offset, 0, 0) * s,
                                cellOrigin + vector(1, offset, 0) * s,
                                cellOrigin + vector(1, 1 - offset, 0) * s,
                                cellOrigin + vector(1 - offset, 1, 0) * s,
                                cellOrigin + vector(offset, 1, 0) * s,
                                cellOrigin + vector(0, 1 - offset, 0) * s,
                                cellOrigin + vector(0, offset, 0) * s
                            ];

                            var topRing = [];
                            for (var k = 0; k < 8; k += 1)
                            {
                                topRing = append(topRing, botRing[k] + vector(0, 0, 1) * s);
                            }

                            // Generate horizontal perimeter ring struts, vertical ties, and interior double-octagonal cross braces
                            for (var k = 0; k < 8; k += 1)
                            {
                                var nextK = (k + 1) % 8;

                                // Bottom octagonal ring segment
                                var sIdBot = id + ("strut" ~ strutCount);
                                fCylinder(context, sIdBot, {
                                    "bottomCenter" : botRing[k],
                                    "topCenter" : botRing[nextK],
                                    "radius" : r
                                });
                                strutBodies = append(strutBodies, qCreatedBy(sIdBot, EntityType.BODY));
                                strutCount += 1;

                                // Top octagonal ring segment
                                var sIdTop = id + ("strut" ~ strutCount);
                                fCylinder(context, sIdTop, {
                                    "bottomCenter" : topRing[k],
                                    "topCenter" : topRing[nextK],
                                    "radius" : r
                                });
                                strutBodies = append(strutBodies, qCreatedBy(sIdTop, EntityType.BODY));
                                strutCount += 1;

                                // Vertical riser strut
                                var sIdVert = id + ("strut" ~ strutCount);
                                fCylinder(context, sIdVert, {
                                    "bottomCenter" : botRing[k],
                                    "topCenter" : topRing[k],
                                    "radius" : r
                                });
                                strutBodies = append(strutBodies, qCreatedBy(sIdVert, EntityType.BODY));
                                strutCount += 1;
                                
                                // Bottom diagonal cross brace to center node
                                var sIdDiagBot = id + ("strut" ~ strutCount);
                                fCylinder(context, sIdDiagBot, {
                                    "bottomCenter" : cCenter,
                                    "topCenter" : botRing[k],
                                    "radius" : r
                                });
                                strutBodies = append(strutBodies, qCreatedBy(sIdDiagBot, EntityType.BODY));
                                strutCount += 1;
                                
                                // Top diagonal cross brace to center node
                                var sIdDiagTop = id + ("strut" ~ strutCount);
                                fCylinder(context, sIdDiagTop, {
                                    "bottomCenter" : cCenter,
                                    "topCenter" : topRing[k],
                                    "radius" : r
                                });
                                strutBodies = append(strutBodies, qCreatedBy(sIdDiagTop, EntityType.BODY));
                                strutCount += 1;
                            }
                        }
                    }
                }
            }
        }

        // Lattice trimming and assembly execution
        if (size(strutBodies) > 0)
        {
            opBoolean(context, id + "trimLattice", {
                "tools" : qUnion(strutBodies),
                "targets" : cavityBody,
                "operationType" : BooleanOperationType.SUBTRACT_COMPLEMENT
            });

            opBoolean(context, id + "finalMerge", {
                "tools" : qUnion([cavityBody, qCreatedBy(id + "extMain", EntityType.BODY)]),
                "operationType" : BooleanOperationType.UNION
            });
        }

        println("=== GENERATION SUCCESSFUL ===");
    }
);
