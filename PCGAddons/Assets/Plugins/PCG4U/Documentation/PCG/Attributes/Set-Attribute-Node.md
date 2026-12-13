# SetAttributeNode

Writes a constant value into a point attribute.
The node reads the target with a selector. A selector that starts with `$` is a built-in point channel, for example `$density` or `$position`. A selector without the prefix is a named attribute column, for example `lotId`.
The node copies the input points to the output and then writes the value into each output point.
The Type field selects which value field the node uses. If the type and the target do not agree, the node writes no points and shows the cause in its title.

## Inputs

### Points

The input list of points to process.

### Value

The scalar value for the Float, Int and Bool types. The Int type rounds the value. The Bool type is true if the value is 0.5 or more.

### Value3

The vector value for the Float2, Float3 and Quaternion types. The Float2 type uses the X and Y components. The Quaternion type uses the three components as Euler angles in degrees.

## Variables

### Asset

The asset for the AssetRef type. The node writes the GUID and the local file identifier of the asset. Keep the field empty to write an empty reference. An object of the scene or an object in memory is not an asset: the node shows `Invalid asset` and writes no points.

### Enabled

Enables the write. If you disable the node, the output is equal to the input.

### Mode

Selects how the node combines the new value with the current value. The Float, Int, Bool, Float2, Float3 and Float4 types accept Set, Add and Multiply. The Quaternion type accepts Set and Multiply, and Multiply multiplies the current rotation by the new rotation. The String type accepts Set and Add, and Add puts the text after the current text. The AssetRef type accepts Set only. For a different pair of type and mode the node shows `Invalid mode` and writes no points.

### PreviewRange

The value range that maps the preview attribute to the color ramp.

### PreviewSelector

The attribute that gives the color of the preview points. Keep this field empty to use the default color.

### Selector

The target channel or attribute column. A selector of one component, for example `tint.w`, accepts the Float type only.

### Text

The text value for the String type.

### Type

The value type of the target attribute column: Float, Int, Bool, Float3, Float2, Float4, Quaternion, String or AssetRef.

### Value4

The vector value for the Float4 type.

## Outputs

### Results

The processed list of points with the new attribute value.
