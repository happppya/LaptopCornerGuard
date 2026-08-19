FeatureScript 3044;
import(path : "onshape/std/common.fs", version : "3044.0");

/*
 * Laptop Corner Lattice Guard
 * Generates a protective quarter-cylinder corner guard for laptops featuring an inner seating
 * groove, a hollow interior shell, and an internal Body-Centered Cubic (BCC) shock lattice.
 */
annotation { "Feature Type Name" : "Laptop Corner Lattice Guard" }
export const laptopCornerGuard = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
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

        annotation { "Name" : "Lattice Cell Size", "Description" : "Bounding cube length for individual BCC unit cells" }
        isLength(definition.cellSize, { (millimeter) : [5, 10, 25] } as LengthBoundSpec);

        annotation { "Name" : "Lattice Strut Radius", "Description" : "Cross-sectional cylinder radius for internal lattice struts" }
        isLength(definition.strutRadius, { (millimeter) : [0.3, 0.8, 3] } as LengthBoundSpec);
    }
    {
        println("Started");

        // Main quarter-cylinder outer shell sketch and extrusion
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
        
        println("Quarter guard done");

        // Laptop seating groove cutout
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

        // Hollow main body while preserving cavity tool for trimming struts
        opBoolean(context, id + "hollowShell", {
            "tools" : cavityBody,
            "targets" : qCreatedBy(id + "extMain", EntityType.BODY),
            "operationType" : BooleanOperationType.SUBTRACTION,
            "keepTools" : true
        });

        // Generation of Body-Centered Cubic (BCC) lattice geometry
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
                }
            }
        }

        // Lattice trimming and final assembly
        if (size(strutBodies) > 0)
        {
            // Intersect lattice strut union with interior cavity space
            opBoolean(context, id + "trimLattice", {
                "tools" : qUnion(strutBodies),
                "targets" : cavityBody,
                "operationType" : BooleanOperationType.SUBTRACT_COMPLEMENT
            });

            // Merge trimmed lattice solid with main outer guard shell
            opBoolean(context, id + "finalMerge", {
                "tools" : qUnion([cavityBody, qCreatedBy(id + "extMain", EntityType.BODY)]),
                "operationType" : BooleanOperationType.UNION
            });
        }

        println("Finished");
    }
);
