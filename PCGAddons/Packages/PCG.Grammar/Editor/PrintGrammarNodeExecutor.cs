using System;
using PCG.Exec;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class PrintGrammarNodeExecutor : PcgSyncNodeExecutor<PrintGrammarNode>, INodeInfo
	{
		private GrammarParseResult _result;
		private string _tree;

		public override bool IsEmpty => _result == null;
		public override bool CanCache => false;
		public bool HasNodeInfo => _result != null;
		public bool HasErrors => _result != null && !_result.Success;
		public string NodeInfo { get; private set; }

		public override void OnBind()
		{
			base.OnBind();
			Refresh();
		}

		public override void OnParametersChanged()
		{
			base.OnParametersChanged();
			Refresh();
		}

		protected override void DoCompute()
		{
			Refresh();
			Debug.Log("[Print Grammar] " + (_result.Success ? _tree : string.Join("\n", _result.Errors)));
		}

		private void Refresh()
		{
			string grammar = Data.Grammar ?? string.Empty;
			_result = GrammarParser.Parse(grammar);
			if (_result.Success)
			{
				GrammarSemantics.Check(_result.Ast, null, _ => 1f, _result.Errors);
			}
			if (!_result.Success)
			{
				var error = _result.Errors[0];
				int from = Math.Max(0, error.Position - 20);
				string excerpt = grammar.Substring(from, Math.Min(42, grammar.Length - from)).Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
				NodeInfo = $"Error {error}\n{excerpt}\n{new string(' ', error.Position - from)}^";
				return;
			}

			_tree = GrammarPrinter.PrintTree(_result.Ast);
			int end = -1;
			for (int i = 0; i < 16; i++)
			{
				end = _tree.IndexOf('\n', end + 1);
				if (end < 0)
				{
					break;
				}
			}
			string shown = end < 0 ? _tree : _tree.Substring(0, end) + "\n…";
			NodeInfo = $"OK · min modules {_result.Ast.MinSize} · symbols {string.Join(", ", _result.Symbols)}\n{shown}";
		}
	}
}
