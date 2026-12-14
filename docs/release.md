# Windows release procedure

## Local verification

1. Use a clean Git checkout on Windows x64 with PowerShell 7. Install the official .NET SDK version in [the release pin](../tools/release/global.json) and Python 3.12. Make sure `dotnet --version` in the checkout matches that SDK for release tests. The hosted workflow copies the pin to its disposable checkout root. The packager selects it inside a fresh export. Run the [synthetic and local regression checks](beta.md#verification-procedure).
2. Run the commands below in PowerShell from the repository root. Use two fresh folders outside the checkout. The build exports the committed tree, restores the x64 lock files, embeds the Git commit in the product version and creates the ZIP in a fixed order with the commit timestamp.
3. Compare both checksums, inspect the archive and scan the ZIP and extracted directory. Test the extracted program with a fresh named profile. Confirm existing personal files remain unchanged. Check the release notes for the right version and checksum.

```powershell
$test = Join-Path $env:TEMP ([guid]::NewGuid().ToString('N'))
./tools/Build-Windows.ps1 -Destination "$test/first"
./tools/Build-Windows.ps1 -Destination "$test/second"
$one = (Get-ChildItem "$test/first/*.zip").FullName
$two = (Get-ChildItem "$test/second/*.zip").FullName
if ((Get-FileHash $one).Hash -ne (Get-FileHash $two).Hash) { throw 'Builds differ.' }
```

For an intentional dependency update, review direct and transitive changes in the project files and both `packages.win-x64.lock.json` files. To regenerate them with the pinned SDK, from the root run `dotnet restore Desktop/WarbandChronicle.csproj -r win-x64 --use-lock-file --force-evaluate -p:NuGetLockFilePath=packages.win-x64.lock.json -p:SelfContained=true -p:PublishSingleFile=true --source https://api.nuget.org/v3/index.json`. Rerun the tests and double build. Check action pins and the Windows runner image when updating the release toolchain.

## GitHub Actions and approval

[Verify Windows release](../.github/workflows/windows-release.yml) runs by manual dispatch. It tests synthetic inputs, builds twice and retains the ZIP and checksum as a workflow artifact for seven days. It cannot create a GitHub Release or write repository contents. The workflow must be on the default branch before dispatch. Only the Windows ZIP inside the workflow artifact is intended for players.

Before requesting provenance, configure a protected version tag rule and a `release-approval` environment with required reviewers and a restricted tag deployment policy. Verify these protections in repository settings. An environment name in YAML alone does not enforce an approval. Verify the source revision is on main and the tag matches the version in Directory.Build.props, for example `v0.9.0-beta.4`.

**Only after authorization**, dispatch from the protected tag and select the attestation option. This requests a public provenance record. The separate job gets the exact verified ZIP digest and runs no repository scripts. The GitHub record associates a workflow and commit with the ZIP. It does not sign the Windows executable. Leave the option off for dry runs.

After an approved workflow run, compare the downloaded inner ZIP against the reviewed local SHA-256. Investigate any difference before release. For an attested build, use GitHub CLI verification from the folder with the ZIP.

```powershell
gh attestation verify WarbandChronicle-0.9.0-beta.4-win-x64.zip --repo rraattiii/WARBAND-CHRONICLE --signer-workflow rraattiii/WARBAND-CHRONICLE/.github/workflows/windows-release.yml
```

Check the reported source revision, workflow and tag. Attach the verified inner ZIP and matching checksum file to the draft release after approval. Keep source archives distinct from the Windows download. Confirm the published bytes before updating any website links. A change to the source commit, signing status or package contents requires a fresh build, hash and review.

See [GitHub artifact attestations](https://docs.github.com/en/actions/concepts/security/artifact-attestations) and [immutable releases](https://docs.github.com/en/code-security/concepts/supply-chain-security/immutable-releases).
