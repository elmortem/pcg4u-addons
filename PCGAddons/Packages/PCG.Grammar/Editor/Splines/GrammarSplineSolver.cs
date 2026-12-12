using System.Threading;
using PCG.Attributes;
using PCG.Splines;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	public static class GrammarSplineSolver
	{
		public static GrammarSplineLayout Fit(SplineSnapshot snapshot, PcgAttributeSet attributes, int sourceRow, int sourceIndex,
			GrammarProgram program, GrammarLayoutSettings settings, GrammarAxis axis, int seed,
			float tolerance, float cornerAngle, CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			var result = new GrammarSplineLayout();
			if (!math.isfinite(tolerance) || tolerance <= 0 || !math.isfinite(cornerAngle) || cornerAngle < 0 || cornerAngle > 180)
			{
				result.Incomplete = true;
				result.Error = "placement tolerance must be positive and the corner angle must be in [0, 180]";
				return result;
			}
			if (snapshot.Length <= 0f || !math.isfinite(snapshot.Length))
			{
				result.Incomplete = true;
				result.Error = "spline length must be positive and finite";
				return result;
			}

			var path = new GrammarArc(snapshot, cornerAngle, ct);
			for (int section = 0; section + 1 < path.Breaks.Count; section++)
			{
				ct.ThrowIfCancellationRequested();
				float start = path.Breaks[section];
				float end = path.Breaks[section + 1];
				int sectionSeed = (int)math.hash(new uint2((uint)seed, (uint)section));
				var best = FitSection(path, start, end, program, settings, sectionSeed, tolerance, ct, out var distances);
				if (best == null || best.Error != null)
				{
					result.Incomplete = true;
					result.Error ??= best?.Error;
					continue;
				}

				float gap = distances[0] - start + end - distances[distances.Length - 1];
				result.Incomplete |= gap > tolerance;
				result.Overstretched |= best.Overstretched;
				for (int i = 0; i < best.Placements.Count; i++)
				{
					ct.ThrowIfCancellationRequested();
					var placement = best.Placements[i];
					var part = program[placement.Symbol];
					float s = (distances[i] + distances[i + 1]) * 0.5f;
					var a = path.Position(distances[i]);
					var b = path.Position(distances[i + 1]);
					var scale = new float3(1f);
					scale[(int)axis] = placement.Stretch;
					var point = GrammarSplineFrame.Point((a + b) * 0.5f, b - a, path.Up(s), axis);
					point.Position -= math.mul(point.Rotation, part.Center * scale);
					int row = result.Points.Count;
					result.Points.Points.Add(point);
					var data = result.Points.Attributes;
					data.AppendRow(attributes, sourceRow);
					GrammarPlacementAttributes.Write(data, row, i, best.Placements.Count, placement, part, scale);
					data.Set(SplineAttributes.SplineIndex, row, sourceIndex);
					data.Set(SplineAttributes.SplineDistance, row, s);
					data.Set(SplineAttributes.SplineT, row, s / path.Length);
					data.Set("segmentIndex", row, section);
				}
			}
			return result;
		}

		private static GrammarLayout FitSection(GrammarArc path, float start, float end, GrammarProgram program,
			GrammarLayoutSettings settings, int seed, float tolerance, CancellationToken ct, out float[] distances)
		{
			float high = end - start;
			float low = 0;
			float candidate = high;
			GrammarLayout best = null;
			distances = null;

			for (int attempt = 0; attempt < 25; attempt++)
			{
				var layout = program.Fit(candidate, seed, settings, ct);
				if (layout.Error != null)
				{
					return layout;
				}
				if (layout.Placements.Count == 0)
				{
					if (attempt == 0)
					{
						return null;
					}
					low = candidate;
				}
				else
				{
					var stations = new float[layout.Placements.Count + 1];
					stations[0] = start;
					bool fits = true;
					for (int i = 0; i < layout.Placements.Count; i++)
					{
						if (!path.Next(stations[i], end, layout.Placements[i].Length, tolerance, out stations[i + 1]))
						{
							fits = false;
							break;
						}
					}
					if (fits)
					{
						low = candidate;
						best = layout;
						distances = stations;
						if (attempt == 0 || end - stations[stations.Length - 1] <= tolerance)
						{
							break;
						}
					}
					else
					{
						high = candidate;
					}
				}
				candidate = (low + high) * 0.5f;
				if (candidate == low || candidate == high || high - low < tolerance * 0.1f)
				{
					break;
				}
			}

			if (best != null && settings.Alignment != GrammarAlignment.Start)
			{
				Align(path, start, end, best, settings.Alignment, tolerance, distances);
			}
			return best;
		}

		private static void Align(GrammarArc path, float start, float end, GrammarLayout layout,
			GrammarAlignment alignment, float tolerance, float[] distances)
		{
			float lo = start;
			float hi = end;
			var trial = new float[distances.Length];
			for (int iteration = 0; iteration < 24 && hi - lo > tolerance; iteration++)
			{
				float first = (lo + hi) * 0.5f;
				trial[0] = first;
				bool fits = true;
				for (int i = 0; i < layout.Placements.Count; i++)
				{
					if (!path.Next(trial[i], end, layout.Placements[i].Length, tolerance, out trial[i + 1]))
					{
						fits = false;
						break;
					}
				}
				if (!fits || alignment == GrammarAlignment.Center && first - start > end - trial[trial.Length - 1])
				{
					hi = first;
				}
				else
				{
					lo = first;
					trial.CopyTo(distances, 0);
				}
			}
		}
	}
}
