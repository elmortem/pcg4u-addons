namespace PCG.Grammar
{
	public interface IGrammarNodeVisitor
	{
		void Visit(GrammarSymbolNode node);
		void Visit(GrammarSequenceNode node);
		void Visit(GrammarRepeatNode node);
		void Visit(GrammarPriorityNode node);
		void Visit(GrammarChoiceNode node);
	}
}
