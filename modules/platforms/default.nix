{ lib, ... }:
{
  imports = [
    ./desktop
    ./laptop
    ./pi
    ./server
  ];

  options.custom.platform = lib.mkOption {
    type = lib.types.enum [
      "desktop"
      "laptop"
      "pi"
      "server"
    ];
    description = "The hardware class this host runs on; every host must pick exactly one.";
  };
}
