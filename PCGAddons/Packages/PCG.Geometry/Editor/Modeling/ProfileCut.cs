using System;
using System.Collections.Generic;
using Clipper2ZLib;
using PCG.Sweep;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class ProfileCut
	{
		public static (GeometryMesh Kept, GeometryMesh Removed) Apply(SweepProfile source,
			SweepProfile[] cutters, float depth, GeometryWork work)
		{
			if (source == null || source.Points.Length == 0)
			{
				return (new GeometryMesh(), new GeometryMesh());
			}
			if (!math.isfinite(depth) || depth < 0f)
			{
				throw new ArgumentException("Use zero depth for a sheet or positive depth for a solid.");
			}

			int remaining = GeometryWork.MaxProfilePoints;
			var subject = new Paths64 { Read(source, ref remaining, work) };
			var clip = new Paths64();
			foreach (var profile in cutters)
			{
				work.Step();
				if (profile != null && profile.Points.Length > 0)
				{
					clip.Add(Read(profile, ref remaining, work));
				}
			}

			var cutter = new Clipper64 { PreserveCollinear = false };
			cutter.AddSubject(subject);
			cutter.AddClip(clip);
			var kept = Part(ClipType.Difference);
			var removed = Part(ClipType.Intersection);
			if (kept.Count == 0 && removed.Count == 0)
			{
				throw new ArgumentException("The profile collapsed during the cut. Increase the boundary clearance.");
			}
			return (kept, removed);

			GeometryMesh Part(ClipType operation)
			{
				work.Checkpoint();
				var paths = new Paths64();
				if (!cutter.Execute(operation, FillRule.NonZero, paths))
				{
					throw new ArgumentException("The profile cut failed. Check the outlines and boundary clearance.");
				}
				return Extrude(paths, depth, work);
			}
		}

		private static Path64 Read(SweepProfile profile, ref int remaining, GeometryWork work)
		{
			if (!profile.Closed)
			{
				throw new ArgumentException("The profile and each cutter must be closed.");
			}
			var points = SectionMath.Read(profile, work);
			remaining -= points.Length;
			if (remaining < 0)
			{
				throw new ArgumentException("Use at most 4096 points across the profile and all cutters.");
			}
			var ring = new Path64(points.Length);
			var seen = new HashSet<Point64>();
			foreach (var p in points)
			{
				work.Step();
				var sample = PlanarRegion.Snap(p);
				if (!seen.Add(sample))
				{
					throw new ArgumentException("Profile vertices coincide at the cut precision of 0.00001 units.");
				}
				ring.Add(sample);
			}
			if (Clipper.Area(ring) <= 0)
			{
				throw new ArgumentException("The profile collapses at the cut precision of 0.00001 units.");
			}
			return ring;
		}

		private static GeometryMesh Extrude(Paths64 paths, float depth, GeometryWork work)
		{
			work.Checkpoint();
			if (paths.Count == 0)
			{
				return new GeometryMesh();
			}
			float z = depth * 0.5f;
			var draft = new GeometryDraft(work);
			work.Checkpoint();
			var caps = PlanarRegion.Triangulate(paths, work);
			work.Checkpoint();
			if (depth > 0)
			{
				long edges = 0;
				foreach (var path in paths)
				{
					edges += path.Count;
					GeometryWork.CheckSize(edges * 4 + caps.Count * 6L, edges * 2 + caps.Count * 2L);
					var ring = new Vector2[path.Count];
					for (int i = 0; i < path.Count; i++)
					{
						work.Step();
						ring[i] = PlanarRegion.Point(path[i]);
					}
					var role = Clipper.IsPositive(path) ? GeometrySurface.Side : GeometrySurface.Interior;
					draft.Band(ring, -z, ring, z, true, role);
				}
			}
			foreach (var triangle in caps)
			{
				var a = PlanarRegion.Point(triangle[0]);
				var b = PlanarRegion.Point(triangle[1]);
				var c = PlanarRegion.Point(triangle[2]);
				bool reverse = SectionMath.Cross(a, b, c) < 0;
				draft.CapTriangle(a, b, c, z, reverse);
				if (depth > 0)
				{
					draft.CapTriangle(a, b, c, -z, !reverse);
				}
			}
			return draft.Finish();
		}
	}
}
