# Release Roku V2

Use a clean recursive checkout, the .NET 10 SDK, SDK 30 ManifestUtil, ILRepack and the DevTools console. Build the reviewed source using `RokuCrestronDriverV2/Build-Package.ps1`. Keep the dependency-notice receipt and verify the package against the merge inputs.

Compile the reviewed source, review the source-built dependency digests against the notice inventory, then package the retained build outputs with -NoBuild. The staging script checks driver-distributions.json before accepting a public build.

Update the delivery manifest with the exact raw package and notices hashes. Run `build/Stage-Beta.ps1` on that package and use the exact outputs for the GitHub prerelease. Run `RokuCrestronDriverV2.yml` with the release version and source commit to verify the uploaded assets before publishing to NuGet.
