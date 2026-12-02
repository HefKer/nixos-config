# Peripherals only this machine owns: the osu! tablet and the Wooting 60HE.
{
  # OpenTabletDriver writes tablet input through uinput.
  boot.kernelModules = [ "uinput" ];

  hardware = {
    opentabletdriver.enable = true;
    uinput.enable = true;
    # Wootility, plus udev uaccess rules for Wooting's vendor id.
    wooting.enable = true;
  };

  nixpkgs.overlays = [
    # On native Wayland the hidden window never fires ready-to-show, so it only appears on a second launch
    (final: prev: {
      wootility = final.symlinkJoin {
        inherit (prev.wootility) name meta;
        paths = [ prev.wootility ];
        nativeBuildInputs = [ final.makeWrapper ];
        postBuild = ''
          wrapProgram "$out/bin/wootility" --add-flags --ozone-platform=x11
        '';
      };
    })
  ];
}
