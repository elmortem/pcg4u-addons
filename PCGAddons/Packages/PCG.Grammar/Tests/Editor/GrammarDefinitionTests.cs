using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.Grammar.Editors;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;
using PCG.Splines;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Grammar.Tests
{
	public sealed class GrammarDefinitionTests
	{
		private GrammarDefinition _definition;
		private GrammarRule _rule;
		private ModuleSet _set;
		private PcgExecGraph _graph;

		[SetUp]
		public void Create()
		{
			_graph = new PcgExecGraph();
			_graph.Bind(new PcgGraphData(), "grammar-definition");
			_set = ScriptableObject.CreateInstance<ModuleSet>();
			_set.Modules.Add(new GrammarModule { Symbol = "A", Size = 1, Scalable = true });
			_set.Modules.Add(new GrammarModule { Symbol = "B", Size = 2, Scalable = true });
			_rule = ScriptableObject.CreateInstance<GrammarRule>();
			_definition = ScriptableObject.CreateInstance<GrammarDefinition>();
			_definition.Modules = _set;
			_definition.Grammar = "S,T";
			_definition.Width = 2;
			_definition.Slots[0].Rule = _rule;
			_definition.Slots.Add(new GrammarSlot { Symbol = "T", Width = 1, Scalable = false });
		}

		[TearDown]
		public void Destroy()
		{
			foreach (var executor in _graph.Executors)
			{
				executor.ReleaseOutputs();
			}
			Object.DestroyImmediate(_rule);
			Object.DestroyImmediate(_definition);
			Object.DestroyImmediate(_set);
		}

		[Test]
		public void RejectsOverlappingMitersAndExcessOutputWithoutTruncation()
		{
			var segments = Rectangle(8, 6);
			var plan = new GrammarSectionProgram(_definition, 100);
			var source = segments.Segments;
			source.Attributes.Set("pcg.width", 0, 9f);
			var overlap = plan.Fit(source, 0, "pcg.width", 1, default);
			Assert.IsTrue(overlap.Incomplete);
			Assert.IsEmpty(overlap.Rows);
			var limited = new GrammarSectionProgram(_definition, 5).Fit(source, 1, null, 1, default);
			Assert.IsTrue(limited.Incomplete);
			Assert.IsEmpty(limited.Rows);
			Assert.IsNotNull(limited.Error);
			var canceled = new CancellationToken(true);
			Assert.Throws<System.OperationCanceledException>(() => plan.Fit(source, 1, null, 1, canceled));
		}

		[Test]
		public void ReverseAndSpawnOnPreserveReservedSlotsAndRecomputeOnRuleChanges()
		{
			var assign = Add<AssignDefinitionNode>();
			assign.Definition = _definition;
			var executor = (AssignDefinitionNodeExecutor)_graph.GetExecutor(assign);
			int hash = executor.GetVersionSalt();
			_rule.Reverse = true;
			_rule.SpawnOn = GrammarSpawnOn.FirstSegment;
			Assert.AreNotEqual(hash, executor.GetVersionSalt());
			var plan = new GrammarSectionProgram(_definition, 100);
			var source = Rectangle(8, 6).Segments;
			var modules = new PcgPointCloud();
			var slots = new PcgPointCloud();
			var footprint = new RegionSet();
			for (int i = 0; i < source.Count; i++)
			{
				var row = plan.Fit(source, i, null, 1, default);
				Assert.IsFalse(row.Incomplete);
				row.WriteTo(plan, source, i, slots, modules, footprint, default);
			}
			Assert.AreEqual(8, slots.Count);
			Assert.AreEqual(9, modules.Count);
			Assert.Greater(modules[0].Position.x, modules[1].Position.x);
			Assert.AreEqual(4, footprint.Count);
			Assert.AreEqual(0, math.distance(footprint.Regions[0].Outer[1], footprint.Regions[1].Outer[0]), 1e-5f);
			Assert.AreEqual(0, math.distance(footprint.Regions[0].Outer[2], footprint.Regions[1].Outer[3]), 1e-5f);
			Assert.AreEqual(42, footprint.Attributes.Get<int>("parcel", 3));
		}

		[UnityTest]
		public IEnumerator EmbeddedWidthDrivesSlotPlacementAndSpawnModuleBindings()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var source = Add<SplineToSegmentNode>();
				var spline = new Spline(new[] { new BezierKnot(float3.zero), new BezierKnot(new float3(8.5f, 0, 0)) });
				SplineWidthUtility.SetConstant(spline, 4f);
				source.Splines = new PcgSplineSet();
				source.Splines.Add(spline);
				var assign = Add<AssignDefinitionNode>();
				assign.Definition = _definition;
				var spawn = Add<SpawnModulesNode>();
				spawn.DataOnly = true;
				Connect(source, "Results", assign, "Segments");
				Connect(assign, "Modules", spawn, "ModuleSet");
				Connect(assign, "Results", spawn, "Points");
				var prefab = EditorUtility.CreateGameObjectWithHideFlags("Grammar test", HideFlags.HideAndDontSave);
				try
				{
					_set.Modules[0].Prefab = prefab;
					await Compute();
					var definition = (AssignDefinitionNodeExecutor)_graph.GetExecutor(assign);
					Assert.AreEqual(0, definition.Incomplete.Value.Count, definition.NodeInfo);
					Assert.AreEqual(2, definition.Slots.Value.Count);
					Assert.AreEqual(3, definition.Slots.Value.Attributes.Get<float>("slotWidth", 0), 1e-5);
					Assert.AreEqual(-0.5, definition.Slots.Value[0].Position.z, 1e-5);
					Assert.AreEqual(1.5, definition.Slots.Value[1].Position.z, 1e-5);
					Assert.AreEqual(1, definition.Footprint.Value.Count);
					Assert.AreEqual(8, definition.Results.Value.Count);
					var output = (SpawnModulesNodeExecutor)_graph.GetExecutor(spawn);
					Assert.AreEqual(8, output.Results.Value.Count);
					Assert.AreEqual(0, output.Unmatched.Value.Count);
					Assert.AreSame(prefab, output.Results.Value[0].Prefab);
					Assert.AreEqual(8.5 / 8, output.Results.Value[0].Scale3.x, 1e-5);
					Assert.AreEqual(1, output.Results.Value[0].Point.Scale);
					Assert.AreEqual(1, output.Results.Value[0].Scale3.z);
					_set.Modules.Reverse();
					await output.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(8, output.Results.Value.Count);
					_set.Modules[0].Symbol = "A";
					await output.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(8, output.Unmatched.Value.Count);
					Assert.IsEmpty(output.Results.Value);
				}
				finally
				{
					Object.DestroyImmediate(prefab);
				}
			});
		}

		[UnityTest]
		public IEnumerator SelectorUsesFirstMatchWithFallbackAndPassesOriginalAttributes()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var selector = Add<SelectGrammarNode>();
				selector.Segments = Rectangle(8, 6).Segments;
				selector.Criteria.Add(new GrammarCriterion { Key = "absent", Comparator = GrammarComparison.NotEqual, GrammarIndex = 2 });
				selector.Criteria.Add(new GrammarCriterion { Key = "segmentIndex", A = 0, GrammarIndex = 0 });
				selector.Criteria.Add(new GrammarCriterion { Key = "$length", Comparator = GrammarComparison.Range, A = 7.9f, B = 8.1f, GrammarIndex = 1 });
				var fit = Add<SubdivideSegmentNode>();
				fit.ModuleSet = _set;
				fit.Grammars.Add("B*");
				fit.Grammars.Add("B,A*");
				Connect(selector, "Results", fit, "Segments");
				await Compute();
				var selection = (SelectGrammarNodeExecutor)_graph.GetExecutor(selector);
				Assert.AreEqual(2, selection.Unmatched.Value.Count);
				CollectionAssert.AreEqual(new[] { 0, -1, 1, -1 }, selection.Results.Value.Attributes.GetColumn<int>("grammarIndex").Values);
				var subdivision = (SubdivideSegmentNodeExecutor)_graph.GetExecutor(fit);
				Assert.AreEqual(0, subdivision.Incomplete.Value.Count);
				Assert.AreEqual(4 + 6 + 7 + 6, subdivision.Results.Value.Count);
				Assert.AreEqual(5, subdivision.Results.Value.Attributes.GetColumn<int>("symbol").Values.Count(value => value == 1));
				Assert.IsTrue(subdivision.Results.Value.Attributes.GetColumn<int>("parcel").Values.All(value => value == 42));
				Assert.IsFalse(selector.Segments.Attributes.HasColumn("grammarIndex"));
			});
		}

		private static GrammarContourLayout Rectangle(float width, float depth)
		{
			var regions = new RegionSet();
			regions.AddRegion(GrammarSkeletonTests.Region(0, 0, width, 0, width, depth, 0, depth));
			regions.Attributes.Set("parcel", 0, 42);
			var region = GrammarRegion.Collect(new[] { regions }, default)[0];
			return new GrammarContourLayout(region, 0, 1, 1, 0, false, true, default);
		}

		private T Add<T>() where T : PcgNode
		{
			return (T)_graph.AddNode(typeof(T), Vector2.zero);
		}

		private void Connect(PcgNode source, string output, PcgNode target, string input)
		{
			Assert.IsTrue(_graph.Connect(_graph.GetExecutor(source).GetOutputPort(output),
				_graph.GetExecutor(target).GetInputPort(input)));
		}

		private async UniTask Compute()
		{
			foreach (var node in _graph.Data.Nodes)
			{
				await _graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
			}
		}
	}
}
