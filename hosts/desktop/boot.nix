{
  boot.loader = {
    systemd-boot.enable = false;

    grub = {
      enable = true;
      devices = [ "nodev" ];
      efiSupport = true;
      # Installed at the ESP's fallback path, which any firmware boots; toggling it takes `nixos-rebuild boot --install-bootloader`, as a rebuild alone does not rerun grub-install.
      efiInstallAsRemovable = true;
      useOSProber = false;
      extraEntries = ''
        # The ESP of the 850 PRO, the SATA SSD holding Windows.
        menuentry "Windows" {
          insmod part_gpt
          insmod fat
          insmod search_fs_uuid
          insmod chain
          sleep 5
          search --no-floppy --fs-uuid --set=root 7644-91BB
          chainloader /EFI/Microsoft/Boot/bootmgfw.efi
        }
      '';
    };
  };
}
