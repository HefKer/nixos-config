{
  config,
  lib,
  ...
}:
{
  config = lib.mkIf (config.custom.platform == "desktop") {
    # amdgpu loads in the initrd, so the boot console is at native resolution from the start.
    hardware.amdgpu.initrd.enable = true;
  };
}
