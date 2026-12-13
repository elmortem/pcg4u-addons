using System;
using System.Collections.Generic;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class SegmentDeformation
	{
		private readonly SegmentSource _source;
		private readonly SegmentSettings _settings;
		private readonly GeometryWork _work;
		private readonly Vector3[] _profile;
		private readonly double _nominal;
		private readonly List<Vector3> _positions = new();
		private readonly List<Vector2> _uvs = new();
		private readonly List<int> _indices = new();
		private readonly List<int> _surfaces = new();
		private readonly List<int> _splines = new();
		private readonly List<int> _tiles = new();
		private readonly List<double> _cuts = new();
		private readonly Dictionary<(int, int, int), int> _shared = new();
		private readonly Dictionary<double, (Vector3 center, Vector3 across, Vector3 vertical)> _frames = new();
		private readonly int[] _polygon = new int[6];

		private SegmentDeformation(SegmentSource source, SegmentSettings settings, GeometryWork work)
		{
			_source = source;
			_settings = settings;
			_work = work;
			var min = Vector3.positiveInfinity;
			var max = Vector3.negativeInfinity;
			_profile = new Vector3[source.Vertices.Length];
			for (int i = 0; i < _profile.Length; i++)
			{
				work.Step();
				var p = source.Vertices[i];
				if (!math.isfinite(p.sqrMagnitude) || source.Uvs != null && !math.isfinite(source.Uvs[i].sqrMagnitude))
				{
					throw new ArgumentException("The source mesh has invalid coordinates.");
				}
				var q = settings.Forward switch
				{
					MeshAxis.PositiveZ => p,
					MeshAxis.NegativeZ => new Vector3(-p.x, p.y, -p.z),
					MeshAxis.PositiveX => new Vector3(-p.z, p.y, p.x),
					MeshAxis.NegativeX => new Vector3(p.z, p.y, -p.x),
					MeshAxis.PositiveY => new Vector3(-p.x, p.z, p.y),
					MeshAxis.NegativeY => new Vector3(p.x, p.z, -p.y),
					_ => throw new ArgumentOutOfRangeException(nameof(settings.Forward))
				};
				min = Vector3.Min(min, q);
				max = Vector3.Max(max, q);
				_profile[i] = q;
			}
			float length = max.z - min.z;
			_nominal = (double)length * settings.Scale.z;
			if (!(length > 1e-6f && _nominal > 1e-6) || !math.isfinite(_nominal))
			{
				throw new ArgumentException("The tile needs a finite length along Forward. Check the source axis and Scale Z.");
			}
			float center = settings.CenterWidth ? (min.x + max.x) * .5f : 0;
			for (int i = 0; i < _profile.Length; i++)
			{
				work.Step();
				_profile[i].x -= center;
				_profile[i].z = (_profile[i].z - min.z) / length;
			}
		}

		public static GeometryMesh Build(SegmentSource source, IReadOnlyList<SplineSnapshot> paths,
			SegmentSettings settings, GeometryWork work)
		{
			work.Checkpoint();
			if (source == null || source.Vertices.Length == 0 || paths.Count == 0)
			{
				return new GeometryMesh();
			}
			settings.Validate();
			var builder = new SegmentDeformation(source, settings, work);
			for (int i = 0; i < paths.Count; i++)
			{
				work.Step();
				var path = SegmentPath.Create(paths[i], settings, work);
				if (path != null && path.Length > 1e-6)
				{
					builder.Append(path, i);
				}
			}
			return builder.Finish();
		}

		private void Append(SegmentPath path, int spline)
		{
			double ratio = path.Length / _nominal;
			if (Math.Abs(ratio - Math.Round(ratio)) < 1e-6)
			{
				ratio = Math.Round(ratio);
			}
			double total = _settings.Tiling switch
			{
				MeshTiling.Fit => Math.Max(1, Math.Floor(ratio + .5)),
				MeshTiling.Trim => Math.Max(1, Math.Ceiling(ratio)),
				MeshTiling.Whole => Math.Floor(ratio),
				MeshTiling.Stretch => 1,
				_ => throw new ArgumentOutOfRangeException(nameof(_settings.Tiling))
			};
			if (total == 0)
			{
				return;
			}
			if (total > GeometryWork.MaxVertices || path.Length / _settings.MaxStep > GeometryWork.MaxVertices)
			{
				throw new ArgumentException("Increase the tile length or Max Step to stay within the mesh budget.");
			}
			int count = (int)total;
			bool fit = _settings.Tiling == MeshTiling.Fit || _settings.Tiling == MeshTiling.Stretch;
			double pitch = fit ? path.Length / count : _nominal;
			double used = _settings.Tiling == MeshTiling.Whole ? count * pitch : path.Length;
			bool loop = path.Closed && Math.Abs(path.Length - used) < 1e-5;
			if (loop)
			{
				used = path.Length;
				var difference = _settings.At(1) - _settings.At(0);
				if (Math.Abs(difference.x) > 1e-5 || Math.Abs(difference.y) > 1e-5 || Math.Abs(Mathf.DeltaAngle(0, difference.z)) > .001f)
				{
					throw new ArgumentException("Match width, height and banking at both ends of a closed road.");
				}
			}

			for (int tile = 0; tile < count; tile++)
			{
				_work.Step();
				double start = pitch * tile;
				double end = tile + 1 == count ? used : pitch * (tile + 1);
				double fraction = fit || tile + 1 < count ? 1 : Math.Min(1, (end - start) / pitch);
				if (1 - fraction < 1e-6)
				{
					fraction = 1;
				}
				if (fraction <= 0)
				{
					continue;
				}
				_shared.Clear();
				_frames.Clear();
				MakeCuts(path, start, end, fraction);
				for (int surface = 0; surface < _source.Submeshes.Length; surface++)
				{
					var indices = _source.Submeshes[surface];
					for (int j = 0; j < indices.Length; j += 3)
					{
						_work.Step();
						int a = indices[j];
						int b = indices[j + 1];
						int c = indices[j + 2];
						double low = Math.Min(_profile[a].z, Math.Min(_profile[b].z, _profile[c].z));
						double high = Math.Max(_profile[a].z, Math.Max(_profile[b].z, _profile[c].z));
						if (low > fraction || _settings.Seams != MeshSeams.Keep && (
							high == 0 && (loop || tile != 0 || _settings.Seams == MeshSeams.RemoveAll)
							|| low == 1 && (loop || tile < count - 1 || _settings.Seams == MeshSeams.RemoveAll)))
						{
							continue;
						}
						int first = _cuts.BinarySearch(low);
						first = Math.Min(_cuts.Count - 2, first < 0 ? ~first - 1 : first);
						for (int k = first; k + 1 < _cuts.Count && (k == first || _cuts[k] < high); k++)
						{
							_work.Step();
							int size = 0;
							Clip(a, b, k, ref size);
							Clip(b, c, k, ref size);
							Clip(c, a, k, ref size);
							for (int f = 2; f < size; f++)
							{
								Face(_polygon[0], _polygon[f - 1], _polygon[f], surface, spline, tile);
							}
						}
					}
				}

				void Clip(int a, int b, int k, ref int size)
				{
					double za = _profile[a].z;
					double zb = _profile[b].z;
					double lo = _cuts[k];
					double hi = _cuts[k + 1];
					if (za >= lo && za <= hi)
					{
						_polygon[size++] = Vertex(a, a, -1, za);
					}
					if (za < lo && lo < zb)
					{
						_polygon[size++] = Vertex(a, b, k, lo);
					}
					if (za < hi && hi < zb || za > hi && hi > zb)
					{
						_polygon[size++] = Vertex(a, b, k + 1, hi);
					}
					if (za > lo && lo > zb)
					{
						_polygon[size++] = Vertex(a, b, k, lo);
					}
				}

				int Vertex(int a, int b, int cut, double z)
				{
					if (a != b && _profile[a].z > _profile[b].z)
					{
						(a, b) = (b, a);
					}
					var key = (a, b, cut);
					if (_shared.TryGetValue(key, out int index))
					{
						return index;
					}
					GeometryWork.CheckSize(_positions.Count + 1L, _surfaces.Count);
					double distance = z == fraction ? end : start + (end - start) * (z / fraction);
					if (!_frames.TryGetValue(z, out var axes))
					{
						path.Axes(distance, used, out axes.center, out axes.across, out axes.vertical);
						_frames.Add(z, axes);
					}
					float t = a == b ? 0 : (float)((z - _profile[a].z) / (_profile[b].z - _profile[a].z));
					var p = Vector3.LerpUnclamped(_profile[a], _profile[b], t);
					var vertex = axes.center + axes.across * p.x + axes.vertical * p.y;
					Vector2 uv;
					if (_source.Uvs == null)
					{
						float width = p.x * _settings.Scale.x;
						uv = _settings.UvMode is MeshUvMode.TileU or MeshUvMode.DistanceU
							? new Vector2((float)z, width)
							: new Vector2(width, (float)z);
					}
					else
					{
						uv = Vector2.LerpUnclamped(_source.Uvs[a], _source.Uvs[b], t);
					}
					switch (_settings.UvMode)
					{
						case MeshUvMode.TileU:
							uv.x += tile;
							break;
						case MeshUvMode.TileV:
							uv.y += tile;
							break;
						case MeshUvMode.DistanceU:
							uv.x = (float)distance;
							break;
						case MeshUvMode.DistanceV:
							uv.y = (float)distance;
							break;
					}
					uv = Vector2.Scale(uv, _settings.UvScale) + _settings.UvOffset;
					if (!math.isfinite(vertex.sqrMagnitude) || !math.isfinite(uv.sqrMagnitude))
					{
						throw new ArgumentException("The requested scale generates nonfinite positions or UVs.");
					}
					index = _positions.Count;
					_shared.Add(key, index);
					_positions.Add(vertex);
					_uvs.Add(uv);
					return index;
				}
			}
		}

		private void MakeCuts(SegmentPath path, double start, double end, double fraction)
		{
			_cuts.Clear();
			_cuts.Add(0);
			int idx = Array.BinarySearch(path.Stations, _settings.StartTrim + start);
			idx = idx < 0 ? ~idx : idx + 1;
			double previous = start;
			while (true)
			{
				_work.Step();
				double next = idx < path.Stations.Length ? Math.Min(end, path.Stations[idx++] - _settings.StartTrim) : end;
				if (next > previous + 1e-6 && (end - next > 1e-6 || next == end))
				{
					int slices = Math.Max(1, (int)Math.Ceiling((next - previous) / _settings.MaxStep));
					for (int j = 1; j < slices; j++)
					{
						_work.Step();
						_cuts.Add((previous - start + (next - previous) * j / slices) * fraction / (end - start));
					}
					if (next != end)
					{
						_cuts.Add((next - start) * fraction / (end - start));
					}
					previous = next;
				}
				if (next == end)
				{
					break;
				}
			}
			_cuts.Add(fraction);
		}

		private void Face(int a, int b, int c, int surface, int spline, int tile)
		{
			var normal = Vector3.Cross(_positions[b] - _positions[a], _positions[c] - _positions[a]);
			if (normal.sqrMagnitude < 1e-20f)
			{
				return;
			}
			GeometryWork.CheckSize(_positions.Count, _surfaces.Count + 1L);
			_indices.Add(a);
			_indices.Add(b);
			_indices.Add(c);
			_surfaces.Add(surface);
			_splines.Add(spline);
			_tiles.Add(tile);
		}

		private GeometryMesh Finish()
		{
			var mesh = new GeometryMesh
			{
				Vertices = _positions.ToArray(),
				Uvs = _uvs.ToArray(),
				Triangles = _indices.ToArray()
			};
			mesh.Attributes.EnsureCount(mesh.Count);
			var surfaces = mesh.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			var splines = mesh.Attributes.EnsureColumn<int>("spline").Values;
			var tiles = mesh.Attributes.EnsureColumn<int>("tile").Values;
			for (int i = 0; i < mesh.Count; i++)
			{
				_work.Step();
				surfaces[i] = _surfaces[i];
				splines[i] = _splines[i];
				tiles[i] = _tiles[i];
			}
			return mesh;
		}
	}
}
