"""Build the portable Windows app using the .NET Framework compiler and Python."""

import argparse
import hashlib
import os
import subprocess
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parent
WEB = ROOT / "web"
DIST = ROOT / "dist"
ASSETS = (
    "index.html",
    "style.css",
    "app.js",
    "logo.svg",
    "qr.js",
    "empty.svg",
    "plane.svg",
    "licenses.txt",
)


def bundle_assets():
    """Turn the vendored QR modules into one offline browser script."""
    parts = [
        """/*! QRCode for JavaScript (c) 2009 Kazuhiko Arase, MIT. See /licenses.txt */
(function () {
  "use strict";
  const modules = {}, cache = {};
  function require(name) {
    if (!cache[name]) {
      const mod = cache[name] = { exports: {} };
      modules[name](require, mod);
    }
    return cache[name].exports;
  }
"""
    ]
    for module in sorted((ROOT / "vendor" / "QRCode").glob("*.js")):
        parts.append("modules['./" + module.stem + "'] = function(require, module) {\n")
        parts.append(module.read_text(encoding="utf-8"))
        parts.append("\n};\n")
    parts.append(
        """window.JCQr = function(text) {
    const qr = new (require('./index'))(0, require('./QRErrorCorrectLevel').M);
    qr.addData(text);
    qr.make();
    return qr;
  };
})();
"""
    )
    (WEB / "qr.js").write_bytes("".join(parts).encode("utf-8"))
    notices = ["Lanlet · 近传", (ROOT / "LICENSE").read_text(encoding="utf-8")]
    for name in ("QRCode-MIT.txt", "qrcode-terminal-LICENSE"):
        notices.append((ROOT / "vendor" / name).read_text(encoding="utf-8"))
    (WEB / "licenses.txt").write_bytes("\n\n".join(notices).encode("utf-8"))


def compile_host(test):
    compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if not compiler.is_file():
        raise SystemExit("The Windows .NET Framework 4.x compiler was not found.")
    DIST.mkdir(exist_ok=True)
    bundle_assets()
    target = DIST / ("LocalTest.exe" if test else "Lanlet.exe")
    args = [
        str(compiler),
        "/nologo",
        "/codepage:65001",
        "/optimize+",
        "/platform:anycpu",
        "/out:" + str(target),
        "/r:System.Web.Extensions.dll",
        "/r:System.Windows.Forms.dll",
        "/r:System.Drawing.dll",
        "/win32icon:app.ico",
    ]
    args.extend(["/define:TEST", "/target:exe"] if test else ["/target:winexe"])
    args.extend("/resource:web/" + name + "," + name for name in ASSETS)
    subprocess.run(args + ["Main.cs", "Relay.cs", "DeviceTrust.cs", "History.cs", "ShortLink.cs"], cwd=ROOT, check=True)
    print(target.name, target.stat().st_size, "bytes")
    return target


def package(executable):
    archive = DIST / "Lanlet-Windows.zip"
    with ZipFile(archive, "w", compression=ZIP_DEFLATED, compresslevel=9) as z:
        z.write(executable, executable.name)
        z.write(ROOT / "LICENSE", "LICENSE")
        z.write(WEB / "licenses.txt", "licenses.txt")
        z.write(ROOT / "使用说明.txt", "使用说明.txt")
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    (DIST / "SHA256SUMS.txt").write_bytes(f"{digest}  {archive.name}\n".encode("ascii"))
    print(archive.name, digest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--test", action="store_true", help="Build a loopback-only test host")
    mode.add_argument(
        "--package", action="store_true", help="Also create a portable ZIP and checksum"
    )
    options = parser.parse_args()
    binary = compile_host(options.test)
    if options.package:
        package(binary)
