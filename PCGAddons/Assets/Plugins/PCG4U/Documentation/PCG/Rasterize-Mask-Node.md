# Rasterize Mask

Use **Masks → Rasterize Mask** to combine a point field with paint masks. The output is a temporary linear R8 texture with a world rectangle. The node does not write files during computation.

1. Connect **Points**. Set **Radius** in metres or select a Float field in **Radius Selector**. The default value is `$density`.
2. Set **Offset**, **Size** and **Resolution**. Click **Edit Bounds In Scene** to move the origin and drag the opposite corner. Edit connected values at their sources. Use **Disk Falloff** to set intensity from centre to edge.
3. Connect optional **Masks**. The node samples each mask in its own rectangle and takes the maximum. It also takes the maximum of overlapping disks at each pixel centre.
4. Select **Max**, **Add Clamp**, **Subtract** or **Multiply**. Subtract removes mask coverage from the disk field. A single input works alone. A connected empty input supplies zero.
5. Connect **Result** to **Density By Paint Mask**. The sampler converts the points to world space once. The yellow contour uses **Preview Threshold**. Cyan markers show points in the gradient.

Click **Save Snapshot** after computation to create a reusable asset or update **Snapshot**. The destination cannot be an input mask. Use the same **Offset** and **Size** when you load the snapshot in **Paint Mask**. Use Undo to restore the previous pixels.
