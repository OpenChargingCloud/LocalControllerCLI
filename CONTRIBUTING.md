# Contributing to LocalControllerCLI

Thank you for helping improve `LocalControllerCLI` and the OpenChargingCloud
stack.

## Where a change belongs

This repository is the command-line entry point, the pinned submodule
combination, the CI/release workflows, and the deployment documentation for the
EV Charging Local Controller. Most of the actual functionality lives in the
submodules under `libs/`:

| Area | Repository |
|---|---|
| Local Controller backend, OpenADR VEN, web UI | [OpenChargingCloud/LocalController](https://github.com/OpenChargingCloud/LocalController) (`libs/LocalController`) |
| Shared node runtime (CLI, SSH server, DNS, NTS, systemd, accounts) | [OpenChargingCloud/WWCP_Node](https://github.com/OpenChargingCloud/WWCP_Node) (`libs/WWCP_Node`) |
| OCPP 1.6 / 2.1 protocols and shared OCPP node layer | [OpenChargingCloud/WWCP_OCPP](https://github.com/OpenChargingCloud/WWCP_OCPP) (`libs/WWCP_OCPP`) |
| Networking, HTTP/WebSocket, TLS, DNS, SSH, ACME | [Vanaheimr/Hermod](https://github.com/Vanaheimr/Hermod) (`libs/Hermod`) |
| Network Time Security (NTS) | [Vanaheimr/Norn](https://github.com/Vanaheimr/Norn) (`libs/Norn`) |
| OpenADR 3 data structures | [OpenChargingCloud/WWCP_OpenADR](https://github.com/OpenChargingCloud/WWCP_OpenADR) (`libs/WWCP_OpenADR`) |

If your fix or feature belongs to one of those libraries, please open the pull
request in that library's repository first; `LocalControllerCLI` advances its
submodule gitlinks once the upstream change is tested.

## Development setup

Prerequisites:
- **.NET 11 SDK**
- **Node.js 22.15 or newer** (24.x is used in CI)
- **Git** — on Windows, enable long paths before cloning:

```sh
git config --global core.longpaths true
git clone --recurse-submodules https://github.com/OpenChargingCloud/LocalControllerCLI.git
```

Build the solution (this also builds and embeds the web interface):

```sh
dotnet build LocalControllerCLI.slnx --configuration Release
```

For backend-only iteration when `libs/LocalController/LocalController/Frontend/dist`
already exists, you can skip the frontend step with
`-p:SkipFrontendBuild=true`.

## Running the tests

Before opening a pull request, run the same checks as the CI gate:

```sh
# Local controller and CLI tests
dotnet test libs/LocalController/LocalControllerTests/LocalControllerTests.csproj --configuration Release --no-build
dotnet test LocalControllerCLITests/LocalControllerCLITests.csproj --configuration Release --no-build

# Local controller web interface
(cd libs/LocalController/LocalController/Frontend && npm run typecheck && npm run typecheck:test && npm test)

# Shared WWCP_Node web pages
(cd libs/WWCP_Node/Frontend && npm ci --ignore-scripts && npm run typecheck && npm run typecheck:test && npm test)
```

On Linux, you can also run the startup smoke test directly:

```sh
bash scripts/smoke-test.sh
```

Never commit runtime state or credentials (`configuration.json`, `accounts/`,
`certificates/`, `ssh/`, `connections/`, `websocket-logins.json`,
`openadr-credentials.json`, `logs/`). `Directory.Build.props` stamps every
assembly from `git status --porcelain`, so any stray file in the working tree
also marks builds as `-dirty`.

## Coding style

This repository follows the style of the other GraphDefined / OpenChargingCloud
.NET projects:

- Block-scoped namespaces and `#region` sections
- BCL type names (`Byte`, `String`, `Boolean`, `Int32`, `UInt32`, ...)
- Aligned declarations and assignments
- Nullable reference types enabled (`<Nullable>enable</Nullable>`)
- The AGPL-3.0 license header at the top of every C# source file
- LF line endings for shell scripts (`*.sh`) and systemd unit files (enforced by `.gitattributes`)

## Submitting pull requests

1. Fork the repository and create a topic branch from `master`.
2. Keep pull requests focused and include tests for behavioural changes.
3. Reference the related issue number in your commit or PR description
   (e.g. `Fixes #42`) and update `README.md` or `docs/` where behaviour or
   configuration changed.
4. Ensure all CI legs (`windows-latest` and `debian-13-container`) pass.

## License and Contributor License Agreement

This project is licensed under the **GNU Affero General Public License v3.0
(AGPL-3.0)** — see [LICENSE](LICENSE).

We ask contributors to sign the GraphDefined Contributor License Agreement
(CLA) so that contributions remain cleanly licensed under AGPL-3.0. Please
contact [github@graphdefined.com](mailto:github@graphdefined.com) if you need a
copy of the CLA.

## Security issues

Do not open a public pull request for an undisclosed security vulnerability.
See [SECURITY.md](SECURITY.md) for how to report security issues privately.
