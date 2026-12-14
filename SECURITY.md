# Security Policy

We take security very seriously. The EV Charging Local Controller sits between
a CSMS, charging stations, and optionally a grid operator's OpenADR VTN, and
holds TLS identities, SSH keys, station logins, and metrological logs. We
continuously review the codebase and its dependencies for security issues and
provide fixes promptly.

## Supported Versions

Security fixes are applied on the `master` branch and released from the latest
tagged release. Please keep your installation and pinned submodules up to date.

## Reporting a Vulnerability

Please **do not** report sensitive security vulnerabilities in public issues
before a fix is available.

Instead, report vulnerabilities through one of these channels:

1. **GitHub Security Advisories** (preferred): use the *"Report a vulnerability"*
   button in the **Security** tab of this repository to open a private report.
2. **Email**: send your report to
   [github@graphdefined.com](mailto:github@graphdefined.com).

When reporting an issue, please include as much of the following as you can:
- The commit SHA or release tag (from the controller's startup banner under `built from`)
- The affected component (e.g. web interface, HTTPExt API, SSH/SFTP server, OCPP station port, CSMS uplink, OpenADR VEN, or one of the submodules)
- Steps to reproduce or a minimal proof of concept
- Your assessment of the impact

## Scope & Submodules

If the vulnerability originates in one of the underlying libraries
(`Hermod`, `WWCP_Node`, `WWCP_OCPP`, `LocalController`, `Norn`, `Styx`,
`ChargyCore.NET`, `WWCP_OpenADR`), you may still report it here — we coordinate
fixes across the stack and update the pinned submodules in `LocalControllerCLI`.

## Operational Security Notes

- Do not expose the web interface over plain HTTP beyond `127.0.0.1`: use
  `--https` / `--https-cert` + `--https-key` or a TLS-terminating reverse proxy
  with `--trusted-proxy`.
- On Linux, run the controller under the hardened systemd unit described in
  [docs/systemd.md](docs/systemd.md) (`DynamicUser=yes`, `ProtectSystem=strict`,
  `StateDirectoryMode=0700`) and bring your own SSH public key at first start
  (`--authorize-ssh-key root=...`).
- Protect runtime credential files (`accounts/`, `certificates/`, `ssh/`,
  `connections/`, `websocket-logins.json`, `openadr-credentials.json`) with
  owner-only permissions.
