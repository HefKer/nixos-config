{ pkgs, consts }:
let
  user = consts.username;
  # As the niri bind does: from the user manager, outside any logind session.
  asUser = cmd: "systemd-run --user --machine=${user}@.host --wait --quiet ${cmd}";
in
pkgs.testers.runNixOSTest {
  name = "unit-grants";
  # It passes in ~30 s under full load; a hang (HefKer/nixos-issues#472) otherwise stalls flake check for the 1 h default.
  globalTimeout = 300;
  node.specialArgs = { inherit consts; };

  nodes.machine = {
    imports = [ ../modules/core/unit-grants.nix ];
    users.users.${user}.isNormalUser = true;
    services.getty.autologinUser = user;
    services.openssh.enable = true;
    systemd.services.granted.serviceConfig.ExecStart = "${pkgs.coreutils}/bin/sleep infinity";
    custom.unitGrants.test = {
      units = [ "granted.service" ];
      verbs = [
        "start"
        "restart"
      ];
    };
  };

  testScript = ''
    def as_user(verb):
        return "${asUser "systemctl --no-ask-password"} " + verb + " granted.service"

    machine.wait_for_unit("multi-user.target")
    machine.wait_until_succeeds("loginctl show-user ${user} -p State --value | grep -qx active")

    with subtest("an allowed verb runs without a password from the seat"):
        machine.succeed(as_user("start"))
        machine.succeed(as_user("restart"))
        machine.succeed("systemctl is-active granted.service")

    with subtest("a verb left out falls through to the password prompt"):
        machine.fail(as_user("stop"))
        machine.fail(as_user("reload"))
        machine.fail("${asUser "systemctl --no-ask-password mask granted.service"}")
        machine.succeed("systemctl is-active granted.service")

    with subtest("a remote session gets nothing"):
        machine.succeed("ssh-keygen -q -t ed25519 -N ''' -f /root/key")
        machine.succeed("install -D -o ${user} -m 600 /root/key.pub ~${user}/.ssh/authorized_keys")
        ssh = "ssh -i /root/key -o StrictHostKeyChecking=no ${user}@localhost "
        machine.succeed(ssh + "true")
        machine.fail(ssh + "systemctl --no-ask-password restart granted.service")

    with subtest("a user service keeps the grant with the seat inactive, as polkit counts user@ as local and active"):
        # Past logind's six autovts, so no autologin takes the seat back.
        machine.succeed("chvt 9")
        machine.wait_until_succeeds("loginctl show-user ${user} -p State --value | grep -qx online")
        machine.succeed(as_user("restart"))
  '';
}
