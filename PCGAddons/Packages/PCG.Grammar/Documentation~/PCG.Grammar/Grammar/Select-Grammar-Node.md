# Select Grammar

**Category** Grammar

Connect segment points. Add criteria in order. The first match writes its Grammar Index to `grammarIndex`. Use a bool, integer or float column for Key. Boolean true is 1. Use `$length` for the scaled local X length. Range includes A and B. A missing or unsupported column never matches.

Connect Results to [Subdivide Segment](Subdivide-Segment-Node.md). For example, set a criterion with Key `frontage`, Comparator Equal, A 1 and Grammar Index 0. Set Default Index to −1. Place the front-edge rule first in Grammars and set Grammar for the other edges.

**Unmatched** contains the rows that used Default Index. Those rows are also in Results.
