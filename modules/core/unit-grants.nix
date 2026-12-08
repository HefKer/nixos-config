{
  config,
  lib,
  consts,
  ...
}:
let
  # polkit counts any process under user@.service as local and active, so this refuses an SSH session's own processes, not a user unit started from one.
  rule =
    { units, verbs }:
    ''
      polkit.addRule(function(action, subject) {
        if (action.id == "org.freedesktop.systemd1.manage-units" &&
            ${builtins.toJSON units}.indexOf(action.lookup("unit")) >= 0 &&
            ${builtins.toJSON verbs}.indexOf(action.lookup("verb")) >= 0 &&
            subject.user == "${consts.username}" &&
            subject.active && subject.local) {
          return polkit.Result.YES;
        }
      });
    '';
in
{
  options.custom.unitGrants =
    with lib;
    mkOption {
      type = types.attrsOf (
        types.submodule {
          options = {
            units = mkOption {
              type = types.nonEmptyListOf types.str;
              description = "System units the grant covers, by full name (`foo.service`).";
            };
            verbs = mkOption {
              type = types.nonEmptyListOf (
                types.enum [
                  "start"
                  "stop"
                  "restart"
                  "reload"
                  "try-restart"
                  "reload-or-restart"
                  "reload-or-try-restart"
                ]
              );
              description = "The `systemctl` verbs the grant's callers use; any other falls through to the password prompt.";
            };
          };
        }
      );
      default = { };
      description = "Units the user may run the listed verbs on without a password, refused to an SSH session's own processes; any module adds one next to the unit it covers.";
    };

  config.security.polkit = lib.mkIf (config.custom.unitGrants != { }) {
    enable = true;
    extraConfig = lib.concatMapStrings rule (builtins.attrValues config.custom.unitGrants);
  };
}
