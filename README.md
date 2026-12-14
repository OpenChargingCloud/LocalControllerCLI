# Local Controller

![The EV charging test environment, the local controller (LC) highlighted](docs/EVChargingTestEnvironment.svg)

[![CI](https://github.com/OpenChargingCloud/LocalControllerCLI/actions/workflows/ci.yml/badge.svg)](https://github.com/OpenChargingCloud/LocalControllerCLI/actions/workflows/ci.yml)
[![Nightly](https://github.com/OpenChargingCloud/LocalControllerCLI/actions/workflows/nightly.yml/badge.svg)](https://github.com/OpenChargingCloud/LocalControllerCLI/actions/workflows/nightly.yml)

This software implements an EV Charging Local Controller: the box between a
CSMS above and the charging stations below, with a web interface in front of
it. What it is and what it can be told lives in
[libs/LocalController](libs/LocalController); this repository is the command
line that starts it and the submodules it is built from.


### Getting it

The libraries it is built from are submodules, so they have to come along:

```
git clone --recurse-submodules <this repository>
```

If you already cloned it without them:

```
git submodule update --init --recursive
```

They are fetched from GitHub over https, so nothing but git is needed - no
account, no key.

**On Windows**, turn long paths on first:

```
git config --global core.longpaths true
```

The deepest file in the submodules is well over 140 characters below the clone
root, so under the classic 260-character limit the root has little room to live
in. `D:\src\LocalController` is fine; a checkout somewhere below
`C:\Users\<you>\AppData\Local\Temp\...` is not, and the clone fails halfway
through a submodule with `Filename too long` rather than at the start.
Per clone instead of globally: `git clone -c core.longpaths=true ...`.


### Building and running it

```
dotnet build LocalControllerCLI.slnx
dotnet run --project LocalControllerCLI
```

The build needs the .NET 11 SDK and Node.js 22.15 or newer: the web interface
is built by npm and embedded into the assembly, so the controller is one thing
to deploy.

Nothing has to be installed globally beside those two, and nothing has to be
fetched by hand first. The TypeScript and SASS compilers the libraries pin are
installed by `npm ci` on the first build, and the OCPP stylesheets are compiled
by the build. The ISO 15118 repository is a submodule here, but nothing in this
solution builds any of it, so ISO's schemas are not needed.

At the first start there are no accounts, so the controller makes one up for
the user `root`, keeps it under `accounts/` beside the solution and prints the
password once. Signing in happens at Hermod's HTTPExt API, mounted under
`/ext`. Then open http://127.0.0.1:2350/ and sign in.

**Recommended for the first start: give `root` your own SSH key** with it, so
that you can type at the controller over SSH from the start - see
[Typing at it over SSH](#typing-at-it-over-ssh):

```
dotnet run --project LocalControllerCLI -- --authorize-ssh-key root=C:\Users\you\.ssh\id_ed25519.pub
```

Without it, the first start makes up a key pair for `root` and prints its
private key once, below the password.

`dotnet run --project LocalControllerCLI -- --help` lists the rest: `--port`,
`--any`, `--accounts <dir>`, `--frontend <dir>`, `--config <file>`,
`--verbose`, `--quiet`, `--no-trace`, `--log-file <dir>`, `--no-log-file`,
and the certificate store's `--certificates <dir>`,
`--import-certificate <kind>=<file>`, `--certificate-password <pw>` and
`--list-certificates`. They are every node's switches, read by WWCP_Node, as
is what the console says once the controller is up.

Beyond the loopback, plain HTTP puts the password, API keys and session cookie
on the network in the clear, and the controller says so loudly: `--https` with
the store's TLS server identity, or `--https-cert` with `--https-key` and
certbot's PEM files, serves HTTPS instead, `--redirect-port` beside it, and
`--trusted-proxy` believes the reverse proxy in front that does it - as the
configuration file's `web` section does, see
[LocalController's README](https://github.com/OpenChargingCloud/LocalController#who-may-open-it).


### Running it as a service

On a Linux machine with systemd, the local controller runs as a service: built
and published once, started at boot, restarted after a crash, with its console
in the journal and its command line served over SSH. `--systemd-unit` writes
the unit, `--systemd-socket` a socket unit that holds its ports.
[docs/systemd.md](docs/systemd.md) walks through the install step by step:
- publishing
- the SSH key for `root`
- the units
- the first start, and how to reach the controller
- reloading, updating and removing it
- what the journal says when something is wrong


### The log

Everything that happens is written three times over, because the three answer
different questions. The **console** shows what is going on to whoever is
watching, at the level `--verbose` and `--quiet` choose. The **Logs** page
keeps the last two thousand entries for whoever asks, and loses them when the
process ends. And `logs/` beside the solution keeps one file per day, every
entry down to the debug ones, for the afternoon somebody asks what happened
last night - `--log-file <dir>` puts it elsewhere, `--no-log-file` leaves it
out, and nothing in it is ever deleted.

The days are UTC days, as the timestamps in the files are. A file that cannot
be written is said once on the console rather than once per entry, every entry
after that is tried again, and the first one that makes it is preceded by a
line saying how many are missing.


### Typing at it

Once it is up, the console is a prompt rather than a place that only scrolls:

```
LocalController> syncNTS
succeeded after 1648 ms: 4 of 4 server(s) answered (2 required), offset +989.4 ms, spread 1.9 ms
  ptbtime1.ptb.de  +988.8 ms, round trip 56.2 ms, key exchange new
  ptbtime2.ptb.de  +989.8 ms, round trip 56.3 ms, key exchange new
  ptbtime3.ptb.de  +988.9 ms, round trip 56.3 ms, key exchange new
  ptbtime4.ptb.de  +990.7 ms, round trip 56.2 ms, key exchange new
```

`help` lists what can be typed, `quit` leaves, **Tab** completes and **↑**
walks back through what was typed before. `syncNTS` is **Sync now** on the
**NTS** page, typed: the same group of time servers is asked - the legal one,
unless `syncNTS <group>` names another of the groups `listNTSGroups` lists -
the same entries go into the log, and the same result is left behind for the
page and the overview to show. The one entry that differs says who asked -
the page names the account that pressed the button, the prompt says it was
somebody at the command line. Neither of them steps the clock.

The log keeps writing while you type, from whichever thread did the thing it is
reporting, and your half-typed line survives it: the line is taken off the
screen, the entry is written whole, and the line comes back with the cursor
where it was.

Where there is no terminal - from a script, under a service manager, in CI, or
with the output going into a file or through `| tee` - there is no prompt, and
the controller runs until it is stopped, exactly as it did before.


### Typing at it over SSH

The same prompt is served over SSH, on port 22350 — twenty thousand above the
web interface's — and on the addresses the web interface listens on: the
loopback, or every address with `--any`. Nothing else is: no shell of the
machine, no tunnels, and no files but the log files over SFTP (below).
`--ssh-port` moves it, `--no-ssh` switches it off.

Whoever signs in is an account of the local controller, under its name, with a
key of its own. The first start makes `root`; give it your public key with
that very start - the way recommended:

```
dotnet run --project LocalControllerCLI -- --authorize-ssh-key root=C:\Users\you\.ssh\id_ed25519.pub
```

The private key then stays on your machine, and no console ever shows it.
A first start without `--authorize-ssh-key root=...` makes up a key pair for
`root` instead and prints its private key once, below the password in the
first-start box: save the lines from `-----BEGIN OPENSSH PRIVATE KEY-----` to
the END line as a file only you can read, and sign in with
`ssh -i <file> -p 22350 root@127.0.0.1`, or import the file in PuTTYgen for
PuTTY. Like the password it is kept nowhere - but a console may be kept, by a
service's journal or a redirected output; replace it with your own key and
take it out. `--authorize-ssh-key` also works at any later start.

An OpenSSH `.pub` goes in as it is, and so does what PuTTYgen saves with *Save
public key*. The key is kept with the account, beside its password, and the
`sshKeys` command manages it - at the console, or over SSH for the account
signed in:

```
sshKeys root
sshKeys root add ssh-ed25519 AAAA... you@laptop
sshKeys root remove SHA256:abc
```

`remove` takes the fingerprint `sshKeys` lists, or enough of its beginning, and
locks that key out at once. `apiKeys` does the same for the account's API keys,
and with `from 192.0.2.7,2001:db8::7` binds a new one to the addresses it may be
used from. A key is shown once, in the answer to `apiKeys add`; the controller
keeps only its SHA-256, and lists and logs a key by its first six characters and
the beginning of its hash. Keys and sign-ins made before it kept them so are not
taken any more: make the keys again, and sign in again. Then:

```
ssh -p 22350 root@127.0.0.1
```

or, in PuTTY, host `127.0.0.1`, port `22350`, *Connection → Data → Auto-login
username* `root`, and the private key under *Connection → SSH → Auth →
Credentials*. The first time, PuTTY asks whether to trust the local
controller's host key: the banner prints its fingerprint under `SSH`, to
compare it with.

Everything works as at the console — Tab, the history, the log above the line
being typed — with three differences. `quit`, `exit` and Ctrl+D leave the
session, and the local controller keeps running. The account may do what its
roles let it do on the web interface, and the log names it: "'root' at the
command line over SSH asked this local controller to synchronise its time.",
tagged `cli` and `ssh`. And the session's log starts at the console's level and
is its own: `log debug` shows everything here, `log off` nothing, for this
session alone. `who` says who else is signed in.

The same server serves the log files over SFTP, unless `"ssh": { "sftp": false
}` in `configuration.json` or the switch on the **SSH server** page says
otherwise. Switching it does not start the server anew - the next session is
served or refused, and switching it off ends the SFTP sessions that are open.
The controller's start says which: "SFTP is served as well: /logs,
/logs/metrological." or "SFTP is not (ssh.sftp)." Two
folders are shown, `/logs` with the day's files and `/logs/metrological` with
the metrological log and its `signing-key.pub.pem` - never the private key -
to whoever may read the **Logs** page, and nobody writes, removes or renames
anything in them, `root` included. WinSCP, FileZilla or `sftp -P 22350
root@127.0.0.1` sign in with the same key, and the log says who downloaded
which file.


### Charging stations over SSH

The charging stations may speak OCPP over the same SSH server, where
`"webSocketServer": { "ssh": { "enabled": true } }` in `configuration.json` or the
switch on the **Charging stations** page says so - what lets a station in is in
the [LocalController's README](libs/LocalController/README.md). The banner
then has two more lines under `stations`, with where they connect; the host
key they pin is the one under `SSH`:

```
  stations       ws://0.0.0.0:2351 (unencrypted), 1 login(s)
                 ssh://127.0.0.1:22350
                 subsystem ocpp@open.charging.cloud, 1 with an SSH key
```

The address is the SSH server's own - the loopback, unless `--any` - or the
first name in `reachableAs`, where the stations are told one.

Each station signs in with a key of its own, given under **Logins and
groups** or with `stationKeys` - at the console, or over SSH by an account
that may change the charging stations on the web interface:

```
stationKeys
stationKeys CS001
stationKeys CS001 add ssh-ed25519 AAAA... cs001
stationKeys CS001 remove SHA256:abc
```

A station not listed yet is added by `add`, in the default group. `remove`
takes the fingerprint `stationKeys` lists, or enough of its beginning, and
ends the session that key opened at once. Where a key cannot let its station
in - the station or its group switched off, a group that takes no SSH keys,
OCPP over SSH switched off - the answer says so beside it.

The whole way from both ends, step by step - with the options of a key, the
settings and what to look at when a station does not connect - is in
[Charging stations over SSH: a walk-through](docs/Charging-stations-over-SSH.md).


### The grid operator's limits

The grid operator the charging pool is connected behind may limit how much it
draws from the grid, or feeds into it, over OpenADR 3 - from a GridOperatorCLI,
for instance. Its `localControllers add` prints what this controller signs in
with, once:

```
  token URL      https://grid.example/openadr3/auth/token
  client ID      lc-paradies
  client secret  ...
```

Save those lines as a file, and take them in at the console:

```
LocalController> openADR import C:\Users\you\lc-paradies.txt
This local controller signs in at the OpenADR VTN at https://grid.example/openadr3/ as 'lc-paradies' now; the secret is in ...\openadr-credentials.json.
The VTN answered: 1 limit(s) not over; now: draw at most 44 kW.
```

and delete the file. The VTN URL and the client ID go into the `openADR`
section of `configuration.json`; the secret goes into `openadr-credentials.json`
beside it, readable by its owner alone, and never onto a command line - not as
a switch of the program, which every user of the machine can list, nor typed at
the prompt, whose lines are kept. `import` is the console's alone, as it reads a
file of this machine; the JSON API takes the secret as well, see
[LocalController's README](libs/LocalController/README.md).

From then on the controller asks the VTN every 30 seconds, and the banner says
so under `grid`. `openADR` shows the connection - where, as whom, signed in
until when, when it was last asked, what went wrong - `openADR limits` the
limits that are not over and which of them holds now, `openADR poll` asks at
once, and `openADR off` and `openADR on` stop and start asking. Each event is
reported on to the grid operator once. The limits are shown and logged; they
are not yet passed on to the charging stations.


### Your participation

This software is Open Source under the **Affero GPL 3.0 license**.
We appreciate your participation in this ongoing project, and your help to
improve it and the e-mobility ICT in general. If you find bugs, want to
request a feature or send us a pull request, feel free to use the normal
GitHub features to do so — see [CONTRIBUTING.md](CONTRIBUTING.md) for the
setup, coding style and Contributor License Agreement, and
[SECURITY.md](SECURITY.md) for reporting security vulnerabilities privately.
