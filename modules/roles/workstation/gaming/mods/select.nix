# ADR 0016/0017: the mods one mod selection deploys from a game's mod list; throws on a bad entry or selection.
{ lib }:
{
  game,
  mods,
  name,
  selection,
}:
let
  sideNames = [
    "client"
    "shared"
    "server"
  ];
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
        inherit key;
        requires = [ ];
        overrides = [ ];
        settings = [ ];
        hold = null;
        playthrough = [ ];
        root = null;
        to = "";
      }
      // m;
      named =
        field:
        lib.foldl' (
          acc: r: if mods ? ${r} then acc else bad "${key} ${field} ${r}, which the list doesn't hold"
        );
    in
    if !lib.elem e.side sideNames then
      bad "${key} has side ${e.side}"
    else if !lib.elem e.type types then
      bad "${key} has type ${e.type}"
    else if !lib.isList e.playthrough then
      bad "${key}'s playthrough is a list of playthroughs"
    else if e.type == "library" && e.playthrough != [ ] then
      bad "${key} is a library, which only comes in through requires, but names a playthrough"
    else
      named "overrides" (named "requires" e e.requires) e.overrides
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

  playthroughs = lib.unique (lib.concatLists (lib.mapAttrsToList (_: e: e.playthrough) entries));
  sel = {
    playthrough = null;
    sides = bad "selection ${name} names no sides";
    types = bad "selection ${name} names no types";
  }
  // selection;
  checked =
    if
      lib.attrNames (
        removeAttrs selection [
          "sides"
          "types"
          "playthrough"
        ]
      ) != [ ]
    then
      bad "selection ${name} names more than sides, types and a playthrough"
    else if sel.sides == [ ] || lib.any (s: !lib.elem s sideNames) sel.sides then
      bad "selection ${name} deploys sides that aren't among ${toString sideNames}"
    else if lib.any (t: t == "library" || !lib.elem t types) sel.types then
      bad "selection ${name} enables a type that isn't one of ${toString (lib.remove "library" types)}"
    else if sel.playthrough != null && !lib.elem sel.playthrough playthroughs then
      bad "selection ${name}'s playthrough ${sel.playthrough} has no mods"
    else
      sel;

  matches =
    _: e:
    lib.elem e.side checked.sides
    && (
      if e.playthrough != [ ] then
        lib.elem checked.playthrough e.playthrough
      else
        e.type != "library"
        && !(e.type == "content" && checked.playthrough != null)
        && lib.elem e.type checked.types
    );

  picked = lib.filter (key: !blocked key) (lib.attrNames (lib.filterAttrs matches entries));
in
{
  mods = map (
    key:
    if lib.elem entries.${key}.side checked.sides then
      entries.${key}
    else
      bad "${key} is pulled in by requires but is ${entries.${key}.side}-side, which selection ${name} doesn't deploy"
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
