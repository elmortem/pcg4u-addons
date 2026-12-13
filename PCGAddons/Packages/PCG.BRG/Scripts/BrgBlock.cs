using System;
using BRG;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.BRG
{
	internal sealed class BrgBlock
	{
		public const int Capacity = 65000;
		public const int RowsPerJob = 128;

		public readonly BrgPrototype Prototype;
		public readonly BrgItem[] Items;
		public readonly int Offset;
		public readonly Bounds[] JobBounds;

		public BrgBlock(BrgPrototype prototype, int offset, int count)
		{
			Prototype = prototype;
			Offset = offset;
			Items = new BrgItem[count];
			JobBounds = new Bounds[(count + RowsPerJob - 1) / RowsPerJob];
		}

		public Bounds GetBounds()
		{
			var result = JobBounds[0];
			for (int i = 1; i < JobBounds.Length; i++)
			{
				result.Encapsulate(JobBounds[i]);
			}
			return result;
		}

		public void Fill(int job, float4x4 host, PcgPointCloud points, int prototypeIndex)
		{
			int start = job * RowsPerJob;
			int end = math.min(start + RowsPerJob, Items.Length);
			float3 min = new(float.PositiveInfinity);
			float3 max = new(float.NegativeInfinity);
			for (int i = start; i < end; i++)
			{
				int row = Offset + i;
				var point = points[row];
				var local = float4x4.TRS(point.Position, point.Rotation, points.GetScale3(row));
				var world = math.mul(host, math.mul(local, Prototype.LocalMatrix));
				Items[i] = ToItem(world, prototypeIndex, row);
				var center = math.transform(world, Prototype.Center);
				var extents = math.abs(world.c0.xyz) * Prototype.Extents.x
					+ math.abs(world.c1.xyz) * Prototype.Extents.y + math.abs(world.c2.xyz) * Prototype.Extents.z;
				min = math.min(min, center - extents);
				max = math.max(max, center + extents);
			}
			JobBounds[job] = new Bounds((min + max) * 0.5f, max - min);
		}

		private BrgItem ToItem(float4x4 world, int prototypeIndex, int row)
		{
			float3 x = world.c0.xyz;
			float3 y = world.c1.xyz;
			float3 z = world.c2.xyz;
			float3 scale = new(math.length(x), math.length(y), math.length(z));
			if (!math.all(math.isfinite(scale)) || !math.all(math.isfinite(world.c3.xyz)) || math.any(scale <= 1e-8f))
			{
				throw Invalid("non-finite or singular transform");
			}
			x /= scale.x;
			y /= scale.y;
			z /= scale.z;
			if (math.dot(math.cross(x, y), z) < 0)
			{
				x = -x;
				scale.x = -scale.x;
			}
			if (math.cmax(math.abs(new float3(math.dot(x, y), math.dot(x, z), math.dot(y, z)))) > 1e-5f)
			{
				throw Invalid("shear cannot be stored as a BRG position, rotation and scale");
			}

			float cosX = math.length(new float2(x.y, y.y));
			float angleZ = cosX > 1e-6f ? math.atan2(x.y, y.y) : 0;
			math.sincos(angleZ, out float sinZ, out float cosZ);
			float3 right = x * cosZ - y * sinZ;
			float3 angles = new(math.atan2(-z.y, cosX), math.atan2(-right.z, right.x), angleZ);
			return new BrgItem
			{
				Position = world.c3.xyz,
				Rotation = math.degrees(angles),
				Scale = scale,
				Color = Color.white
			};

			InvalidOperationException Invalid(string reason)
			{
				return new InvalidOperationException($"BRG prototype {prototypeIndex} '{Prototype.Name}', row {row}. {reason}.");
			}
		}
	}
}
