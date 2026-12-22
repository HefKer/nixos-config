{
  # Runs aarch64 binaries through QEMU, so this machine builds the Pi's SD image and its rebuilds.
  boot.binfmt.emulatedSystems = [ "aarch64-linux" ];
}
