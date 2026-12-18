# ADR 0016: the mods a mod list deploys for one side, given its selection; throws on a bad entry.
{ lib }:
{
  game,
  mods,
  selection,
  side ? "client",
}:
let
  sides = {
    client = [
      "client"
      "shared"
    ];
    server = [
      "shared"
      "server"
    ];
  };
  types = [
    "visual"
    "performance"
    "qol"
    "fix"
    "content"
    "library"
  ];

  bad = msg: throw "mods.${game}: ${msg}";

  entries = lib.mapAttrs (
    key: m:
    let
      e = {
        requires = [ ];
        hold = null;
        playthrough = null;
        root = null;
      }
      // m;
    in
    if !lib.elem e.side (sides.client ++ sides.server) then
      bad "${key} has side ${e.side}"
    else if !lib.elem e.type types then
      bad "${key} has type ${e.type}"
    else if e.type == "library" && e.playthrough != null then
      bad "${key} is a library, which only comes in through requires, but names a playthrough"
    else
      lib.foldl' (
        acc: r: if mods ? ${r} then acc else bad "${key} requires ${r}, which the list doesn't hold"
      ) e e.requires
  ) mods;

  holdApplies = key: entries.${key}.hold != null && entries.${key}.hold.hash == entries.${key}.hash;

  requiresClosure =
    keys:
    map (x: x.key) (
      lib.genericClosure {
        startSet = map (key: { inherit key; }) keys;
        operator = x: map (key: { inherit key; }) entries.${x.key}.requires;
      }
    );

  out = key: lib.any holdApplies (requiresClosure [ key ]);

  matches =
    _: e:
    lib.elem e.side sides.${side}
    && (
      if e.playthrough != null then
        e.playthrough == selection.playthrough or null
      else
        e.type != "library"
        && !(e.type == "content" && selection.playthrough or null != null)
        && lib.elem e.type selection.types
    );

  picked = lib.filter (key: !out key) (lib.attrNames (lib.filterAttrs matches entries));
in
{
  mods = lib.attrVals (requiresClosure picked) entries;

  warnings = lib.concatLists (
    lib.mapAttrsToList (
      key: e:
      lib.optional (
        e.hold != null && !holdApplies key
      ) "mods.${game}: the hold on ${key} names a build it no longer has, so it lapsed (${e.hold.why})"
    ) entries
  );
}
