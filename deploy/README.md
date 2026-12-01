# Running the local controller under systemd

This is how the local controller is installed as a systemd service on a Linux
machine: built and published once, started at boot, restarted after a crash,
its log in the journal, and its command line served over SSH. What
[localcontrollercli.service](localcontrollercli.service) in this directory
says is what `--systemd-unit` writes; the controller writes it for you, with
the switches you choose.


### What the machine needs

- Linux with systemd 245 or newer. The unit's hardening uses options that
  older versions do not know.
- The .NET 11 runtime, unless you publish self-contained (below).
- The ICU library, self-contained or not: .NET does not start without it, and
  a minimal installation may lack it. On Debian 13 `sudo apt install libicu76`,
  elsewhere the `libicu` package your release has.
- Nothing else: the web interface is built into the program, and the
  controller brings its own web server and SSH server.

Building needs what [Building and running it](../README.md#building-and-running-it)
says: the .NET 11 SDK and Node.js. It can happen on any machine, Windows
included. The machine that runs the controller does not need either.


### 1. Publish it

On the machine you build on, in the clone:

```
dotnet publish LocalControllerCLI/LocalControllerCLI.csproj --configuration Release --runtime linux-x64 --output publish
```

`--runtime linux-arm64` for an ARM box. With `--self-contained true` the .NET
runtime comes along, and the target machine does not need it installed.

Copy `publish/` to the machine as `/opt/localcontrollercli`. That is where the
unit looks for the program:

```
sudo mkdir -p /opt/localcontrollercli
sudo cp -r publish/. /opt/localcontrollercli/
sudo chmod +x /opt/localcontrollercli/LocalControllerCLI
```

The `chmod` matters when the files came from Windows, which does not keep the
executable bit.


### 2. Bring your SSH key

Under systemd there is no prompt at the console. The command line is served
over SSH alone, on port 22350. Give `root` your public key at the first start:

```
sudo mkdir -p /etc/localcontrollercli
sudo cp ~/.ssh/id_ed25519.pub /etc/localcontrollercli/root.pub
```

Without it, the first start makes up a key pair for `root` and writes its
private key to `/var/lib/localcontrollercli/first-start.txt`. It is never
written to the journal, which more people may read.


### 3. Write the unit

```
/opt/localcontrollercli/LocalControllerCLI --systemd-unit --authorize-ssh-key root=/etc/localcontrollercli/root.pub | sudo tee /etc/systemd/system/localcontrollercli.service
```

Every switch beside `--systemd-unit` goes into the unit's `ExecStart=`, and the
service starts with it every time. So this is the place for the switches you
want: `--port`, `--any`, `--https`, `--trusted-proxy` and the rest that
`--help` lists. Where a port is below 1024, the unit grants the capability to
bind it, and nothing more.

Look at what it wrote. Where the program could not start, it says why, and
`tee` has written an empty file, which systemd calls "masked". Fix the cause
and write the unit again.

Changed your mind about a switch later? Write the unit again, then
`sudo systemctl daemon-reload` and restart.


### 4. Start it

```
sudo systemctl daemon-reload
sudo systemctl enable --now localcontrollercli
systemctl status localcontrollercli
journalctl -u localcontrollercli -f
```

`systemctl start` returns once the controller listens: it tells systemd so
(`Type=notify`).

At the first start the controller makes up a password for `root`. It is in
`/var/lib/localcontrollercli/first-start.txt`. Read it once, then delete the
file:

```
sudo cat /var/lib/localcontrollercli/first-start.txt
sudo rm /var/lib/localcontrollercli/first-start.txt
```


### 5. Reach it

By default the controller listens on 127.0.0.1 alone: the web interface on
port 2350 and SSH on 22350. From another machine, go through the machine's own
SSH server:

```
ssh -L 2350:127.0.0.1:2350 -L 22350:127.0.0.1:22350 you@the-machine
```

Then open http://127.0.0.1:2350/ in a browser, and type at the controller with
`ssh -p 22350 root@127.0.0.1`.

With `--any` it listens on every address instead. Do not let the web interface
answer over plain HTTP beyond the machine: the password, the API keys and the
session cookie would cross the network in the clear. Use `--https`, or a
reverse proxy in front with `--trusted-proxy`. The
[README](../README.md#building-and-running-it) says how.

The charging stations connect to the station port, 2351 by default. It is
switched off at the first start, so that no station gets in before you have
said which may: switch it on under **Configuration** in the web interface.
Its address, port and TLS are set in the `webSocketServer` section of the
configuration file. Open that port in the firewall, not the others.


### Where things are

| What | Where |
|---|---|
| The program | `/opt/localcontrollercli` |
| Configuration, accounts, certificates, SSH host key | `/var/lib/localcontrollercli` (`configuration.json` once you have changed something) |
| The log files, one per UTC day | `/var/log/localcontrollercli` |
| The console | the journal: `journalctl -u localcontrollercli` |

The service runs as a user systemd makes for it (`DynamicUser=yes`). It may
write only to its own two directories and reads the rest of the system as
read-only (`ProtectSystem=strict`). Those directories are readable by the
service and root alone, because the certificate store's private keys are among
them.


### Updating it

Publish again, copy over `/opt/localcontrollercli`, and restart:

```
sudo systemctl restart localcontrollercli
```

What the controller keeps in `/var/lib/localcontrollercli` stays as it is.


### When it does not start

`systemctl status localcontrollercli` and the journal say why. The service is
restarted five seconds after a crash. It is not restarted after exit codes 1 and
2: those mean a configuration or command line the controller refused, or a port
somebody else holds. Starting again would change neither, so it stays failed
until you fix the cause and start it.

The unit has a `# WatchdogSec=30s` line, commented out. Switched on, it only
notices a process that has frozen as a whole, not a controller whose station
port or CSMS connection has stopped working, which is why it is off.
