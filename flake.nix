{
  description = "Build environment for the Horses of Hoofprint Bay mods";

  inputs.nixpkgs.url = "https://flakehub.com/f/NixOS/nixpkgs/0.2605";

  outputs =
    { nixpkgs, ... }:
    let
      forAllSystems = nixpkgs.lib.genAttrs [
        "aarch64-darwin"
        "x86_64-linux"
      ];
    in
    {
      devShells = forAllSystems (system: {
        default = nixpkgs.legacyPackages.${system}.mkShellNoCC {
          packages = [
            nixpkgs.legacyPackages.${system}.dotnetCorePackages.sdk_10_0-bin
            nixpkgs.legacyPackages.${system}.python3
          ];
        };
      });
    };
}
