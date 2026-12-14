#!/usr/bin/env bash
#
# Start the built LocalControllerCLI against a temporary directory and verify
# that its embedded web interface, its authenticated JSON API routes and its
# SSH server all answer as expected.
#
# Shared by .github/workflows/ci.yml and .github/workflows/nightly.yml so the
# smoke test lives in one place.

set -u

assembly="${1:-LocalControllerCLI/bin/Release/net11.0/cloud.charging.open.LocalController.dll}"
web_port="${SMOKE_WEB_PORT:-18127}"
ssh_port="${SMOKE_SSH_PORT:-22127}"

tmp="$(mktemp -d)"
pid=""

cleanup() {
    if [ -n "$pid" ]; then
        kill "$pid" 2>/dev/null || true
        wait "$pid" 2>/dev/null || true
    fi
    rm -rf "$tmp"
}
trap cleanup EXIT

# Everything it writes goes to the temporary directory so the working tree stays
# clean. Nothing on stdin, so there is no interactive prompt.
dotnet "$assembly" \
    --port         "$web_port" \
    --ssh-port     "$ssh_port" \
    --accounts     "$tmp/accounts" \
    --certificates "$tmp/certificates" \
    --config       "$tmp/configuration.json" \
    --log-file     "$tmp/logs" \
    < /dev/null > "$tmp/console.log" 2>&1 &
pid=$!

# curl -w writes "000" itself when it could not connect, so nothing may add a
# value of its own behind it; "|| true" keeps curl's exit code from ending the
# script. The ${:-000} after it is for the case where there is no curl at all.
root=000
for _ in $(seq 1 60); do
    root="$(curl -sS -o "$tmp/index.html" -w '%{http_code}' "http://127.0.0.1:${web_port}/" 2>/dev/null || true)"
    root="${root:-000}"
    if [ "$root" != 000 ]; then
        break
    fi
    # Gone rather than slow: stop waiting for it.
    kill -0 "$pid" 2>/dev/null || break
    sleep 1
done

api="$(curl -sS -o /dev/null -w '%{http_code}' "http://127.0.0.1:${web_port}/api/v1/status" 2>/dev/null || true)"
api="${api:-000}"

clock="$(curl -sS -o /dev/null -w '%{http_code}' "http://127.0.0.1:${web_port}/api/v1/clock" 2>/dev/null || true)"
clock="${clock:-000}"

ssh_banner="$(timeout 5 bash -c "exec 3<>/dev/tcp/127.0.0.1/${ssh_port} && head -n 1 <&3" 2>/dev/null | tr -d '\r' || true)"

# Asked before it is stopped, so that the answer below means something.
running=0
kill -0 "$pid" 2>/dev/null && running=1

kill "$pid" 2>/dev/null || true
wait "$pid" 2>/dev/null || true
pid=""

echo "GET /                            -> $root"
echo "GET /api/v1/status               -> $api"
echo "GET /api/v1/clock                -> $clock"
echo "SSH ${ssh_port}                        -> ${ssh_banner:-nothing}"

# What the banner says this was built from - in every run, not only a red one,
# because a stamp that reads "unknown" or "-dirty" is worth seeing while
# everything else is green.
awk '/^  built from/ { f = 1 } f && !/^  built from/ && !/^                 / { f = 0 } f' "$tmp/console.log" || true

fault=0
if [ "$root" != 200 ]; then
    echo "The web interface did not answer."
    fault=1
elif ! grep -q "<title>Local Controller</title>" "$tmp/index.html"; then
    echo "Something answered, but it is not the embedded web interface."
    fault=1
fi
if [ "$api" != 401 ]; then
    echo "The JSON API answered $api where 401 was expected: it is supposed to be shut to anyone not signed in."
    fault=1
fi
if [ "$clock" != 401 ]; then
    echo "The clock answered $clock where 401 was expected: a 404 means the route has gone missing, a 200 that it is open to anyone."
    fault=1
fi
case "$ssh_banner" in
    SSH-2.0-*) ;;
    *) echo "The SSH server did not answer on ${ssh_port}."; fault=1 ;;
esac

if [ "$fault" != 0 ]; then
    echo
    if [ "$running" = 1 ]; then
        echo "It was still running when it was asked."
    else
        echo "It was no longer running when it was asked."
    fi
    echo "What it said, without the first-start password:"
    grep -v -i password "$tmp/console.log" || echo "(nothing at all)"
    exit 1
fi
