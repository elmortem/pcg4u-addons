using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Attributes;
using PCG.Collections;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Octree
{
	internal sealed class SweptSphereReader
	{
		private readonly float4x4 _matrix;
		private readonly string _radius;
		private readonly string _end;
		private readonly string _priority;
		private readonly string[] _ties;

		public SweptSphereReader(float4x4 matrix, string radius, string end, string priority, string ties)
		{
			_matrix = matrix;
			_radius = radius.Trim();
			_end = end.Trim();
			_priority = priority.Trim();
			_ties = string.IsNullOrWhiteSpace(ties) ? Array.Empty<string>() : Array.ConvertAll(ties.Split(','), x => x.Trim());
			if (_radius.Length == 0 || Array.Exists(_ties, string.IsNullOrEmpty))
			{
				throw new ArgumentException("RadiusSelector and each listed tie selector must have a name.");
			}
		}

		public List<SweptSphere> Read(IReadOnlyList<PcgElement> source, bool obstacle, CancellationToken ct)
		{
			var result = new List<SweptSphere>();
			var stringKeys = new bool?[_ties.Length];
			for (int index = 0; index < source.Count; index++)
			{
				ct.ThrowIfCancellationRequested();
				var element = source[index];
				var cloud = (PcgPointCloud)element.Data;
				if (cloud.Count == 0)
				{
					continue;
				}

				string label = $"{(obstacle ? "Fixed" : "Points")}[{index}]";
				PcgAttributeAccessor Resolve(string selector)
				{
					var accessor = PcgPointAccessor.Resolve(cloud, element, selector);
					if (!accessor.Exists)
					{
						throw new ArgumentException($"{label} has no '{selector}' selector.");
					}
					return accessor;
				}

				var radius = Resolve(_radius);
				var end = _end.Length > 0 ? Resolve(_end) : default;
				var priority = !obstacle && _priority.Length > 0 ? Resolve(_priority) : default;
				if (radius.ValueType != PcgAttributeType.Float || end.Exists && end.ValueType != PcgAttributeType.Float3 ||
					priority.Exists && (!priority.IsScalar || priority.ValueType == PcgAttributeType.Bool))
				{
					throw new ArgumentException($"{label} requires a Float radius, a Float3 end and a numeric priority.");
				}

				var keys = obstacle ? Array.Empty<PcgAttributeAccessor>() : Array.ConvertAll(_ties, Resolve);
				for (int k = 0; k < keys.Length; k++)
				{
					bool text = keys[k].ValueType == PcgAttributeType.String;
					stringKeys[k] ??= text;
					if (text != stringKeys[k] || !text && !keys[k].IsScalar)
					{
						throw new ArgumentException($"{label} requires a consistent scalar or string type for '{_ties[k]}'.");
					}
				}

				for (int row = 0; row < cloud.Count; row++)
				{
					ct.ThrowIfCancellationRequested();
					float3 position = cloud[row].Position;
					var sphere = new SweptSphere
					{
						Element = index,
						Row = row,
						Fixed = obstacle,
						Start = math.transform(_matrix, position),
						End = math.transform(_matrix, end.Exists ? PcgPointAccessor.ReadFloat3(end, cloud, row) : position),
						Radius = PcgPointAccessor.ReadFloat(radius, cloud, row),
						Priority = priority.Exists ? Number(priority, cloud, row) : 0,
						Keys = keys.Length == 0 ? Array.Empty<IComparable>() : new IComparable[keys.Length]
					};
					if (sphere.Radius <= 0 || !math.isfinite(sphere.Radius) || !math.isfinite(sphere.Priority) ||
						!math.all(math.isfinite(sphere.Start)) || !math.all(math.isfinite(sphere.End)))
					{
						throw new ArgumentException($"{label} row {row} requires a positive radius and finite values.");
					}

					for (int k = 0; k < keys.Length; k++)
					{
						if (keys[k].ValueType == PcgAttributeType.String)
						{
							sphere.Keys[k] = PcgPointAccessor.ReadString(keys[k], cloud, row) ?? "";
						}
						else
						{
							double number = Number(keys[k], cloud, row);
							if (!math.isfinite(number))
							{
								throw new ArgumentException($"{label} row {row} has a non-finite key '{_ties[k]}'.");
							}
							sphere.Keys[k] = number;
						}
					}

					result.Add(sphere);
				}
			}
			return result;
		}

		private static double Number(PcgAttributeAccessor accessor, PcgPointCloud cloud, int row)
		{
			if (accessor.ValueType == PcgAttributeType.Int)
			{
				return (int)accessor.Column.GetBoxed(accessor.Kind == PcgAccessorKind.DataColumn ? 0 : row);
			}
			return PcgPointAccessor.ReadFloat(accessor, cloud, row);
		}
	}
}
