using NUnit.Framework;
using PCG.Grammar.Editors;
using PCG.GraphModel;
using PCG.Exec;

namespace PCG.Grammar.Tests
{
	public class GrammarDiscoveryTests
	{
		[TestCase(typeof(PrintGrammarNode), typeof(PrintGrammarNodeExecutor))]
		[TestCase(typeof(LotFootprintNode), typeof(LotFootprintNodeExecutor))]
		[TestCase(typeof(AssignDefinitionNode), typeof(AssignDefinitionNodeExecutor))]
		[TestCase(typeof(SpawnModulesNode), typeof(SpawnModulesNodeExecutor))]
		[TestCase(typeof(SelectGrammarNode), typeof(SelectGrammarNodeExecutor))]
		[TestCase(typeof(RegionEdgesToSegmentsNode), typeof(RegionEdgesToSegmentsNodeExecutor))]
		[TestCase(typeof(RoofMeshNode), typeof(RoofMeshNodeExecutor))]
		[TestCase(typeof(SubdivideSegmentNode), typeof(SubdivideSegmentNodeExecutor))]
		[TestCase(typeof(SplineToSegmentNode), typeof(SplineToSegmentNodeExecutor))]
		[TestCase(typeof(SubdivideSplineNode), typeof(SubdivideSplineNodeExecutor))]
		[TestCase(typeof(DuplicateCrossSectionsNode), typeof(DuplicateCrossSectionsNodeExecutor))]
		public void DiscoversExecutorAndBindsOutputs(System.Type nodeType, System.Type executorType)
		{
			var data = (PcgNode)System.Activator.CreateInstance(nodeType);
			var executor = PcgExecutorRegistry.Create(data);
			Assert.AreEqual(executorType, executor.GetType());
			Assert.AreEqual(nodeType, executor.DataType);
		}
	}
}
