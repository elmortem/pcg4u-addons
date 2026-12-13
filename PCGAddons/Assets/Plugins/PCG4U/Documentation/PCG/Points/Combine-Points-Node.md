# Merge

Use **Merge** when the next operation must see all input points as one cloud. For example, connect two point generators to **Points**, then connect **Results** to **Prune Points**. Points from the two generators can now compete for the same space.

**Points** accepts several point clouds. The node appends their rows in connection and element order. It keeps the order of the points in each cloud.

**Results** contains one cloud. The output combines the tags of all input elements and takes the data attributes of the first element. If a cloud has no values for a point attribute, its rows use the default value for the column. A connected input with no elements produces no output. A disconnected input uses its default empty cloud.

