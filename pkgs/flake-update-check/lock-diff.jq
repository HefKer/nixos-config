# One line per input whose locked source changed, named by its path from the root ("llm-agents/nixpkgs"), since lock node names shift between updates.
def ver: if . == null then "(none)"
  else ((.rev // .narHash)[0:12]) + (if .lastModified then " (" + (.lastModified | strftime("%Y-%m-%d")) + ")" else "" end)
  end;
def locks: .nodes as $nodes
  | def walk($node; $prefix):
      ($nodes[$node].inputs // {}) | to_entries[] | select(.value | type == "string")
      | ($prefix + .key) as $path
      | {key: $path, value: $nodes[.value].locked}, walk(.value; $path + "/");
    [walk(.root // "root"; "")] | from_entries;
($old[0] | locks) as $o
| ($new[0] | locks) as $n
| ($o + $n | keys[]) as $k
| select($o[$k] != $n[$k])
| "\($k)  \($o[$k] | ver) -> \($n[$k] | ver)"
