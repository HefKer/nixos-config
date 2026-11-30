{
  config,
  lib,
  ...
}:
{
  config = lib.mkIf (config.custom.platform == "desktop") {
    # amdgpu loads in the initrd, so the boot console is at native resolution from the start.
    hardware.amdgpu.initrd.enable = true;

    # Weston, SDDM's default greeter compositor, aborts on the RX 9070 XT: amdgpu lists the linear format modifier twice (`drm_info`) up to kernel 6.18, fixed by 7.3.
    services.displayManager.sddm.wayland.compositor = "kwin";
  };
}
