# Template names of the ~/nixos flake, one per line: mkp and its completion read them from here.
function __mkp_templates
    nix eval --raw ~/nixos#templates --apply 'ts: builtins.concatStringsSep "\n" (builtins.attrNames ts)'
end
