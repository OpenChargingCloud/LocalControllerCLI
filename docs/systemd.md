# Running the local controller under systemd

How to install the local controller as a systemd service on a Linux machine:
published once, started at boot, restarted after a crash, stopped with the
machine, its console in the journal, and its command line served over SSH.

What the controller does when systemd starts it is what every node of
WWCP_Node does, and is explained under "Running under systemd" in
[`libs/WWCP_Node/README.md`](../libs/WWCP_Node/README.md). In short:

- **No prompt at the console.** Its command line is served over SSH alone.
- **`Type=notify`.** `systemctl start` returns once the controller listens,
  not merely once the process exists, and `systemctl status` shows where.
- **Its files where systemd made room for them.** What it keeps is in
  `/var/lib/localcontrollercli`, its log files in `/var/log/localcontrollercli`.
  Nothing is written below the program.
- **Its ports held by systemd**, if you want: with a socket unit, systemd binds
  them and hands them over at the start (step 4).

[localcontrollercli.service](localcontrollercli.service) and
[localcontrollercli.socket](localcontrollercli.socket) in this directory are
what `--systemd-unit` and `--systemd-socket` write without further switches.

Tried on Debian 13 with systemd 257, in a container and in WSL:
- every step below, with and without the socket unit
- the station port on a socket of systemd's
- a start through the socket while the service was stopped
- a restart after a crash, and a configuration it refuses


## What you need

- Linux with systemd 245 or newer. The unit's hardening uses options that older
  versions do not know.
- The ICU library: .NET does not start without it, even self-contained, and a
  minimal installation may lack it. On Debian 13 `sudo apt install libicu76`,
  elsewhere the `libicu` package your release has.
- `/bin/kill`, from procps: `systemctl reload` runs it. A minimal installation
  may lack it: `sudo apt install procps`.
- The .NET 11 runtime, unless you publish self-contained (step 1).
- An SSH key of your own, to sign in to the controller's command line with.

