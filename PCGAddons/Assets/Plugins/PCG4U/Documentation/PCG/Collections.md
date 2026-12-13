# Point cloud collections

A point cloud is one element. A point is one row in that element. Each element has a set of tags and one row of element attributes. Use `@Data.` to read an element attribute. Use the attribute name without a prefix to read a point attribute.

## Route roads with one graph

1. Open **Examples/SubGraphs/RoadClasses**. Inspect the **RoadStyles** asset in the same folder.
2. Add **Sub Graph** to your graph and assign **RoadClasses**. Connect a cloud with an integer `roadClass` attribute to **Road points**.
3. Connect **Main**, **Local** and **Paths and other** to separate branches. Class 1 goes to Main. Class 2 goes to Local. All other classes go to the last branch.
4. Read `width` and `surface` from each point. Read `@Data.width` to get the width of one group. A new column in an unmatched row has its default value.
5. To add a style, add one entry to each column in **RoadStyles**. Repeat a class number and set the weights of the alternatives. Change **Seed** on **Match And Set Attributes** to get another selection.

## Organize clouds

| Node | Operation |
|---|---|
| Gather | Output clouds from **Points**, then clouds from **Append**. Keep connection order, tags and element attributes. Use **Merge** when you need a single cloud. |
| Partition by Attribute | Enter a list such as `roadClass, width, surface`. A distinct combination starts a group at its first occurrence. Keep point order in each group. Copy the keys to element attributes. **Write Index** starts `@Data.partitionIndex` at zero for each source cloud. |
| Edit Tags | Add, remove or replace one exact tag. The operation preserves the other tags. |
| Filter Elements | Route each complete cloud to **Inside** or **Outside**. Select a tag, a list of indices, an attribute name, a value or a type. Attribute filters use the element row. Use the type name, for example `Float3`, or an exact value such as `Stone`. |
| Element By Index | Select one cloud. Index 0 selects the first cloud. Index -1 selects the last cloud. An index outside the collection produces no element. |
| Element Count | Read **Count** for the number of clouds and **Rows** for the number of points. An empty cloud adds one to Count. |
| Get Element Attributes | Make a table with one row for each cloud. Missing values use the column default. |
| Set Element Attributes | Apply one table row to all clouds or use one row for each cloud in order. Keep other element attributes. |

In **Filter Elements**, use `0,2,4:6,-1` to select indices 0, 2, 4, 5, 6 and the last index. Both ends of a range are included. A cloud that matches more than one range appears once.

## Use a table

1. Select **Assets > Create > PCG > Data Table**. Add columns with unique names. Set the type before you enter values. Use the same number of rows in all columns.
2. Assign the asset to **Data Table**. Supported types are Float, Int, Bool, Float2, Float3, Float4, Quaternion, String and AssetRef. Use project assets for AssetRef.
3. Connect **Results** to **Table** on **Match And Set Attributes**. Set **Selector** to the point key and **Key** to the table key. Use the same type for both. Integer keys retain all 32 bits.
4. To control random selection, set **Weight** to a Float or Int column. Use finite nonnegative weights. Each key must have at least one positive weight. An empty Weight field gives all matching rows the same probability.

The node copies all columns except the key to each matching point. It keeps the point order and the previous values on unmatched rows. An existing attribute with a different type causes an error. The random sequence starts at the specified seed for each cloud.

## Bind a parameter

Use **Bind Parameter** to change a parameter for each cloud. For example, set **Attribute** to `@Data.width` and **Parameter** to `Min`. Add a second binding from the same attribute to `Max`. Connect the result to **Change Scale** and set **Mode** to **Set**.

Use the exact field name. Leave Attribute empty to use the same name as Parameter. The element attribute has priority. If it is absent, the node can use a column from **Table**. Supply one row or one row per cloud. If both sources are absent, the downstream node uses its usual input. Select **Clear** to remove a binding from this point in the graph. Reserve the `@Param.` prefix for bindings.

A binding affects parameters that a downstream executor reads for each element. It does not change the saved node, graph connections or settings that the executor reads once for a complete collection. For an enum, use the exact member name in a String column. A numeric conversion to Int discards the fractional part. Keep the value in range.

## Read instance attributes in an extension

Call `GetInputElements<InstanceData>` to read one element per instance. Each element has the tags of its source cloud. A point attribute has priority over an element attribute with the same name. Grass batches contain separate point rows. Use `GetInputElements<IReadOnlyList<InstanceData>>` to read the original batches.

## Keep a random choice when rows move

Add **Stable Point ID**. Set **Selectors** to a persistent key, for example `@Data.district, parcel`. Equal keys give the same ID. A positive **Position Step** adds the position cell to the key. Change **Variation** or **Seed** to reroll the choice and keep the ID. The output contains two integer halves of the ID and an integer `stableSeed`.

Enable **Use Point Seed** on Change Scale, Match And Set Attributes, Game Object Weights, Terrain Tree Detail Weights or Terrain Grass Detail Weights. Leave this option off to keep the original sequence.

## Select an input

Connect two clouds to **Branch**. Set **Condition** or connect a Boolean. Only the selected input runs for this request. Another consumer can still request the other input.

For **Switch**, connect an integer, a string or an enum to **Selector**. Set the three keys to match the values. The first exact match wins. **Fallback** receives the request if no key matches. Use **Default Key** without a connection.

Use **Tools → PCG → Data Inspector** to check a computed output. Filter, sort and export the selected page of up to 2048 rows.
