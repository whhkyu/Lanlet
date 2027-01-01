"""Exercise deletion exclusively in a disposable inbox on a loopback-only server."""
from contextlib import contextmanager
from pathlib import Path
import os
import subprocess
import tempfile

import requests

os.chdir(Path(__file__).resolve().parents[1])


def browser():
    s = requests.Session()
    s.trust_env = False
    s.headers["X-Jinchuan"] = "1"
    return s


@contextmanager
def server(root):
    proc = subprocess.Popen(
        ["dist/LocalTest.exe", str(root.resolve())], stdin=subprocess.PIPE, stdout=subprocess.PIPE
    )
    try:
        base, token = proc.stdout.readline().decode().strip().split("#host=")

        def api(route="state", data=None, status=200, client=None):
            r = (client or host).request(
                "GET" if data is None else "POST", base + "api/" + route, json=data, timeout=8
            )
            assert r.status_code == status, (route, status, r.status_code, r.text[:100])
            return r.json()

        host = browser()
        api("join", {"secret": token})
        yield api, base
    finally:
        proc.communicate(b"\n", timeout=6)


with tempfile.TemporaryDirectory(dir="tests") as tmp:
    inbox = Path(tmp) / "近传收件箱"
    prior = inbox / "2026-12-31_123456_ab12"
    current = inbox / "2027-01-01_093012_afe3"
    original = Path(tmp) / "原文件.txt"
    original.write_bytes(b"source")
    with server(prior) as (api, base):
        assert api("history")["count"] == 0
        first = api("begin", {"name": "同名.txt", "size": 0})["id"]
        api("finish", {"id": first})
        old_id = api("history")["items"][0]["id"]
    for p in (prior / "nested", inbox / "notes", inbox / "2026-02-31_123456_ab12"):
        p.mkdir()
        (p / "unrelated").write_bytes(b"keep")
    (inbox / "ignore").touch()
    (prior / ".jc-outdated.part").touch()
    (prior / "改动.txt").write_bytes(b"before")
    (prior / "替换.txt").write_bytes(b"aa")
    os.link(original, prior / "hardlink.txt")
    with server(current) as (api, base):
        guest = browser()
        api("history", status=401, client=guest)
        api("join", {"code": api()["invite"]["code"]}, client=guest)
        api("history", status=403, client=guest)
        api("trust", {"id": api(client=guest)["me"]["id"]})
        assert api(client=guest)["me"]["saving"]
        api("resume/confirm", {}, client=guest)
        assert api(client=guest)["me"]["trusted"]
        api("history", status=403, client=guest)
        api("history", {"page": 0}, 403, guest)
        assert "同名.txt" not in str(api(client=guest))
        api("history/delete", {"ids": old_id}, 409)
        file_id = api("begin", {"name": "同名.txt", "size": 6}, client=guest)["id"]
        assert guest.post(base + "api/part/" + file_id + "/0", data=b"sample", timeout=5).ok
        api("finish", {"id": file_id}, client=guest)
        other = api("begin", {"name": "另一个 🎮.zip", "size": 0})["id"]
        api("finish", {"id": other})
        api("remove", {"id": other})
        part = api("begin", {"name": "partial", "size": 63})["id"]
        result = api("history")
        assert result["count"] == 5 and result["size"] == 14, result
        assert str(inbox) not in str(result)
        files = result["items"]
        ids = {f["name"]: f["id"] for f in files if not f["shared"]}
        live = next(f["id"] for f in files if f["shared"])
        assert len(ids) == 4 and live != file_id and ids["同名.txt"] != old_id
        assert api("history", {"page": 0, "query": "同名"})["count"] == 2
        api("history/delete", {"ids": live}, 403, guest)
        api("history/delete", {"ids": file_id}, 409)
        api("history/delete", {"ids": "../../原文件.txt"}, 400)
        api("history/delete", {"ids": live + "," + live}, 400)
        api("history/delete", {"ids": live + "," + old_id}, 409)
        api("history/delete", {"ids": ",".join([live] * 101)}, 400)
        assert (current / "同名.txt").read_bytes() == b"sample"
        # An in-use file must stay shared. Substitutions must survive even when
        # the replacement has exactly the original size and modification time.
        changed = prior / "改动.txt"
        changed.write_bytes(b"changed")
        replaced = prior / "替换.txt"
        st = replaced.stat()
        replacement = Path(tmp) / "new"
        replacement.write_bytes(b"bb")
        os.utime(replacement, ns=(st.st_atime_ns, st.st_mtime_ns))
        os.replace(replacement, replaced)
        with (current / "同名.txt").open("rb"):
            res = api("history/delete", {"ids": ",".join([live, *ids.values()])})
        assert res["failed"] == 3
        assert set(res["deleted"]) == {ids["同名.txt"], ids["另一个 🎮.zip"]}
        assert not (current / "另一个 🎮.zip").exists() and not (prior / "同名.txt").exists()
        assert changed.read_bytes() == b"changed" and replaced.read_bytes() == b"bb"
        assert guest.get(base + "file/" + file_id, timeout=5).content == b"sample"
        assert api("history/delete", {"ids": live})["deleted"] == [live]
        assert not (current / "同名.txt").exists() and not api(client=guest)["files"]
        assert guest.get(base + "file/" + file_id, timeout=5).status_code == 404
        assert api("history")["count"] == 2 and len(list(current.glob("*.part"))) == 1
        api("cancel", {"id": part})
        for i in range(104):
            (prior / ("page-%03d.doc" % i)).touch()
        assert api("history")["count"] == 106
        end = api("history", {"page": 5, "query": ".DOC"})
        assert end["page"] == 1 and len(end["items"]) == 4
        assert api("history/delete", {"ids": ",".join(f["id"] for f in end["items"])})["failed"] == 0
        assert len(list(prior.glob("page-*.doc"))) == 100
        assert original.read_bytes() == b"source" and (prior / "hardlink.txt").exists()
        assert (inbox / "ignore").exists() and (prior / ".jc-outdated.part").exists()
        assert len(list(inbox.rglob("unrelated"))) == 3
print("PASS host-only history, restart, filter, pagination, physical deletion, unshare, changed/busy files")
