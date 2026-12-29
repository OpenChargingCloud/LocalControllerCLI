# AGENTS.md — LocalControllerCLI

Guidelines for AI coding agents working in this repository. What the software
does is in [README.md](README.md), setup and coding style in
[CONTRIBUTING.md](CONTRIBUTING.md); this file holds what is easy to get wrong.

## 1. What this repository is

The command line of an EV charging **Local Controller**, the box between a CSMS
above and the charging stations below. It is deliberately thin: `Program.cs`,
its tests, the CI/release workflows, the deployment docs - and the exact
combination of libraries it is built from, pinned as submodules in `libs/`.

| Looking for | Look in |
|---|---|
| The controller itself, its JSON API, its web interface, its tests | `libs/LocalController` |
| What every node shares: switches, prompt, SSH server, accounts, certificate store, DNS, NTS, shared web pages | `libs/WWCP_Node` |
| OCPP 1.6 / 2.1, the station port, the connections to the CSMS, messages held back | `libs/WWCP_OCPP` (`WWCP_OCPP_Node/Serving`, `.../Connecting`) |
| HTTP, WebSocket, TLS, DNS, SSH | `libs/Hermod` |
| Network Time Security | `libs/Norn` |
| OpenADR 3, the grid operator's limits | `libs/WWCP_OpenADR` |

**Fix a defect where it is, not here.** A workaround in `LocalControllerCLI/`
for something a library does wrong is the wrong change. A submodule with an
`AGENTS.md` of its own is governed by that one.

`LocalControllerCLI/PKISetup.cs` is the former bench script. It is kept for
reference and excluded from the build: do not refactor or "repair" it.

## 2. Build

.NET 11 SDK and Node.js 22.15 or newer; on Windows with `core.longpaths` on.

```sh
git submodule update --init --recursive
dotnet build LocalControllerCLI.slnx --configuration Release
```

- The build runs `npm ci` and webpack and embeds the web interface into the
  assembly. `-p:SkipFrontendBuild=true` skips that and reuses `dist/`.
- `Directory.Build.props` stamps every assembly with its commit, and with
  `-dirty` when `git status` reports anything at all, **untracked files
  included**. Put scratch files and logs outside the working tree.
- `updateAndBuild.sh --latest` moves every submodule to the tip of its master.
  Do not use it for a change that is about something else.

## 3. Tests

The gate is `.github/workflows/ci.yml`, on Windows and in a Debian 13 container.
Run the same steps after a Release build:

```sh
dotnet test libs/LocalController/LocalControllerTests/LocalControllerTests.csproj --configuration Release --no-build
dotnet test LocalControllerCLITests/LocalControllerCLITests.csproj --configuration Release --no-build
(cd libs/LocalController/LocalController/Frontend && npm run typecheck && npm run typecheck:test && npm test)
(cd libs/WWCP_Node/Frontend && npm ci --ignore-scripts && npm run typecheck && npm run typecheck:test && npm test)
bash scripts/smoke-test.sh    # Linux: does it start and answer?
```

- **`--no-build` tests the last build that succeeded.** After a failed build it
  is green for the old code, or runs nothing. Check the build's result first.
- **A fix comes with a test that is red without it.** Take the fix out, see the
  test fail for the expected reason, put it back.
- **No test talks to the network.** Time synchronisation is switched off or
  pointed at a closed port on `127.0.0.1`.
- Build controllers with `TestControllers`, and let the test kit choose ports
  rather than writing a number down: suites run side by side.
- Await NUnit's asynchronous asserts; one that is not awaited passes silently.
- Do not assert on the text of an operating system error: it is localised.
- The web interface is tested in two frontends: the shared pages are
  WWCP_Node's, and the controller's own `npm test` does not run their tests.
- Report what was run and on which platform. A suite that was not run was not
  green.

The libraries' own suites run in `nightly.yml`, at the pinned commits.

## 4. Submodule pins

A pin is a statement that this combination was tested.

- Pin only commits that are on the library's `master` and pushed to all of its
  remotes; anything else breaks every clone and the CI with "not our ref".
- Commit exactly the commits that were built and tested. If a library's
  `master` moves meanwhile, the tested commit is still the one to pin.
- Fetch right before committing. If `origin/master` moved a pin since the tests
  ran, stop and test again: committing would silently take that pin back.
- Stage each `libs/<name>` by name, and leave the others alone.
- A new library needs an entry in `.gitmodules` **and** in
  `LocalControllerCLI.slnx`.
- `libs/COSE.NET` carries a nested MetrologicalCBOR.NET. The build uses
  `libs/MetrologicalCBOR.NET` instead, see `Directory.Build.props`; leave the
  nested one alone.

## 5. Security

- **Never commit runtime state or credentials.** A controller writes its
  accounts, keys, certificates, connections, buffered charging sessions and
  configuration beside the solution. `.gitignore` lists them all, with reasons;
  whatever new file a controller writes belongs there too.
- **The first start prints the password of `root`, and possibly an SSH private
  key, once.** Do not copy a controller's console output into an answer, an
  issue, a commit or a CI log without removing them.
- Files holding secrets or personal data are readable by their owner alone:
  use WWCP_Node's `OwnerOnly`, and add the file to `OwnerOnlyStoreTests`.
- No secret as a command line switch: every user of the machine can list it.
- The schemas of ISO 15118 are ISO's. Never commit or publish them; nothing in
  this solution needs them.
- Report vulnerabilities as [SECURITY.md](SECURITY.md) says, not in public.

## 6. Dependencies

- The frontends stay on **TypeScript 6.x** until the maintainer decides
  otherwise. TypeScript 7 needs ts-loader 10, and WWCP_Node's frontend is
  bundled by the other kinds of node as well.
- `@types/node` follows the Node.js version the CI uses, not the newest.

## 7. Style

- C#: block-scoped namespaces, `#region` per member, BCL type names (`String`,
  `Boolean`, `UInt32`), aligned declarations, nullable reference types, the
  AGPL header at the top of every file. Match the file you are in.
- Comments say why, not what.
- Code, comments, documentation, log and commit messages are in **English**.
  Talk to the maintainer in **German** unless asked otherwise.
- `*.sh` and the systemd units keep LF line endings.
- A change of behaviour changes `README.md` or `docs/` with it.

## 8. Git

- Commit and push only when the maintainer asks for it.
- Sign commits (`git commit -S`), name the paths explicitly, and never use
  `git add -A`, `--no-verify` or `--no-gpg-sign`.
- Commit messages begin with `LocalControllerCLI: ` and say what changed for
  whoever runs it. For a pin, name the library and its short commit.
- Push to all three remotes, in this order, and check each one's result:
  1. `origin` — `git@github.com:OpenChargingCloud/LocalControllerCLI.git`
  2. `git1` — `ssh://git@git1.graphdefined.com:5001/OpenChargingCloud/LocalControllerCLI.git`
  3. `git2` — `ssh://git@git2.graphdefined.com:5002/OpenChargingCloud/LocalControllerCLI.git`
- Other people and agents may be working in the same checkout or in a library.
  Do not discard, stash or commit changes that are not yours.
