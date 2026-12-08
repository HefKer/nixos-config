{
  lib,
  buildGoModule,
  fetchFromGitHub,
}:
buildGoModule rec {
  pname = "skillshare";
  version = "0.37.1";

  src = fetchFromGitHub {
    owner = "runkids";
    repo = "skillshare";
    rev = "v${version}";
    hash = "sha256-bjpSZUqmmME9KItYhQHGpjwwtXQraU9bjk2pvaDXSwc=";
  };

  vendorHash = "sha256-5iibokVMQSfNcy2TlS2tQlGYFk4jZihpwOuvraKIw5w=";
  subPackages = [ "cmd/skillshare" ];
  ldflags = [
    "-s"
    "-w"
    "-X main.version=${version}"
  ];
  # tests shell out to git / hit the network, which the build sandbox blocks
  doCheck = false;

  meta = {
    description = "Sync skills, agents and rules across AI CLI tools";
    homepage = "https://github.com/runkids/skillshare";
    license = lib.licenses.mit;
    mainProgram = "skillshare";
  };
}
