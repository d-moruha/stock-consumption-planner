# WBS hierarchy

**WBS hierarchy** — a tree of named nodes, up to 5 levels deep, that planners build to group WBS elements. A root node is level 1.

**Exact mapping** — one WBS element value assigned to one node.

**Segment rule** — a pattern over the WBS template segments (each a value or "any") that assigns every matching WBS element to one node, including elements in later imports.

Element text follows the [WBS element format](sap-stock-report-fields.md#wbs-element-format).

Planners build a tree of nodes on the `/wbs-hierarchy` page and assign the WBS elements of the current stock report to it.

- **Input:** nodes (name and parent), exact mappings, and segment rules.
- **Result:** each WBS element of the Active stock resolves to at most one node, shown with that node's path.

Rules:

- **Shape:** any number of root nodes; at most 5 levels. Creating or moving a node that would put any node on level 6 is rejected, and so is moving a node under itself or a descendant.
- **Moving:** the rules of the moved node and its descendants re-inherit from the new place, from the top down. Segments that came from the old parent rule are replaced by the new parent rule's segments (or dropped when the new place has no parent rule). The rules' own segments, including narrowed wildcards, are kept. The move is rejected when an own segment disagrees with the new parent rule, when a moved rule would add nothing to it, or when a moved rule would equal another rule.
- **Names:** required, at most 200 characters, unique among siblings (case-insensitive, trimmed).
- **Delete:** only a node without child nodes, exact mappings, and rules.
- **Resolution:** an exact mapping wins; otherwise the first matching rule in rule order; otherwise the element is unassigned. Values may resolve to a node on any level. Values that do not follow the [WBS element format](sap-stock-report-fields.md#wbs-element-format) are always unassigned and cannot be mapped.
- **Rules:** segments are type, factory, year, object, and the two detail blocks. An empty segment matches any value. Inside a segment, `?` matches one character and `*` matches any number of characters. Each segment must be able to match its template width: type 3, factory 4, year 2, object 5, and each detail block 2 characters (`?` counts as one character, `*` as zero or more). The rule editor flags a segment that does not fit while it is typed, and the API rejects it with `Validation`. A set detail block does not match a value that lacks that block, except `*`, which matches a missing block. A child node's rule keeps every segment its parent rule sets and can fill segments the parent left empty; it cannot change a segment the parent set. A new rule is placed above every rule with fewer filled segments; the order can be changed. The same pattern can exist only once.
- **Mappings** are keyed by the WBS text, so they survive every stock import. A mapped value that is not in the current stock stays listed as "not in stock".
- **Concurrency:** structure and rule changes carry the hierarchy revision; a stale revision returns `StaleVersion` and the page reloads. Renames check the node version. Exact mappings are last-writer-wins.
- **Plans** keep no WBS of their own; they reach it through their Active stock row.

## WBS Hierarchy Configuration (`WbsHierarchy`)

| Setting | Default | Meaning |
| --- | --- | --- |
| `NoYearValue` | empty | The two-digit year segment that means "no year". Empty means no value is treated as "no year", and the year is shown as stored. |

