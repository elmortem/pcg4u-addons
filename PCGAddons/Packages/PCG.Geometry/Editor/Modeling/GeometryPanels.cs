using System;
using System.Collections.Generic;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryPanels
	{
		public static GeometryMesh Build(GeometryMesh source, int seed, float targetArea, int maxDepth, float gap,
			float height, float variation, float taper, PcgPointCloud centers, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			if (!math.isfinite(targetArea) || targetArea <= 0f || maxDepth < 0 || maxDepth > 20
				|| !math.isfinite(gap) || gap < 0 || !math.isfinite(height) || height <= 0
				|| !math.isfinite(variation) || variation < 0 || variation >= 1
				|| !math.isfinite(taper) || taper < 0 || taper >= 1)
			{
				throw new ArgumentException("Use positive area and height, depth 0 to 20, gap at least zero, and variation and taper in [0, 1).");
			}

			var draft = new GeometryDraft(work);
			var ends = new List<int>();
			PanelFaces.Visit(source, work, Patch);
			var result = draft.Finish();
			var ids = result.Attributes.EnsureColumn<int>("panelId").Values;
			var parents = result.Attributes.EnsureColumn<int>("sourceFace").Values;
			int start = 0;
			for (int panel = 0; panel < ends.Count; panel++)
			{
				int sourceFace = centers.Attributes.GetColumn<int>("sourceFace").Values[panel];
				for (int face = start; face < ends[panel]; face++)
				{
					work.Step();
					ids[face] = panel;
					parents[face] = sourceFace;
				}
				start = ends[panel];
			}
			return result;

			void Patch(int face, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal, List<Vector2> polygon)
			{
				uint localSeed = math.hash(new uint2((uint)seed, (uint)face));
				Split(polygon, localSeed, 0);

				void Split(List<Vector2> points, uint key, int depth)
				{
					work.Step();
					float area = PanelCut.Area(points);
					if (depth < maxDepth && area >= targetArea * (0.6f + key % 100 / 70f))
					{
						var pair = PanelCut.Divide(points, key);
						if (PanelCut.Area(pair.First) >= targetArea * 0.18f && PanelCut.Area(pair.Second) >= targetArea * 0.18f)
						{
							Split(pair.First, math.hash(new uint2(key, 0)), depth + 1);
							Split(pair.Second, math.hash(new uint2(key, 1)), depth + 1);
							return;
						}
					}
					var cell = PanelCut.Inset(points, gap * 0.5f, work);
					float cellArea = PanelCut.Area(cell);
					if (cell.Count < 3 || cellArea < 1e-8f)
					{
						return;
					}
					float lift = height * (1f + variation * ((key & 65535) / 32767.5f - 1f));
					var center = PanelCut.Centroid(cell);
					draft.Plate(cell, center, origin, right, up, normal * lift, taper);
					int id = ends.Count;
					ends.Add(draft.FaceCount);
					centers.Add(new PointData
					{
						Position = origin + right * center.x + up * center.y + normal * lift,
						Normal = normal,
						Scale = 1f,
						Density = 1f
					});
					centers.Attributes.Set("panelId", id, id);
					centers.Attributes.Set("panelArea", id, cellArea * (1f - taper) * (1f - taper));
					centers.Attributes.Set("sourceFace", id, face);
				}
			}
		}
	}
}
