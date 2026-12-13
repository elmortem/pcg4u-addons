using System;
using System.Collections;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Attributes;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines.Tools;
using Unity.Mathematics;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Splines.Tests
{
	public sealed class SplineWidthTests
	{
		private SplineWidthNode _node;
		private SplineWidthNodeExecutor _exec;

		[SetUp]
		public void SetUp()
		{
			var data = new PcgGraphData();
			_node = new SplineWidthNode { NodeId = data.NextNodeId++, Mode = SplineWidthMode.Table, Table = new PcgAttributeSet() };
			_node.Table.EnsureCount(3);
			for (int i = 0; i < 3; i++)
			{
				var spline = new Spline(new[]
				{
					new BezierKnot(new float3(i, 0, 0)),
					new BezierKnot(new float3(i, 0, 10)),
					new BezierKnot(new float3(i + 1, 0, 10))
				}, i == 1);
				SplineWidthUtility.SetConstant(spline, 2);
				spline.GetOrCreateIntData("style").Add(0, 7);
				_node.Splines.Add(spline);
				_node.Splines.Attributes.Set(_node.Selector, i, i + 1);
				_node.Splines.Attributes.Set(_node.WidthColumn, i, i + 10);
				_node.Table.Set(_node.Key, i, 3 - i);
				_node.Table.Set(_node.WidthColumn, i, new[] { 4f, 12f, 24f }[i]);
			}
			data.Nodes.Add(_node);
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph();
			graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			_exec = (SplineWidthNodeExecutor)graph.GetExecutor(_node);
		}

		[TearDown]
		public void Release()
		{
			_exec.ReleaseOutputs();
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
			var previous = _exec.Results.Value;
			try
			{
				await Compute();
				Assert.Fail("Expected a diagnostic.");
			}
			catch (Exception error) when (!(error is AssertionException))
			{
				StringAssert.Contains(message, error.ToString());
			}
			Assert.AreSame(previous, _exec.Results.Value);
		}

		private void Check(params float[] widths)
		{
			var results = _exec.Results.Value;
			Assert.AreEqual(widths.Length, results.Count);
			for (int i = 0; i < widths.Length; i++)
			{
				var original = _node.Splines[i];
				var copy = results[i];
				Assert.AreNotSame(original, copy);
				Assert.AreEqual(2, SplineWidthUtility.Evaluate(original, 0.5f, -1));
				Assert.AreEqual(widths[i], SplineWidthUtility.Evaluate(copy, 0.5f, -1));
				Assert.AreEqual(original.Closed, copy.Closed);
				Assert.AreEqual(original[1], copy[1]);
				Assert.IsTrue(copy.TryGetIntData("style", out var style));
				Assert.AreEqual(7, style[0].Value);
				Assert.AreEqual(i + 1, results.Attributes.Get<int>(_node.Selector, i));
			}
		}

		[UnityTest]
		public IEnumerator TableChangeOnlyAffectsMatchingClass()
		{
			return UniTask.ToCoroutine(async () =>
			{
				await Compute();
				Check(24, 12, 4);
				Assert.AreEqual(0, _exec.Unmatched.Value.Count);
				_node.Table.Set(_node.WidthColumn, 1, 9f);
				await Compute();
				Check(24, 9, 4);
			});
		}

		[TestCase(PathIndexUnit.Normalized, 0.5f)]
		[TestCase(PathIndexUnit.Knot, 1f)]
		[TestCase(PathIndexUnit.Distance, 10f)]
		public void WidthUnitsSurviveCopyAndCache(PathIndexUnit unit, float middle)
		{
			var spline = new Spline(new[]
			{
				new BezierKnot(new float3(0, 0, 0)),
				new BezierKnot(new float3(0, 0, 10)),
				new BezierKnot(new float3(0, 0, 20))
			});
			if (unit == PathIndexUnit.Normalized)
			{
				SplineWidthUtility.SetSamples(spline, new[] { 0f, .5f, 1f }, new[] { 4f, 8f, 14f });
			}
			else
			{
				var data = spline.GetOrCreateFloatData(SplineWidthUtility.DataKey);
				data.PathIndexUnit = unit;
				data.DefaultValue = 4;
				data.Add(0, 4);
				data.Add(middle, 8);
				data.Add(2 * middle, 14);
			}

			var copy = SplineCopyUtility.CopySpline(spline);
			var set = new PcgSplineSet();
			set.Add(copy);
			var serializer = new PcgSplineSetSerializer();
			using var stream = new MemoryStream();
			using var writer = new BinaryWriter(stream);
			serializer.Write(writer, set);
			writer.Flush();
			stream.Position = 0;
			using var reader = new BinaryReader(stream);
			var restored = (PcgSplineSet)serializer.Read(reader, typeof(PcgSplineSet));
			foreach (var item in new[] { spline, copy, restored[0] })
			{
				Assert.IsTrue(item.TryGetFloatData(SplineWidthUtility.DataKey, out var channel));
				Assert.AreEqual(unit, channel.PathIndexUnit);
				Assert.AreEqual(4f, channel.DefaultValue);
				Assert.AreEqual(8f, SplineWidthUtility.Evaluate(item, .5f, -1), .001f);
			}
			SplineWidthUtility.SetConstant(copy, 1);
			Assert.AreEqual(8f, SplineWidthUtility.Evaluate(spline, .5f, -1), .001f);
		}

		[UnityTest]
		public IEnumerator MissingCanFailOrUseASeparateCopy()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Table.Set(_node.Key, 1, 7);
				await Invalid("No table match");
				_node.Missing = SplineMissingWidth.UseWidth;
				_node.Width = 6;
				await Compute();
				Check(24, 6, 4);
				Assert.AreEqual(1, _exec.Unmatched.Value.Count);
				Assert.AreNotSame(_exec.Results.Value[1], _exec.Unmatched.Value[0]);
				Assert.AreEqual(6, SplineWidthUtility.Evaluate(_exec.Unmatched.Value[0], 0, -1));
				Assert.AreEqual(2, _exec.Unmatched.Value.Attributes.Get<int>(_node.Selector, 0));
			});
		}

		[UnityTest]
		public IEnumerator RejectsDuplicateKeysWrongTypeAndInvalidWidthsBeforePublishing()
		{
			return UniTask.ToCoroutine(async () =>
			{
				await Compute();
				_node.Table.Set(_node.Key, 1, 1);
				await Invalid("Duplicate");
				_node.Table.Set(_node.Key, 1, 2);
				_node.Key = _node.WidthColumn;
				await Invalid("Expected Float");
				_node.Key = _node.Selector;
				foreach (float width in new[] { 0f, -1, float.NaN, float.PositiveInfinity })
				{
					_node.Table.Set(_node.WidthColumn, 1, width);
					await Invalid("finite and positive");
				}
				_node.Table.SetManaged("label", 0, "bad");
				_node.WidthColumn = "label";
				await Invalid("Float or Int");
			});
		}

		[UnityTest]
		public IEnumerator AttributeReadsIntegersAndConstantKeepsLegacyMinimum()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Table = null;
				_node.Mode = SplineWidthMode.SplineAttribute;
				await Compute();
				Check(10, 11, 12);
				_node.Mode = SplineWidthMode.Constant;
				_node.Width = -2;
				await Compute();
				Check(0.01f, 0.01f, 0.01f);
			});
		}
	}
}
