using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.Fast;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Options;
using PCG.Points;
using PCG.SubGraphs;
using PCG.Utilities;
using UnityEngine.Profiling;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using PointColor = PCG.Utilities.ColorUtility;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace PCG.Performance.Tests
{
	public sealed class PcgPerformanceTests
	{
		private const int Warmups = 5;
		private const int Samples = 31;
		private const int Large = 100000;
		private const string Weight = "weight";
		private const string Graph = "Assets/Examples/Geometry/Graphs/HollowVessel.asset";
		private const string Folder = "Temp/PcgPerformance";
		private static bool _useRecorder;

		[OneTimeSetUp]
		public void Prepare()
		{
			Directory.CreateDirectory(Folder);
			long before = GC.GetAllocatedBytesForCurrentThread();
			var probe = new byte[65536];
			long gc = GC.GetAllocatedBytesForCurrentThread() - before;
			GC.KeepAlive(probe);
			_useRecorder = gc < 65536;
			long recorded = 0;
			if (_useRecorder)
			{
				var recorder = CreateRecorder();
				try
				{
					recorder.enabled = true;
					probe = new byte[65536];
					recorded = ReadAllocations(recorder);
				}
				finally
				{
					ResetRecorder(recorder);
				}
				GC.KeepAlive(probe);
			}
			string unit = _useRecorder ? "allocs" : "bytes";
			File.WriteAllText(Folder + "/results.tsv", $"probe\t{gc}\t{recorded}\ncase\treps\tmedian_us\tp95_us\tmedian_{unit}\tp95_{unit}\n");
			if (_useRecorder)
			{
				Assert.AreEqual(1, recorded, "GC.Alloc calibration failed");
			}
		}

		[TestCase(1000)]
		[TestCase(Large)]
		public void RepeatedDraw(int count)
		{
			var cloud = CreateCloud(count);
			var preview = new PreviewRenderUtility();
			try
			{
				var options = new GizmosOptions();
				var transform = preview.camera.transform;
				Draw("density-" + count, owner => GizmosUtility.DrawPointsByDensity(owner, cloud, options, transform));
				Draw("attribute-" + count, owner =>
					GizmosUtility.DrawPointsByAttribute(owner, cloud, Weight, 0f, 1f, options, transform));
			}
			finally
			{
				preview.Cleanup();
			}
		}

		private static void Draw(string name, Action<object> draw)
		{
			var field = typeof(FastGizmos).GetField("_gizmoDatas", BindingFlags.NonPublic | BindingFlags.Static);
			Assert.IsNotNull(field);
			var owners = (IDictionary)field.GetValue(null);
			var owner = new object();
			Assert.Greater(FastGizmos.UpdateDelay, 0f);
			Assert.Greater(FastGizmos.UpdateDelayWhileMoving, 0f);
			try
			{
				draw(owner);
				var data = (GizmoRenderData)owners[owner];
				Assert.IsNotNull(data);
				data.ForceUpdate = false;
				data.UpdateTime = float.PositiveInfinity;
				Measure(name, 128, () => draw(owner));
				Assert.IsFalse(data.ForceUpdate);
				Assert.IsNull(data.CancellationTokenSource);
				Assert.IsEmpty(data.BranchBuffers);
			}
			finally
			{
				if (owners[owner] is GizmoRenderData data)
				{
					owners.Remove(owner);
					data.Dispose();
				}
			}
		}

		[Test]
		public void SampledHash()
		{
			var points = CreateCloud(Large).Points;
			int hash = 0;
			Measure("hash-100000", 128, () => hash = points.GetFastHash());
			Assert.AreEqual(points.GetFastHash(), hash);
		}

		[Test]
		public void ColorRamp()
		{
			var colors = new[] { Color.black, Color.gray, Color.white };
			float standard = 0f;
			float cached = 0f;
			Measure("color-100000", 1, () =>
			{
				float sum = 0f;
				for (int i = 0; i < Large; i++)
				{
					sum += PointColor.Evaluate((i & 1023) / 1023f, Color.black, Color.gray, Color.white).r;
				}
				standard = sum;
			});
			Measure("cached-color-100000", 1, () =>
			{
				float sum = 0f;
				for (int i = 0; i < Large; i++)
				{
					sum += PointColor.Evaluate((i & 1023) / 1023f, colors).r;
				}
				cached = sum;
			});
			Assert.Greater(standard, 0f);
			Assert.AreEqual(standard, cached);
		}

		[UnityTest]
		public IEnumerator GraphEvaluation()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var asset = AssetDatabase.LoadAssetAtPath<PcgSubGraph>(Graph);
				Assert.IsNotNull(asset);
				var copy = UnityEngine.Object.Instantiate(asset);
				try
				{
					int thread = Thread.CurrentThread.ManagedThreadId;
					var ticks = new long[Samples];
					var bytes = new long[Samples];
					for (int i = -Warmups; i < Samples; i++)
					{
						long before = GC.GetAllocatedBytesForCurrentThread();
						long start = Stopwatch.GetTimestamp();
						int triangles = await Evaluate(copy);
						long elapsed = Stopwatch.GetTimestamp() - start;
						long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
						Assert.AreEqual(thread, Thread.CurrentThread.ManagedThreadId);
						Assert.AreEqual(9600, triangles);
						if (i >= 0)
						{
							ticks[i] = elapsed;
							bytes[i] = allocated;
						}
					}
					if (_useRecorder)
					{
						var recorder = CreateRecorder();
						try
						{
							for (int i = 0; i < Samples; i++)
							{
								recorder.enabled = true;
								int triangles = await Evaluate(copy);
								bytes[i] = ReadAllocations(recorder);
								Assert.AreEqual(thread, Thread.CurrentThread.ManagedThreadId);
								Assert.AreEqual(9600, triangles);
							}
						}
						finally
						{
							ResetRecorder(recorder);
						}
					}
					Report("hollow-vessel", 1, ticks, bytes);
				}
				finally
				{
					UnityEngine.Object.DestroyImmediate(copy);
				}
			});
		}

		private static async UniTask<int> Evaluate(PcgSubGraph copy)
		{
			var graph = new PcgExecGraph { Host = copy };
			try
			{
				graph.Bind(copy.GraphData, "perf-hollow-vessel");
				int triangles = 0;
				foreach (var node in copy.GraphData.Nodes)
				{
					var executor = graph.GetExecutor(node);
					await executor.ComputeAsync(CancellationToken.None);
					if (executor is SubGraphOutputNodeExecutor output && output.Data.Name == "Model")
					{
						var models = (List<MeshInstanceData>)output.GetResolvedValue();
						foreach (var model in models)
						{
							triangles += model.Triangles.Length / 3;
						}
					}
				}
				return triangles;
			}
			finally
			{
				foreach (var executor in graph.Executors)
				{
					executor.ReleaseOutputs();
				}
			}
		}

		private static PcgPointCloud CreateCloud(int count)
		{
			var cloud = new PcgPointCloud(count);
			for (int i = 0; i < count; i++)
			{
				cloud.Add(new PointData
				{
					Position = new float3(i % 100, 0f, i / 100),
					Normal = math.up(),
					Scale = 1f,
					Density = (i & 1023) / 1023f
				});
			}
			var values = cloud.Attributes.EnsureColumn<float>(Weight).Values;
			for (int i = 0; i < count; i++)
			{
				values[i] = cloud[i].Density;
			}
			return cloud;
		}

		private static void Measure(string name, int reps, Action action)
		{
			var ticks = new long[Samples];
			var bytes = new long[Samples];
			for (int i = -Warmups; i < Samples; i++)
			{
				long before = GC.GetAllocatedBytesForCurrentThread();
				long start = Stopwatch.GetTimestamp();
				for (int j = 0; j < reps; j++)
				{
					action();
				}
				long elapsed = Stopwatch.GetTimestamp() - start;
				long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
				if (i >= 0)
				{
					ticks[i] = elapsed;
					bytes[i] = allocated;
				}
			}
			if (_useRecorder)
			{
				var recorder = CreateRecorder();
				try
				{
					for (int i = 0; i < Samples; i++)
					{
						recorder.enabled = true;
						for (int j = 0; j < reps; j++)
						{
							action();
						}
						bytes[i] = ReadAllocations(recorder);
					}
				}
				finally
				{
					ResetRecorder(recorder);
				}
			}
			Report(name, reps, ticks, bytes);
		}

		private static Recorder CreateRecorder()
		{
			var recorder = Recorder.Get("GC.Alloc");
			recorder.enabled = false;
			recorder.FilterToCurrentThread();
			return recorder;
		}

		private static long ReadAllocations(Recorder recorder)
		{
			recorder.enabled = false;
			return recorder.sampleBlockCount;
		}

		private static void ResetRecorder(Recorder recorder)
		{
			recorder.enabled = false;
			recorder.CollectFromAllThreads();
		}

		private static void Report(string name, int reps, long[] ticks, long[] bytes)
		{
			Array.Sort(ticks);
			Array.Sort(bytes);
			int mid = Samples / 2;
			int p95 = (int)Math.Ceiling(Samples * 0.95) - 1;
			double us = 1000000d / Stopwatch.Frequency / reps;
			var row = string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2:F3}\t{3:F3}\t{4:F2}\t{5:F2}",
				name, reps, ticks[mid] * us, ticks[p95] * us, (double)bytes[mid] / reps, (double)bytes[p95] / reps);
			File.AppendAllText(Folder + "/results.tsv", row + "\n");
			Debug.Log(row);
		}
	}
}
