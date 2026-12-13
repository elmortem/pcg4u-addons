# Spline Width

Write the full width in metres to the `pcg.width` channel of each spline copy. The input curves keep their shape and data. Use **Preview row** to inspect the two edges and the width of one spline.

## Inputs

* **Splines** supplies the source spline sets.
* **Mode** selects the source of the width.
  * **Constant** uses **Width** for all splines. It combines the sets and keeps the minimum of 0.01 m for existing graphs.
  * **Spline Attribute** reads **Width Column** from each spline row.
  * **Table** matches each spline **Selector** with one **Key** in **Table**. It reads **Width Column** from that table row.
* **Selector** and **Key** must have the same type. Keys must be unique. Use **Data Table** to read an asset. To pass its rows through a subgraph, select **Collections / Table** on the output.
* **Width Column** must contain positive, finite Float or Int values.
* **Missing** controls a missing key. **Error** stops the operation. **Use Width** sets the fallback width from **Width**.

## Outputs

* **Results** contains the spline copies in input order.
* **Unmatched** contains a second copy of each spline that uses the fallback width.

## Example

Set **Mode** to **Table**, **Selector** and **Key** to `roadClass`, and **Width Column** to `width`. Add the pairs (1, 24), (2, 12), and (3, 4) to the table. Change the width of row 2 to 9 m. Only class 2 changes its `splineWidth` in the points sampled from **Results**.
