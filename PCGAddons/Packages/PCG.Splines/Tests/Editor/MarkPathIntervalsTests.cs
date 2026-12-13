using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Attributes;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Splines.Tests
{
	public sealed class MarkPathIntervalsTests
	{
		private MarkPathIntervalsNode _node;
		private MarkPathIntervalsNodeExecutor _exec;

		private static Spline Line(float x = 0)
		{
			return new Spline(new[] { new BezierKnot(new float3(x, 0, 0)), new BezierKnot(new float3(x, 0, 10)) });
		}

		[SetUp]
		public void SetUp()
		{
			var data = new PcgGraphData();
			_node = new MarkPathIntervalsNode { NodeId = data.NextNodeId++, Delay = 4, Duration = 8, PathName = "root" };
			_node.Splines.Add(Line());
			_node.Splines.Attributes.Set("style", 0, 7);
			data.Nodes.Add(_node);
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph();
			graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			_exec = (MarkPathIntervalsNodeExecutor)graph.GetExecutor(_node);
		}

		[TearDown]
		public void Release()
		{
			_exec.ReleaseOutputs();
		}

		private void Interval(int segment, float begin, float end, string name = "root")
		{
			var table = _node.Intervals ??= new PcgAttributeSet();
			int row = table.AddRow();
			table.SetManaged("path", row, name);
			table.Set("segment", row, segment);
			table.Set("begin", row, begin);
			table.Set("end", row, end);
		}

		private async UniTask Compute()
		{
			_exec.IsComputing = true;
			try
			{
				await _exec.ComputeAsync(CancellationToken.None);
			}
			finally
			{
				_exec.IsComputing = false;
			}
		}

		private async UniTask Invalid(string message)
		{
			var previous = _exec.Segments.Value;
			try
			{
				await Compute();
				Assert.Fail("Expected a diagnostic.");
			}
			catch (Exception error) when (!(error is AssertionException))
			{
				StringAssert.Contains(message, error.ToString());
			}
			Assert.AreSame(previous, _exec.Segments.Value);
		}

		[UnityTest]
		public IEnumerator ExactBoundaryKeepsTimeAndKeyAcrossResamplingAndWidthChanges()
		{
			return UniTask.ToCoroutine(async () =>
			{
				Interval(20, 0.25f, 1);
				Interval(10, 0, 0.25f);
				float3 position = default;
				foreach (float step in new[] { 1f, 0.3f, 2.5f })
				{
					_node.Step = step;
					float width = 3 + step;
					SplineWidthUtility.SetConstant(_node.Splines[0], width);
					await Compute();
					var table = _exec.Segments.Value;
					Assert.AreEqual(2, table.Count);
					Assert.AreEqual(6, table.Get<float>("endTime", 0), 1e-5);
					Assert.AreEqual(6, table.Get<float>("beginTime", 1), 1e-5);
					var markers = _exec.Markers.Value;
					Assert.AreEqual(3, markers.Count);
					Assert.AreEqual(20, markers.Attributes.Get<int>("segment", 1));
					Assert.AreEqual("root", markers.Attributes.GetManaged<string>("path", 1));
					Assert.AreEqual(6, markers.Attributes.Get<float>("timeSeconds", 1), 1e-5);
					Assert.AreEqual(2.5f, markers[1].Position.z, 0.02f);
					if (step == 1)
					{
						position = markers[1].Position;
					}
					Assert.AreEqual(position, markers[1].Position);
					var samples = _exec.Samples.Value;
					int index = table.Get<int>("startIndex", 1);
					Assert.AreEqual(0.25f, samples.Attributes.Get<float>("arc01", index));
					Assert.Greater(samples.Attributes.Get<float>("arc01", index + 1), 0.25f);
					Assert.AreEqual(7, samples.Attributes.Get<int>("style", index));
					Assert.AreEqual(width, samples.Attributes.Get<float>(SplineAttributes.SplineWidth, index));
					Assert.AreEqual(width, samples[index].Scale);
					Assert.AreEqual(20, samples.Attributes.Get<int>("segment", samples.Count - 1));
					Assert.AreEqual(1, math.length(samples.Attributes.Get<float3>("tangent", 0)), 1e-5);
					Assert.AreEqual(2, _node.Splines[0].Count);
					_exec.PreviewTime = table.Get<float>("beginTime", 1);
					Assert.IsFalse(_exec.IsActive(0));
					Assert.IsTrue(_exec.IsActive(1));
				}
			});
		}

		[UnityTest]
		public IEnumerator ClosedPathEndsInTheTableOnly()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var spline = _node.Splines[0];
				spline.Add(new BezierKnot(new float3(10, 0, 10)));
				spline.Closed = true;
				await Compute();
				var samples = _exec.Samples.Value;
				Assert.AreEqual(1, _exec.Markers.Value.Count);
				Assert.AreEqual(12, _exec.Segments.Value.Get<float>("endTime", 0));
				Assert.AreEqual(0, _exec.Segments.Value.Get<int>("segment", 0));
				Assert.AreEqual(spline[0].Position, samples[0].Position);
				Assert.Less(samples.Attributes.Get<float>("arc01", samples.Count - 1), 1);
				Assert.IsTrue(spline.Closed);
			});
		}

		[UnityTest]
		public IEnumerator MultiplePathsRequireUniqueNamesAndKeepInputOrder()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Splines.Add(Line(2));
				await Invalid("Path Key");
				_node.PathKey = "name";
				_node.Splines.Attributes.SetManaged("name", 0, "A");
				_node.Splines.Attributes.SetManaged("name", 1, "A");
				await Invalid("Duplicate path");
				_node.Splines.Attributes.SetManaged("name", 1, "B");
				Interval(9, 0, 1, "B");
				Interval(5, 0, 1, "A");
				await Compute();
				Assert.AreEqual(2, _exec.Samples.Collection.Count);
				Assert.AreEqual("A", _exec.Segments.Value.GetManaged<string>("path", 0));
				var second = (PcgPointCloud)_exec.Samples.Collection.Elements[1].Data;
				Assert.AreEqual("B", second.Attributes.GetManaged<string>("path", 0));
				Assert.AreEqual(1, second.Attributes.Get<int>(SplineAttributes.SplineIndex, 0));
			});
		}

		[UnityTest]
		public IEnumerator RejectsInvalidIntervalsCurveAndLengthWithoutReplacingOutputs()
		{
			return UniTask.ToCoroutine(async () =>
			{
				await Compute();
				Interval(1, 0, 0.5f);
				await Invalid("cover");
				Interval(1, 0.6f, 1);
				await Invalid("Duplicate segment");
				_node.Intervals.Set("segment", 1, 2);
				await Invalid("Expected begin");
				_node.Intervals = null;
				_node.Progress = AnimationCurve.Linear(0, 1, 1, 0);
				await Invalid("start");
				_node.Progress = new AnimationCurve(new Keyframe(0, 0, 0, 5), new Keyframe(1, 1, 5, 0));
				await Invalid("nondecreasing");
				_node.Progress = AnimationCurve.Linear(0, 0, 1, 1);
				_node.Duration = -1;
				await Invalid("Duration");
				_node.Duration = 0;
				_node.Splines[0] = new Spline(new[] { new BezierKnot(float3.zero), new BezierKnot(float3.zero) });
				await Invalid("length");
			});
		}
	}
}
