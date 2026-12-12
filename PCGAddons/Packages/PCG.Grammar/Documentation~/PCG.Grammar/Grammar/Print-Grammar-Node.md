# Print Grammar

**Category** Grammar

Enter a rule in Grammar. The node shows the unique symbols in input order, the minimum module count and up to 16 lines of the parse tree. Each symbol counts as one module. Module sizes do not change this count. A red error shows the zero-based character position and a caret.

Use `P,[A,P]*` for one required P followed by zero or more pairs. Use `[A*]*` to check the diagnostic for an infinite repetition. This node has no ports. See [Grammar syntax](../../Grammar-Addon.md).
