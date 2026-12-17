# Testing and releasing

## Test a build

1. Use a clean x64 Windows test account. Run `build.cmd` from the project root. This compiles the tray app and runs its offline tests before packaging the MSI.
2. In Windows PowerShell, run `.\tests\Check-Installer.ps1`. The test temporarily registers the per-user product, installs to temporary paths, checks the shortcut target and executable hash, runs the installed self-test and removes the product.
3. On a clean test account, repeat with `.\tests\Check-Installer.ps1 -UseDefaultPaths` to test the standard locations. These checks refuse an existing installation or conflicting shortcut.
4. For a headset test, start the helper with SteamVR closed. Verify that it does not start SteamVR. Start a supported simulator in VR, check the dashboard dismisses, then switch to an unrelated VR app and check the dashboard stays open. Turn the helper off and check the dashboard stays open in the simulator. Test a restart as well.
5. Sign production builds before packaging or hashing them. The initial preview is unsigned. Label results accurately and list any untested configurations.

## Prepare a GitHub release

Create a dedicated repository and upload the contents of this source directory at its root. Keep the source tree separate from the downloadable Windows archive. Leave out `out`, user logs, personal settings and SteamVR binaries.

- For preview 0.1.0, create a draft release with tag `v0.1.0` at the matching commit. Use [the release notes](RELEASE-NOTES.md).
- Attach the tested **SteamVR-Sim-Mode-0.1.0-x64.zip** with its installer, instructions and checksum. The automatically generated source ZIP has no installer.
- To prepare an archive from a new build, put the MSI, its matching `.msi.sha256` and `INSTALL.txt` together in the root of a fresh ZIP. A rebuilt MSI gets a fresh package ID. Always use its own checksum.
- Review repository visibility, distribution terms and the release assets before publishing. Mark an unverified headset build as a pre-release.

For later versions update the project version, MSI product code, executable version and test identifiers together. Keep the upgrade code stable. This preview does not implement automatic upgrades.
