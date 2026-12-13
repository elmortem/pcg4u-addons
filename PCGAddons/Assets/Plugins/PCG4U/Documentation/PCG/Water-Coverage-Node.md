# Water Coverage

Use this HDRP node to find dry areas, water depth and the shore. The node uses a horizontal water level. Waves and time have no effect.

## Inputs

* **Points** contains the input clouds in the local space of the host.
* **Water Surface** sets the world height of still water. Connect an **HDRP / Water Surface** variable to share it. Supply a surface for all nonempty clouds.
* **Offset** adds a height in metres to the water level.
* **Band** sets the vertical distance from the water level to either edge of the shore.
* **Coverage** selects the area to test.
  * **Plane** covers all points.
  * **Masks** uses the highest sampled value of all **Mask** inputs. A point must be inside a mask rectangle and the value must equal or exceed **Threshold**. Use readable R8 masks.
  * **Surface Meshes** projects the active custom mesh triangles onto world XZ. Use readable meshes. HDRP 14 takes the mesh from the water surface. HDRP 17 takes the meshes from the linked renderers. Use **Masks** when a procedural surface has no accessible triangles. If the vertex heights differ, the node reports that it uses only the horizontal water level.

## Outputs

Each point goes to one output. The covered outputs have a Float column named `waterDepth`. It gives the water level with the offset minus the world Y of the point.

* **Above** contains points above the band. With a zero band, it includes points on the surface.
* **Below** contains points below the band. Their water depth is positive.
* **Shore** contains points whose absolute depth is at most **Band**. A zero band makes this output empty.
* **Outside** keeps the original point and its attributes outside the footprint.

The preview shows the footprint in cyan. The mask contour is an approximation. The depth color changes from cyan to blue below water and to red above water. Green marks the shore. Gray marks points outside the footprint.
