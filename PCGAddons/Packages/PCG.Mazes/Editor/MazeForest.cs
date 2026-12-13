using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Mazes.Graphs;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Mazes
{
	internal sealed class MazeForest
	{
		private readonly List<int> _starts = new();
		private readonly Vector2[] _points;
		private readonly int[][] _neighbors;
		private readonly (int A, int B, float Weight)[] _edges;
		private readonly GraphNode[] _vertices;
		private readonly Graph[] _trees;
		private readonly CancellationToken _ct;

		public readonly Graph Result = new();
		public readonly Graph Skipped = new();
		public int TreeCount => _trees.Length;
		public int Omitted => _starts.Count - TreeCount;

		public MazeForest(Graph input, int seed, MazeDisconnectedMode mode, string address, CancellationToken ct)
		{
			_ct = ct;
			ct.ThrowIfCancellationRequested();
			int count = input.Nodes.Count;
			_points = new Vector2[count];
			_neighbors = new int[count][];
			_vertices = new GraphNode[count];
			_edges = new (int, int, float)[input.Edges.Count];
			var nodes = new Dictionary<GraphNode, int>(count);
			var edges = new Dictionary<GraphEdge, int>(_edges.Length);
			var roots = new int[count];
			for (int i = 0; i < count; i++)
			{
				ct.ThrowIfCancellationRequested();
				var node = input.Nodes[i];
				if (!nodes.TryAdd(node, i))
				{
					throw new ArgumentException($"{address} Graph vertex {i} occurs twice.");
				}
				_points[i] = node.Point;
				roots[i] = i;
			}

			var random = PcgRandom.Create(seed == 0 ? unchecked((int)0x9E3779B9u) : seed);
			for (int i = 0; i < _edges.Length; i++)
			{
				ct.ThrowIfCancellationRequested();
				var edge = input.Edges[i];
				if (!nodes.TryGetValue(edge.Node1, out int a) || !nodes.TryGetValue(edge.Node2, out int b) ||
					!edges.TryAdd(edge, i))
				{
					throw new ArgumentException($"{address} Graph edge {i} is duplicated or has an unknown endpoint.");
				}
				_edges[i] = (a, b, random.NextFloat());
				int first = Root(a);
				int second = Root(b);
				roots[math.max(first, second)] = math.min(first, second);
			}

			var incidence = new int[_edges.Length];
			for (int i = 0; i < count; i++)
			{
				ct.ThrowIfCancellationRequested();
				if (Root(i) == i)
				{
					_starts.Add(i);
				}
				var adjacent = input.Nodes[i].Edges;
				var indices = _neighbors[i] = new int[adjacent.Count];
				for (int j = 0; j < indices.Length; j++)
				{
					ct.ThrowIfCancellationRequested();
					if (!edges.TryGetValue(adjacent[j], out int index) || (_edges[index].A != i && _edges[index].B != i))
					{
						throw new ArgumentException($"{address} Graph vertex {i} has invalid adjacency at {j}.");
					}
					indices[j] = index;
					incidence[index] |= _edges[index].A == i ? 1 : 2;
				}
			}
			for (int i = 0; i < _edges.Length; i++)
			{
				ct.ThrowIfCancellationRequested();
				if (_edges[i].A != _edges[i].B && incidence[i] != 3)
				{
					throw new ArgumentException($"{address} Graph edge {i} is missing from an endpoint.");
				}
			}

			if (_starts.Count > 1 && mode == MazeDisconnectedMode.Error)
			{
				throw new ArgumentException($"{address} Graph has {_starts.Count} disconnected components. Select Forest to keep all components.");
			}
			int selected = mode == MazeDisconnectedMode.FirstWithWarning ? math.min(1, _starts.Count) : _starts.Count;
			_trees = new Graph[selected];
			if (Omitted > 0)
			{
				for (int i = 0; i < count; i++)
				{
					ct.ThrowIfCancellationRequested();
					if (Root(i) != 0)
					{
						Skipped.Nodes.Add(_vertices[i] = new GraphNode(_points[i]));
					}
				}
				foreach (var edge in _edges)
				{
					ct.ThrowIfCancellationRequested();
					if (_vertices[edge.A] != null)
					{
						AddEdge(Skipped, edge);
					}
				}
			}

			int Root(int node)
			{
				while (roots[node] != node)
				{
					roots[node] = roots[roots[node]];
					node = roots[node];
				}
				return node;
			}
		}

		private void AddEdge(Graph graph, (int A, int B, float Weight) source)
		{
			var edge = new GraphEdge(_vertices[source.A], _vertices[source.B], source.Weight);
			edge.Node1.Edges.Add(edge);
			edge.Node2.Edges.Add(edge);
			graph.Edges.Add(edge);
		}

		public void Build(int component)
		{
			var tree = _trees[component] = new Graph();
			var frontier = new SortedSet<(float Weight, int Order, int Index)>();
			int order = 0;
			Visit(_starts[component]);
			while (frontier.Count > 0)
			{
				_ct.ThrowIfCancellationRequested();
				var entry = frontier.Min;
				frontier.Remove(entry);
				var edge = _edges[entry.Index];
				int next = _vertices[edge.A] == null ? edge.A : edge.B;
				if (_vertices[next] == null)
				{
					Visit(next);
					AddEdge(tree, edge);
				}
			}

			void Visit(int vertex)
			{
				tree.Nodes.Add(_vertices[vertex] = new GraphNode(_points[vertex]));
				foreach (int index in _neighbors[vertex])
				{
					_ct.ThrowIfCancellationRequested();
					var edge = _edges[index];
					if (_vertices[edge.A] == null || _vertices[edge.B] == null)
					{
						frontier.Add((edge.Weight, order++, index));
					}
				}
			}
		}

		public void Merge(PcgPointCloud ends)
		{
			foreach (var tree in _trees)
			{
				_ct.ThrowIfCancellationRequested();
				foreach (var vertex in tree.Nodes)
				{
					_ct.ThrowIfCancellationRequested();
					Result.Nodes.Add(vertex);
					if (vertex.Edges.Count == 1)
					{
						ends.Add(new PointData
						{
							Position = new float3(vertex.Point.x, 0, vertex.Point.y),
							Normal = math.up(),
							Scale = 1
						});
					}
				}
				Result.Edges.AddRange(tree.Edges);
			}
		}
	}
}
