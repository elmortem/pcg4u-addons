# Sub Graph Variants

Use **Sub Graph Variants** to calculate one recipe for each row of a table.
Each row has a permanent key. You can change the row order without changing the keys.

## Make a recipe

1. Create a sub graph.
2. Add a **Sub Graph Input**. Set its name to `amount` and its value type to `Int`.
3. Add **Plane Surface**. Set **Point Mode** to **Surface Random** and **Seed** to a positive integer.
4. Connect the input to **Count**.
5. Add a **Sub Graph Output**. Set its name to `Markers` and its value type to `Points`.
6. Connect **Plane Surface → Results** to **Markers**.

Give each output a different name. Use names that are valid file names for **Bake Assets**.

## Supply the rows

Create a data table with these columns.

| socket (String) | kind (Int) | phase (Int) | amount (Int) |
| --- | ---: | ---: | ---: |
| S01 | 0 | 0 | 15 |
| S01 | 0 | 1 | 20 |
| S02 | 1 | 0 | 12 |

1. Add **Data Table** to the outer graph. Assign the table.
2. Add **Sub Graph Variants** and assign the recipe.
3. Connect **Data Table → Results** to **Table**.
4. Set **Key** to `socket,kind,phase`.
5. Click **Compute all variants**.

The keys are `S01_0_0`, `S01_0_1` and `S02_1_0`.
You can also use one String or Int column as the key.
The final keys must be unique across all connected tables.
Blank keys and duplicate keys cause errors for the affected rows.

The node compares column names with the names of scalar inputs and variables.
The comparison is case-sensitive. Match the column type to the port type.
An explicit connection supplies the same value to all rows.
For an unconnected port, a matching column takes priority over the default value.
If a column is absent, the node uses the variable override or the recipe default.
Use a connection for shared point clouds and other collection inputs.

## Check a variant

Click **Select variant** and select `S01_0_1`. The point preview shows 20 points.
To calculate just this row before the first full calculation, enter the key in **Preview Key**.
If a connection supplies **Preview Key**, change the value at the source.

The **Diagnostics** table has one row for each requested variant.

| Column | Meaning |
| --- | --- |
| `variantKey` | The key for this row |
| `success` | The row completed without an error |
| `error` | A message for the failed row |
| `items` | Number of output elements for this row |
| `reused` | All output nodes for this row already had current results in memory |

If one variant fails, you can still inspect the other results.
The point outputs keep the source tags and element attributes.
Each element has `@Data.variantKey`. Reserve this name for the node.
The node adds the key to the element metadata. It does not add a column to each point.

## Publish

1. Select **All variants** or clear **Preview Key**.
2. Connect **Results** to **Bake Assets → Variants**.
3. Click **Check Bake**. Correct each error before you publish.
4. Click **Bake Assets**.

Use **Results** to keep the variant and output names in the asset paths.
The output order follows the table connections, rows, output node IDs and element indices.
The first element of an output has index zero.
The node gives each mask a separate index in its output. Each mask keeps its texture and spatial settings.
Use output types that **Bake Assets** supports.
The recipe calculates instance data without a scene container.
**Bake Assets** rejects partial previews and failed sets, including point outputs that pass through other nodes.

## Cache

Each key has a separate nested graph and a stable address in the value cache.
The node runs each graph through `PcgComputeSystem`.
Changes to a bound cell update the input versions for its row.
Shared input changes and recipe changes can affect more than one row.
Each consumer must treat the returned values as read-only.
An asynchronous consumer of `PcgVariantSet` must use a multi-edge input and `GetInputElements<PcgVariantSet>` to keep the output buffers while it computes.
