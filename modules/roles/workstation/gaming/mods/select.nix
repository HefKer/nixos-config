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

  prefix = "mods.${game}:";
  bad = msg: throw "${prefix} ${msg}";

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

  blocked = key: lib.any holdApplies (requiresClosure [ key ]);

  playthroughs = lib.unique (
    lib.filter (p: p != null) (lib.mapAttrsToList (_: e: e.playthrough) entries)
  );
  checked =
    if
      lib.attrNames (
        removeAttrs selection [
          "types"
          "playthrough"
        ]
      ) != [ ]
    then
      bad "the selection names more than types and a playthrough"
    else if lib.any (t: t == "library" || !lib.elem t types) selection.types then
      bad "the selection enables a type that isn't one of ${toString (lib.remove "library" types)}"
    else if selection.playthrough or null != null && !lib.elem selection.playthrough playthroughs then
      bad "the selection's playthrough ${selection.playthrough} has no mods"
    else
      selection;

  matches =
    _: e:
    lib.elem e.side sides.${side}
    && (
      if e.playthrough != null then
        e.playthrough == checked.playthrough or null
      else
        e.type != "library"
        && !(e.type == "content" && checked.playthrough or null != null)
        && lib.elem e.type checked.types
    );

  picked = lib.filter (key: !blocked key) (lib.attrNames (lib.filterAttrs matches entries));
in
{
  mods = map (
    key:
    if lib.elem entries.${key}.side sides.${side} then
      entries.${key}
    else
      bad "${key} is pulled in by requires but is ${entries.${key}.side}-side, not for ${side}"
  ) (requiresClosure picked);

  warnings = lib.concatLists (
    lib.mapAttrsToList (
      key: e:
      lib.optional (
        e.hold != null && !holdApplies key
      ) "${prefix} the hold on ${key} names a build it no longer has, so it lapsed (${e.hold.why})"
    ) entries
  );
}
