"""Exercise the real cookie handshake against an isolated loopback test server."""
from contextlib import contextmanager
import http.client
from pathlib import Path
import json
import os
import subprocess
import tempfile
import time
from urllib.parse import urlsplit

import requests

os.chdir(Path(__file__).resolve().parents[1])
DEVICE = "lanlet_device_v1"


def browser():
    client = requests.Session()
    client.trust_env = False
    client.headers["X-Jinchuan"] = "1"
    return client


def restart_browser(client):
    # A new browser process has no UI state, no PIN and no session cookies.
    fresh = browser()
    for cookie in client.cookies:
        if not cookie.discard and not cookie.is_expired():
            fresh.cookies.set_cookie(cookie)
    return fresh


@contextmanager
def server(root):
    proc = subprocess.Popen(
        ["dist/LocalTest.exe", str(root.resolve())],
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    try:
        base, secret = proc.stdout.readline().decode().strip().split("#host=")

        def api(client, route="state", data=None, status=200):
            response = client.request(
                "GET" if data is None else "POST", base + "api/" + route, json=data, timeout=5
            )
            assert response.status_code == status, (route, response.status_code, status)
            return response.json()

        host = browser()
        api(host, "join", {"secret": secret})
        # Exercise clients whose JSON body arrives after the header packet. The
        # denied request must still return a complete, parseable 401 response.
        address = urlsplit(base)
        conn = http.client.HTTPConnection(address.hostname, address.port, timeout=5)
        conn.putrequest("POST", "/api/resume")
        conn.putheader("X-Jinchuan", "1")
        conn.putheader("Content-Type", "application/json")
        conn.putheader("Content-Length", "2")
        conn.endheaders()
        time.sleep(0.035)
        conn.send(b"{}")
        denied = conn.getresponse()
        assert denied.status == 401 and json.loads(denied.read())["error"]
        conn.close()
        yield host, api
    finally:
        proc.communicate(b"\n", timeout=6)


def enroll(host, guest, api):
    mid = api(guest)["me"]["id"]
    api(host, "trust", {"id": mid})
    info = api(guest)
    assert info["me"]["saving"] and not info["me"]["trusted"]
    assert not any(c.name == DEVICE for c in host.cookies)
    cookie = next(c for c in guest.cookies if c.name == DEVICE)
    assert cookie.path == "/api/resume" and cookie.has_nonstandard_attr("HttpOnly")
    assert cookie.get_nonstandard_attr("SameSite") == "Strict"
    assert abs(cookie.expires - time.time() - 90 * 86400) < 30
    assert cookie.value not in json.dumps(info)
    api(guest, "resume/confirm", {})
    api(guest, "resume/confirm", {})  # two tabs acknowledge the same approval
    assert api(guest)["me"]["trusted"]
    listing = api(host, "trusted")
    assert cookie.value not in json.dumps(listing) and "Digest" not in json.dumps(listing)
    assert len(listing["devices"]) == 1
    return listing["devices"][0]["id"]


with tempfile.TemporaryDirectory(dir="tests") as tmp:
    root = Path(tmp)
    store = root / ".test-settings" / "trusted-devices.json"
    with server(root) as (host, api):
        guest, other = browser(), browser()
        invite = api(host)["invite"]
        api(guest, "join", {"code": invite["code"], "name": "我的掌机", "kind": "game"})
        api(other, "join", {"secret": invite["secret"], "name": "我的掌机"})
        mid = api(guest)["me"]["id"]
        api(guest, "trust", {"id": mid}, 403)
        api(host, "trust", {"id": api(host)["me"]["id"]}, 404)
        api(guest, "trusted", status=403)
        api(guest, "resume/confirm", {}, 403)
        api(restart_browser(guest), "resume", {}, 401)
        api(host, "trust", {"id": mid})
        api(guest)
        api(other, "resume/confirm", {}, 403)
        api(host, "trust/cancel", {"id": mid})
        api(guest, "resume/confirm", {}, 403)
        api(restart_browser(guest), "resume", {}, 401)
        assert not store.exists()
        device_id = enroll(host, guest, api)
        assert guest.cookies.get(DEVICE) not in store.read_text("utf8")
        api(other, "untrust", {"id": device_id}, 403)
        api(other, "resume", {}, 401)
        api(guest, "name", {"name": "常用掌机"})
        api(host, "rekey", {})
        api(other, status=401)
        assert api(guest)["me"]["trusted"]
        api(guest, "leave", {})
        api(guest, status=401)
        assert not api(host, "trusted")["devices"][0]["online"]
        auto = restart_browser(guest)
        assert [c.name for c in auto.cookies] == [DEVICE]
        api(auto, "resume", {})
        assert api(auto)["me"]["name"] == "常用掌机"
        api(restart_browser(auto), "resume", {})
        assert len(api(host)["members"]) == 2
    with server(root) as (host, api):
        fresh = restart_browser(auto)
        api(fresh, status=401)
        api(fresh, "resume", {})
        me = api(fresh)["me"]
        assert me["trusted"] and not me["host"] and me["kind"] == "game"
        assert api(fresh)["invite"] is None
        api(fresh, "folder", {}, 404)
        api(fresh, "begin", {"name": "pending", "size": 5})
        api(host, "untrust", {"id": device_id})
        assert not list(root.glob("*.part"))
        api(fresh, status=401)
        api(restart_browser(fresh), "resume", {}, 401)
        assert api(host)["trustedCount"] == 0
        api(fresh, "join", {"secret": api(host)["invite"]["secret"]})
        enroll(host, fresh, api)
        retained = restart_browser(fresh)
        api(fresh, "forget", {})
        assert len(fresh.cookies) == 0
        api(retained, "resume", {}, 401)
        api(fresh, "join", {"code": api(host)["invite"]["code"]})
        offline_id = enroll(host, fresh, api)
        api(fresh, "leave", {})
        api(host, "untrust", {"id": offline_id})
    with server(root) as (host, api):
        api(restart_browser(fresh), "resume", {}, 401)
        api(fresh, "join", {"code": api(host)["invite"]["code"]})
        enroll(host, fresh, api)
    entries = json.loads(store.read_text("utf8"))
    entries[0]["ExpiresUtc"] = 1
    store.write_text(json.dumps(entries), encoding="utf8")
    with server(root) as (host, api):
        assert api(host)["trustedCount"] == 0
        api(restart_browser(fresh), "resume", {}, 401)
    store.write_text("{broken", encoding="utf8")
    with server(root) as (host, api):
        assert api(host)["trustError"]
        api(restart_browser(fresh), "resume", {}, 401)
        api(fresh, "join", {"code": api(host)["invite"]["code"]})
        api(host, "trust", {"id": api(fresh)["me"]["id"]}, 503)
    print("PASS host approval, persistent rejoin, restart, rename, rekey, revocation, expiry and recovery")
