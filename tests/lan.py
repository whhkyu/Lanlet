from pathlib import Path
import subprocess, sys, os, tempfile, requests, secrets

os.chdir(Path(__file__).resolve().parents[1])
sys.path.insert(0, str(Path.cwd()))
from build import ASSETS, DIST, bundle_assets

DIST.mkdir(exist_ok=True)
bundle_assets()
sdk = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
subprocess.run(
    [
        str(sdk),
        "/nologo",
        "/codepage:65001",
        "/optimize+",
        "/main:LocalSmoke",
        "/out:dist/TestAdapter.exe",
        "/r:System.Web.Extensions.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.Drawing.dll",
    ]
    + ["/resource:web/" + n + "," + n for n in ASSETS]
    + ["Relay.cs", "DeviceTrust.cs", "History.cs", "ShortLink.cs", r"tests\Listen.cs"],
    check=True,
)


def sess():
    s = requests.Session()
    s.trust_env = False
    s.headers["X-Jinchuan"] = "1"
    return s


with tempfile.TemporaryDirectory(dir="tests") as tmp:
    p = subprocess.Popen(
        ["dist/TestAdapter.exe", str(Path(tmp).resolve())],
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    try:
        line = p.stdout.readline().decode("ascii").strip()
        if not line:
            raise Exception(p.stderr.read().decode("gbk", errors="replace")[:580])
        home, token = line.split("#host=")
        host = sess()
        guest = sess()
        host.post(home + "api/join", json={"secret": token}, timeout=4).raise_for_status()
        state = host.get(home + "api/state", timeout=4).json()
        urls = state["invite"]["urls"]
        print("Bound LAN adapters:", len(urls), "primary:", urls[0]["name"] if urls else "none")
        assert urls
        local = urls[0]["url"] + "/"
        assert guest.get(local, timeout=5).status_code == 200
        assert guest.get(local + "api/state", timeout=5).status_code == 401
        assert guest.post(local + "api/join", json={"secret": token}, timeout=5).status_code == 403
        assert (
            guest.post(
                local + "api/join",
                json={"secret": state["invite"]["secret"], "kind": "game", "name": "测试掌机"},
                timeout=5,
            ).status_code
            == 200
        )
        assert not guest.get(local + "api/state", timeout=5).json()["me"]["host"]
        assert guest.post(local + "api/folder", json={}, timeout=5).status_code == 404
        for client, src, dest, c2 in ((guest, local, home, host), (host, home, local, guest)):
            payload = secrets.token_bytes(1801234)
            fid = client.post(
                src + "api/begin", json={"name": "互传测试.bin", "size": len(payload)}, timeout=6
            ).json()["id"]
            client.post(src + "api/part/" + fid + "/0", data=payload, timeout=8).raise_for_status()
            client.post(src + "api/finish", json={"id": fid}, timeout=6).raise_for_status()
            assert c2.get(dest + "file/" + fid, timeout=8).content == payload
        print("PASS loopback and actual local LAN interface in both directions")
    finally:
        p.communicate(b"\n", timeout=5)
