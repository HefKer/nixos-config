# Peripherals only this machine owns: the osu! tablet, the Wooting 60HE and the MOTU M2 audio interface.
{ pkgs, ... }:
{
  # mic-scenarios records raw takes from the M2's input 1, before the soundboard filter chain.
  environment.systemPackages = [
    (pkgs.callPackage ../../pkgs/mic-scenarios {
      node = "alsa_input.usb-MOTU_M2_M2MT15A38F-00.HiFi__Mic1__source";
    })
  ];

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
