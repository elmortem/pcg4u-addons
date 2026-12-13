# Compare Point Keys

Use **Collections → Compare Point Keys** to check a new set of anchors against a reference. Connect all original clouds to **Reference** and all new clouds to **Candidate**. Use the same coordinate system for both inputs.

1. Set **Keys** to `stableIdHigh,stableId` or a comma-separated list of Int, String and Bool selectors. The types must match on both sides.
2. Set **Identity Selectors** to `scope,role,slot` if these fields identify the object. The same key with a different identity gives **Collision**.
3. Set **Position Tolerance** to 0.01 m and **Angle Tolerance** to 1 degree. Add `$density,scale3` to **Compare Selectors** if the cloud has both fields. **Scalar Tolerance** applies to each float component.
4. Read **Report** in the Data Inspector. Each row gives the key, side, element and row indices, reason, position and angle errors and first changed selector. An index of −1 means the side is absent. Rows are in key order.
5. Use **Matched**, **Added** and **Changed** to inspect candidate points. **Removed** contains reference points. **Conflicts** contains all rows with a duplicate key or a collision. Read `@Data.comparisonSide` to identify each source.

**Valid** is true for two empty collections. Clear **Reject Added**, **Reject Removed** or **Reject Changed** to permit selected differences. Duplicate keys and collisions always fail. Set **Preview Reason** to `Changed`, `Removed`, `Added`, `Collision` or `Duplicate` to filter the markers. Leave it empty for all differences.
