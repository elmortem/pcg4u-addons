# Point Records Output

Store a set of spawn points or other markers in a single component. The player can read the records after you remove the graph and its temporary components.

## Make a group

1. Connect one or more clouds to **Points**.
2. Set **Group** to the name of the generated object.
3. Select the fields and coordinate space. Inspect **Rows**. This operation creates no scene objects.
4. Connect **Results** to **Result**. Click **Generate** to store one **PcgPointRecords** component for the group. Save the scene.
5. To remove the group, clear **Enabled** or empty the input. Click **Generate** again.

You can also connect **Results** to the **Instances** input of [Bake Assets](Bake-Assets-Node.md). Select **Data Only** if you want only the prefab.

## Choose the fields

An empty **Fields** list stores all point attributes and five base channels. Their names are `$position`, `$normal`, `$angle`, `$scale` and `$density`. To store a smaller set, add a field for each output column.

* **Selector** accepts a point channel, an attribute name, a vector component or a data selector such as `@Data.region`.
* **Output Name** must be unique. The name `sourceIndex` is reserved for **Rows**.
* **Type** must match the selector. You can store Float, Int, Bool, Float2, Float3, Float4, Quaternion, String or AssetRef. AssetRef stores a reference to a project asset or a sub-asset.
* **Required** stops the operation if a source field is missing. Clear this option and set **Default** to supply a typed value for a missing field.
* **Key Selectors** is optional. For example, enter `@Data.region,id` to check that each region and ID pair is unique across all inputs. The comparison uses both the type and the value of each part.

## Choose the space

**Host Local** keeps the original point channels and the host matrix. **World** applies that matrix once to positions. It transforms normals by the inverse transpose and preserves the direction of the point when it calculates the angle. Use a uniform positive host scale to export all channels. For nonuniform scale, you can export only positions and normals. Other named attributes keep their original values.

## Read the result

**Rows** combines clouds with matching output schemas into one table. Its zero-based `sourceIndex` identifies each input. Select **Preview column** to see values and bounds. The byte count estimates the size of the column data.

The **Records** list on **PcgPointRecords** has one entry for each input cloud. Read **Columns** by name and index, **Data** for the single data row and **Tags** for the sorted tags. **Space**, **HostToWorld** and **SourceIndex** describe the source. Use **SchemaVersion** and **ContentHash** to compare saved results.

The player needs the **PCG.Records** runtime assembly. In the source package, add an assembly reference to **PCG.Records** in your game assembly definition. In the DLL package, keep **PCG.Records.dll** enabled for the player. The runtime types use the **PCG.Instances** namespace. They have no graph or editor dependency.

For example, read a column named `$position` from the first cloud.

```csharp
var record = recordsComponent.Records[0];
var positions = record.Columns.Find(c => c.Name == "$position").Vectors3;
var world = record.Space == PCG.Instances.PcgRecordSpace.World
    ? positions[0]
    : record.HostToWorld.MultiplyPoint3x4(positions[0]);
```

Use **PcgRecordColumn.GetValue** to inspect one cell. For many rows, read the typed array directly. The arrays contain Unity vectors, quaternions and actual asset references.
