{
  lib,
  buildDotnetGlobalTool,
  dotnetCorePackages,
  libsecret,
}:
buildDotnetGlobalTool {
  pname = "pac";
  nugetName = "Microsoft.PowerApps.CLI.Tool";
  version = "2.16.1";
  nugetHash = "sha256-BBWGEeJ+CCN+I5NWL916zY1JMWvXpttnJVHv+UIq+VI=";

  dotnet-sdk = dotnetCorePackages.sdk_10_0;
  # pac.runtimeconfig.json asks for Microsoft.AspNetCore.App as well as NETCore.App
  dotnet-runtime = dotnetCorePackages.aspnetcore_10_0;

  # MSAL dlopens libsecret to keep tokens in the keyring; without it they are cached in plaintext
  runtimeDeps = [ libsecret ];

  # telemetry is on by default
  makeWrapperArgs = [
    "--set-default"
    "PP_TOOLS_TELEMETRY_OPTOUT"
    "1"
  ];

  meta = {
    description = "Microsoft Power Platform CLI";
    homepage = "https://learn.microsoft.com/en-us/power-platform/developer/cli/introduction";
    license = lib.licenses.unfree;
    mainProgram = "pac";
    platforms = [ "x86_64-linux" ];
  };
}
