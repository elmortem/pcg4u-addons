using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class SectionLoft
	{
		public static GeometryMesh Build(GeometrySection[] input, bool caps, GeometryWork work)
		{
			var sections = new List<GeometrySection>();
			foreach (var section in input)
			{
				work.Step();
				if (section != null && section.Count > 0)
				{
					sections.Add(section);
				}
			}
			if (sections.Count == 0)
			{
				return new GeometryMesh();
			}
			if (sections.Count == 1)
			{
				throw new ArgumentException("A loft needs at least two sections.");
			}

			sections.Sort((a, b) => a.Station.CompareTo(b.Station));
			bool closed = sections[0].Closed;
			bool resample = false;
			for (int i = 0; i < sections.Count; i++)
			{
				work.Step();
				var section = sections[i];
				if (section.Closed != closed || !math.isfinite(section.Station)
					|| i > 0 && sections[i - 1].Station == section.Station)
				{
					throw new ArgumentException("Use distinct finite stations. All sections must be open or all must be closed.");
				}
				resample |= section.Count != sections[0].Count;
			}

			var rings = new Vector2[sections.Count][];
			for (int i = 0; i < sections.Count; i++)
			{
				rings[i] = sections[i].Points;
			}
			if (resample)
			{
				MatchEdges(rings, closed, work);
			}
			long faces = (long)(rings[0].Length - (closed ? 0 : 1)) * (rings.Length - 1);
			GeometryWork.CheckSize(faces * 4, faces * 2);
			var draft = new GeometryDraft(work);
			for (int i = 1; i < rings.Length; i++)
			{
				draft.Band(rings[i - 1], sections[i - 1].Station, rings[i], sections[i].Station,
					closed, GeometrySurface.Side);
			}
			if (closed && caps)
			{
				draft.Cap(rings[0], sections[0].Station, true);
				draft.Cap(rings[rings.Length - 1], sections[sections.Count - 1].Station, false);
			}
			return draft.Finish();
		}

		private static void MatchEdges(Vector2[][] rings, bool closed, GeometryWork work)
		{
			var knots = new SortedSet<double>();
			var arcs = new double[rings.Length][];
			for (int i = 0; i < rings.Length; i++)
			{
				var ring = rings[i];
				int count = ring.Length;
				var arc = new double[closed ? count + 1 : count];
				for (int j = 1; j < arc.Length; j++)
				{
					work.Step();
					arc[j] = arc[j - 1] + Vector2.Distance(ring[j - 1], ring[j % count]);
				}
				double total = arc[arc.Length - 1];
				for (int j = 0; j < arc.Length; j++)
				{
					arc[j] /= total;
					knots.Add(arc[j]);
				}
				arcs[i] = arc;
			}

			var positions = new List<double>();
			foreach (double knot in knots)
			{
				work.Step();
				if (knot >= 1.0 - 1e-7 || positions.Count > 0 && knot - positions[positions.Count - 1] <= 1e-7)
				{
					continue;
				}
				positions.Add(knot);
			}
			if (!closed)
			{
				positions.Add(1);
			}
			if (positions.Count > GeometryWork.MaxProfilePoints)
			{
				throw new ArgumentException("Matching the outlines exceeds the section point budget.");
			}
			long faces = (long)(positions.Count - (closed ? 0 : 1)) * (rings.Length - 1);
			GeometryWork.CheckSize(faces * 4, faces * 2);

			for (int i = 0; i < rings.Length; i++)
			{
				var ring = rings[i];
				var arc = arcs[i];
				var matched = new Vector2[positions.Count];
				int edge = 0;
				for (int j = 0; j < matched.Length; j++)
				{
					work.Step();
					double u = positions[j];
					while (edge + 2 < arc.Length && arc[edge + 1] < u)
					{
						edge++;
					}
					var a = ring[edge];
					var b = ring[(edge + 1) % ring.Length];
					if (u - arc[edge] < 1e-7)
					{
						matched[j] = a;
					}
					else if (arc[edge + 1] - u < 1e-7)
					{
						matched[j] = b;
					}
					else
					{
						float t = (float)((u - arc[edge]) / (arc[edge + 1] - arc[edge]));
						matched[j] = Vector2.LerpUnclamped(a, b, t);
					}
				}
				rings[i] = matched;
			}
		}
	}
}