Building needs what [Building and running it](../README.md#building-and-running-it)
says: the .NET 11 SDK and Node.js. It can happen on any machine, Windows
included. The machine that runs the controller does not need either.


## 1. Publish it

From the repository root - on Windows as well, for Linux:

```
dotnet publish LocalControllerCLI/LocalControllerCLI.csproj --configuration Release --runtime linux-x64 --self-contained --output publish
```

`--runtime linux-arm64` for an ARM box. Without `--self-contained` the target
machine needs the .NET 11 runtime.

Copy `publish/` to the machine as `/opt/localcontrollercli`, where the unit looks
for the program, and make the program executable - a copy from Windows loses
the bit:

```
sudo mkdir -p /opt/localcontrollercli
sudo cp -r publish/. /opt/localcontrollercli/
sudo chmod +x /opt/localcontrollercli/cloud.charging.open.LocalController
```

`/opt/localcontrollercli` is only read. Under systemd the configuration, the
accounts, the certificates, the SSH host key and the log files all go below
`/var`.


## 2. Bring your SSH key

The controller lets in the key you give it at its first start, as `root`, its
system administrator:

```
sudo mkdir -p /etc/localcontrollercli
sudo cp ~/.ssh/id_ed25519.pub /etc/localcontrollercli/you.pub
```

Without a key of your own, one is made up at the first start, and its private
key has to be read from `/var/lib/localcontrollercli/first-start.txt` - see
step 5. It is never written to the journal, which more people may read.


## 3. Write the unit

`--systemd-unit` writes the unit instead of starting the controller. Every
other switch on that command line goes into the unit's `ExecStart=`, and the
service starts with it every time:

```
/opt/localcontrollercli/cloud.charging.open.LocalController --systemd-unit --authorize-ssh-key root=/etc/localcontrollercli/you.pub | sudo tee /etc/systemd/system/localcontrollercli.service
```

What you might add to that command line:

| | |
|---|---|
| `--any` | the web interface and SSH on every address, not only on 127.0.0.1 - to reach the controller from another machine; see step 5 |
| `--https-cert <file> --https-key <file>` | the web interface over TLS, with a certificate and its key as PEM files, e.g. certbot's. The controller runs as a user systemd makes for it, not as root: both files must be readable for it |
| `--https` | the web interface over TLS with the certificate store's identity - which has none at the first start, so every connection is refused until the store has one |
| `--trusted-proxy <address>` | a reverse proxy in front, whose forwarded addresses are believed |
| `--port <number>` | the web interface elsewhere than 2350; SSH follows, 20000 above it |

`--help` lists the rest. Paths on that command line are paths on the machine
the unit is for. Where a port is below 1024, the unit grants the capability to
bind it, and nothing more.

Look at what was written. Where the program could not start, it says why, and
`tee` has written an empty file, which systemd calls "masked". Fix the cause
and write the unit again.

The unit has a `# WatchdogSec=30s` line, commented out. Switched on, it only
notices a process that has frozen as a whole, not a controller whose station
port or CSMS connection has stopped working, which is why it is off.


## 4. The socket unit, if you want one

With a socket unit, systemd binds the ports and hands them to the controller
when it starts it. They are open before the controller is and stay open while
it restarts or is updated: a station or a browser that connects meanwhile
waits rather than being refused. A connection to a stopped controller starts
it. A port below 1024 needs no capability this way.

`--systemd-socket` writes it. Give it the same switches as in step 3:

```
/opt/localcontrollercli/cloud.charging.open.LocalController --systemd-socket --authorize-ssh-key root=/etc/localcontrollercli/you.pub | sudo tee /etc/systemd/system/localcontrollercli.socket
```

It has a `ListenStream=` for the web interface and one for SSH: on 127.0.0.1,
or on every address with `--any`.

**The station port** is not among them. Its address and port are in the
`webSocketServer` section of the configuration file, which the command line
does not know. With the default, every address on port 2351, it is one more
`ListenStream=` line in the `[Socket]` section - not at the end of the file,
where it would be in `[Install]` and do nothing:

```
sudo sed -i '/^\[Socket\]/a ListenStream=2351' /etc/systemd/system/localcontrollercli.socket
```

For `"address": "192.168.7.20"` and `"port": 802` the line is
`ListenStream=192.168.7.20:802`. Write it again after every
`--systemd-socket`. The controller takes each socket by its port,
and the journal says which it took:

```
The WebSocket server of OCPP accepts on the socket systemd handed over: [::]:2351 ('localcontrollercli.socket').
```

A socket nobody takes - the station port switched off, or on another port than
the line says - is said in the journal as a warning, and a station that
connects there waits until it gives up rather than being refused. So add the
line once the station port is switched on. Without a line for it the controller
binds the station port itself, as it would without systemd.


## 5. Start it

With the socket unit:

```
sudo systemctl daemon-reload
sudo systemctl enable --now localcontrollercli.socket localcontrollercli.service
```

Without it:

```
sudo systemctl daemon-reload
sudo systemctl enable --now localcontrollercli
```

Then:

```
systemctl status localcontrollercli
```

`active (running)`, with the status line "Local controller on
http://127.0.0.1:2350/, command line on ssh://127.0.0.1:22350.", means it
listens. If it is `failed`, the journal says why (step 6).

At the first start the controller makes up a password for `root`, for the web
interface. It is in a file only the service and root can read. Read it once,
then delete the file:

```
sudo cat /var/lib/localcontrollercli/first-start.txt
sudo rm /var/lib/localcontrollercli/first-start.txt
```

Sign in to the command line with your key:

```
ssh -p 22350 root@127.0.0.1
```

`help` says what can be typed there; `quit` or Ctrl+D leaves, and the
controller keeps running.

**From another machine**, go through the machine's own SSH server:

```
ssh -L 2350:127.0.0.1:2350 -L 22350:127.0.0.1:22350 you@the-machine
```

Then open http://127.0.0.1:2350/ in a browser there. With `--any` the
controller listens on every address instead. Do not let the web interface
answer over plain HTTP beyond the machine: the password, the API keys and the
session cookie would cross the network in the clear. Use `--https`, or a reverse
proxy in front with `--trusted-proxy`. The
[README](../README.md#building-and-running-it) says how.

**The charging stations** connect to the station port, 2351 by default. It is
switched off at the first start, so that no station gets in before you have
said which may: switch it on under **Configuration** in the web interface.
Open that port in the firewall, not the others.


## 6. Follow it

```
journalctl -u localcontrollercli -f
journalctl -u localcontrollercli -p warning
```

The second shows only warnings and errors, since every line carries its
priority. The controller's own log files, one per UTC day, are in
`/var/log/localcontrollercli`, the metrological log among them.

| What | Where |
|---|---|
| The program | `/opt/localcontrollercli` |
| Configuration, accounts, certificates, SSH host key | `/var/lib/localcontrollercli` (`configuration.json` once you have changed something) |
| The log files | `/var/log/localcontrollercli` |
| The console | the journal |

The service runs as a user systemd makes for it (`DynamicUser=yes`). It may
write only to its own directories and reads the rest of the system as
read-only (`ProtectSystem=strict`). Those directories are readable by the
service and root alone, because the certificate store's private keys are among
them.


## Reloading

```
sudo systemctl reload localcontrollercli
```

reads again what can change while the controller runs, without a restart:
- the certificates and the accepted chains
- the files behind `--https-cert` and `--https-key`, e.g. after certbot renewed
  them: shown from the next connection on. Without a reload that takes up to
  ten seconds. Where the new files cannot be read, the certificate before is
  shown still, and the journal says why
- the connections

The log file is also opened anew, for logrotate. The ports and the rest of the
configuration file are not reloaded; a change there needs
`sudo systemctl restart localcontrollercli`.


## Updating

Publish anew, and replace the program while the service is stopped:

```
sudo systemctl stop localcontrollercli
sudo rm -rf /opt/localcontrollercli
sudo mkdir -p /opt/localcontrollercli
sudo cp -r publish/. /opt/localcontrollercli/
sudo chmod +x /opt/localcontrollercli/cloud.charging.open.LocalController
sudo systemctl start localcontrollercli
```

Everything the controller keeps stays where it is, in
`/var/lib/localcontrollercli`. That covers its accounts, certificates and
configuration. It also covers its SSH host key, so no SSH client takes it for
an impostor afterwards. With the socket unit, the ports stay bound during the
update. A connection that comes meanwhile starts the new program as soon as it
is there.

Write the units again, as in steps 3 and 4, if the switches changed, then
`sudo systemctl daemon-reload`.


## Removing it

```
sudo systemctl disable --now localcontrollercli.socket localcontrollercli.service
sudo rm -f /etc/systemd/system/localcontrollercli.service /etc/systemd/system/localcontrollercli.socket
sudo systemctl daemon-reload
sudo rm -rf /opt/localcontrollercli /etc/localcontrollercli
```

`/var/lib/localcontrollercli` and `/var/log/localcontrollercli` are left, as
systemd leaves them; under `DynamicUser=yes` they are links into
`/var/lib/private` and `/var/log/private`. Delete them as well only if you are
sure: the controller's keys and accounts are in there.


## When something is wrong

`systemctl status localcontrollercli` and the journal say why.

| What you see | Why, and what to do |
|---|---|
| `Couldn't find a valid ICU package installed on the system` when the unit is written or the service starts | The ICU library is missing: `sudo apt install libicu76`, or your release's `libicu`. |
| `systemctl reload` fails, and the journal says `status=203/EXEC` for `/bin/kill` | procps is missing: `sudo apt install procps`. |
| `Unit localcontrollercli.service is masked` | The unit file is empty: the program could not start when step 3 wrote it, and said why. Fix that and write the unit again. |
| `status=1/FAILURE` straight after the start, and no restart | A command line or configuration it refuses, or a port somebody else holds. The line before says which, e.g. "'webSocketServer.enabled' must be true or false". Exit codes 1 and 2 are not restarted, as starting again would change nothing. Fix it, then `sudo systemctl reset-failed localcontrollercli` and start it. |
| A restart five seconds after the process ended | It crashed, or was killed; systemd started it again. |
| `systemd handed over the socket ..., and no listener ... is on port ...: nobody is accepted on it` | A `ListenStream=` of the socket unit that no listener takes: the station port is switched off, or on another port than the line says. A station that connects there waits and is not refused. Take the line out, or correct its port. |
| `Stopping 'localcontrollercli.service', but its triggering units are still active` | The socket unit is still active and starts the service at the next connection. Stop `localcontrollercli.socket` as well to keep it stopped. |
| `A connection to the web interface ... failed before it was answered: ... The home directory of the current user could not be determined` | The unit was written by an older version, without `Environment=HOME=`: .NET wants a home in every TLS handshake, and the user systemd makes up has none. Write the unit again (step 3). |
| `Read-only file system` naming a path below `/opt/localcontrollercli` | Something tried to write next to the program. That is a bug - please report it. |
