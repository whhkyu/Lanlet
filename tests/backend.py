from pathlib import Path
import requests, subprocess, os, tempfile, concurrent.futures as futures
from urllib.parse import quote

os.chdir(Path(__file__).resolve().parents[1])


def session():
    s = requests.Session()
    s.trust_env = False
    s.headers["X-Jinchuan"] = "1"
    return s


def run(base, secret, dest):
    def api(client, path, body=None, status=200):
        if body is None:
            r = client.get(base + "api/" + path, timeout=6)
        else:
            r = client.post(base + "api/" + path, json=body, timeout=10)
        assert r.status_code == status, (r.status_code, r.text[:200], path)
        return r.json()

    host, guest, other = session(), session(), session()
    api(guest, "state", status=401)
    api(host, "join", {"secret": secret})
    state = api(host, "state")
    assert state["me"]["host"]
    assert "Lanlet" in host.get(base, timeout=5).content.decode("utf8")
    notices = host.get(base + "licenses.txt", timeout=5).content.decode("utf8")
    assert "MIT License" in notices and "Kazuhiko Arase" in notices and "Apache License" in notices
    invite = state["invite"]
    api(guest, "join", {"code": "invalid"}, 403)
    api(guest, "join", {"code": invite["code"], "name": "掌机 🎮", "kind": "game"})
    api(other, "join", {"secret": invite["secret"], "name": "手机", "kind": "phone"})
    assert api(other, "state")["invite"] is None
    assert len(api(guest, "state")["members"]) == 3
    api(guest, "name", {"name": "掌机"})
    assert any(m["name"] == "掌机" for m in api(host, "state")["members"])
    api(guest, "folder", {}, 404)
    api(guest, "rekey", {}, 403)
    assert guest.get(base + "api/state", headers={"Host": "bad.invalid"}).status_code == 403
    assert (
        guest.post(base + "api/begin", headers={"Origin": "https://bad.invalid"}).status_code == 403
    )
    chunk = state["chunk"]

    def send(c, name, data):
        file = api(c, "begin", {"name": name, "size": len(data)})["id"]
        for a in range(0, len(data), chunk):
            body = data[a : a + chunk]
            r = c.post(base + "api/part/" + file + "/" + str(a), data=body, timeout=10)
            assert r.ok and r.json()["offset"] == a + len(body), (r.text, r.status_code)
            assert api(c, "offset", {"id": file})["offset"] == a + len(body)
        done = api(c, "finish", {"id": file})
        assert api(c, "finish", {"id": file}) == done
        return (file, done["name"])

    data = os.urandom(2 * chunk + 411)
    filename = "测试 汉字 🎉 #% &.zip"
    a, label = send(host, filename, data)
    assert label == filename and (dest / label).read_bytes() == data
    r = guest.get(base + "file/" + a)
    assert r.content == data and quote(filename) in r.headers["Content-Disposition"]
    assert session().get(base + "file/" + a).status_code == 401
    r = other.get(base + "file/" + a, headers={"Range": "bytes=23-3456"})
    assert r.status_code == 206 and r.content == data[23:3457]
    assert guest.get(base + "file/" + a, headers={"Range": "bytes=-32"}).content == data[-32:]
    assert guest.get(base + "file/" + a, headers={"Range": "bytes=30000000-"}).status_code == 416
    assert int(guest.head(base + "file/" + a).headers["Content-Length"]) == len(data)
    b, label2 = send(guest, filename, b"")
    assert label2 != label and host.get(base + "file/" + b).content == b""
    d, safe = send(other, "../../evil" + chr(92) + "bad.exe", b"1234")
    assert (dest / safe).read_bytes() == b"1234" and "/" not in safe and chr(92) not in safe
    e, title = send(guest, "CON.txt", b"hello")
    assert title == "_CON.txt"
    f = api(guest, "begin", {"name": "中断", "size": 157})["id"]
    api(other, "cancel", {"id": f}, 404)
    api(guest, "finish", {"id": f}, 409)
    assert guest.post(base + "api/part/" + f + "/1", data=b"ab").status_code == 400
    api(guest, "cancel", {"id": f})
    assert not list(dest.glob("*.part"))
    api(guest, "remove", {"id": a}, 403)
    api(host, "remove", {"id": a})
    assert (dest / label).read_bytes() == data
    assert guest.get(base + "file/" + a).status_code == 404
    with futures.ThreadPoolExecutor(3) as ex:
        jobs = [ex.submit(send, c, "并发.bin", data[:3300032]) for c in [guest, host, other]]
        results = [j.result() for j in jobs]
    assert len(set(n for i, n in results)) == 3
    for i, n in results:
        assert host.get(base + "file/" + i).content == data[:3300032]
    api(other, "leave", {})
    api(other, "state", status=401)
    api(host, "rekey", {})
    api(guest, "state", status=401)
    api(other, "join", {"secret": invite["secret"]}, 403)
    for i in range(5):
        api(other, "join", {"code": "aaa"}, 403)
    api(other, "join", {"code": "aaa"}, 429)
    print(
        "PASS auth, bidirectional, 16MiB+ payload, byte equality, ranges, three simultaneous senders, cancel, name collisions, Unicode and revoke"
    )


with tempfile.TemporaryDirectory(dir="tests") as tmp:
    d = Path(tmp).resolve()
    p = subprocess.Popen(
        ["dist/LocalTest.exe", str(d)],
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    try:
        url = p.stdout.readline().decode().strip()
        if not url:
            raise ValueError(p.stderr.read().decode("utf-8", errors="replace")[:500])
        run(*url.split("#host="), d)
    finally:
        p.communicate(b"\n", timeout=4)
