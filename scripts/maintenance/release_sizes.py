"""Compare the shipped portable payloads and actual download sizes across releases."""

import argparse
import json
from pathlib import Path, PurePosixPath
import re
import stat
import tarfile
import zipfile
import zlib


def component(filename):
    path = PurePosixPath(filename.lower())
    name = path.name
    if "chromium embedded framework.framework" in path.parts or name in (
            "libcef.so", "icudtl.dat", "v8_context_snapshot.bin", "chrome-sandbox",
            "asura-cef-helper", "snapshot_blob.bin", "libegl.so", "libglesv2.so",
            "libvk_swiftshader.so", "libvulkan.so.1", "vk_swiftshader_icd.json",
            "libexclr8cef.so", "libexclr8cef.dylib") or name.endswith(".pak"):
        return "Chromium"
    if name in ("libduckdb.so", "libduckdb.dylib"):
        return "DuckDB"
    if name.startswith("magick.native"):
        return "ImageMagick"
    if name == "asura-sql-language":
        return "SQL language worker"
    if name in ("asura", "asura.dll"):
        return "Application"
    if "runtimes" in path.parts:
        return "Other runtimes"
    if name.endswith(".dll"):
        return "Managed libraries"
    return "Other"


def inventory(archive, previous=None):
    """Sum regular-file bytes once. Estimate compression identically for ZIP and tar."""
    totals = {}

    def count(filename, stream, zip_bytes=None):
        group = totals.setdefault(component(filename), {"bytes": 0, "deflateBytes": 0})
        if zip_bytes is not None:
            group["zipBytes"] = group.get("zipBytes", 0) + zip_bytes
        encoder = zlib.compressobj(level=6, wbits=-15)
        while block := stream.read(1024 * 1024):
            group["bytes"] += len(block)
            group["deflateBytes"] += len(encoder.compress(block))
        group["deflateBytes"] += len(encoder.flush())

    if archive.suffix == ".zip":
        with zipfile.ZipFile(archive) as bundle:
            for item in bundle.infolist():
                if item.is_dir() or item.filename.startswith("__MACOSX/") or stat.S_ISLNK(item.external_attr >> 16):
                    continue
                with bundle.open(item) as stream:
                    count(item.filename, stream, item.compress_size)
    else:
        with tarfile.open(archive, "r|gz") as bundle:
            for item in bundle:
                if item.isfile():
                    with bundle.extractfile(item) as stream:
                        count(item.name, stream)

    if not totals:
        raise ValueError(f"No payload in {archive.name}")
    result = {
        "downloadBytes": archive.stat().st_size,
        "payloadBytes": sum(item["bytes"] for item in totals.values()),
        "components": totals,
    }
    if previous:
        result["downloadDelta"] = result["downloadBytes"] - previous["downloadBytes"]
        result["payloadDelta"] = result["payloadBytes"] - previous["payloadBytes"]
        for name in totals.keys() | previous["components"].keys():
            group = totals.setdefault(name, {"bytes": 0, "deflateBytes": 0})
            old = previous["components"].get(name, {})
            if "zipBytes" in group and "zipBytes" in old:
                group["zipDelta"] = group["zipBytes"] - old["zipBytes"]
            group["delta"] = group["bytes"] - old.get("bytes", 0)
            group["deflateDelta"] = group["deflateBytes"] - old.get("deflateBytes", 0)
    return result


def mib(size, *, signed=False):
    if size is None:
        return "—"
    return format(size / (1024 * 1024), "+.2f" if signed else ".2f")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("archives", nargs="+", type=Path)
    args = parser.parse_args()
    old = {}
    if args.baseline:
        old = json.loads(args.baseline.read_text(encoding="utf-8"))
        if old["schema"] != 1 or not re.fullmatch(r"v\d+\.\d+\.\d+", old["tag"]):
            raise ValueError("Invalid previous release size report")

    result = {"schema": 1, "tag": args.tag, "comparedTo": old.get("tag"), "archives": {}}
    print("## Release sizes (MiB)\n")
    print(f"Compared with {old['tag']}." if old else "First available inventory. No prior comparison.")
    print("Download sizes are measured. Component compression uses per-file raw DEFLATE estimates."
          " Payload totals exclude links and ZIP resource metadata.\n")
    for archive in args.archives:
        previous = old.get("archives", {}).get(archive.name)
        report = inventory(archive, previous)
        result["archives"][archive.name] = report
        print(f"### {archive.name}\n")
        print(f"Download {mib(report['downloadBytes'])} ({mib(report.get('downloadDelta'), signed=True)}) · "
              f"payload {mib(report['payloadBytes'])} ({mib(report.get('payloadDelta'), signed=True)})\n")
        print("| Component | Payload | Change | DEFLATE estimate | Change |\n"
              "| --- | ---: | ---: | ---: | ---: |")
        for name, item in sorted(report["components"].items(), key=lambda row: -row[1]["bytes"]):
            if re.fullmatch(r"[A-Za-z ]{1,40}", name):
                print(f"| {name} | {mib(item['bytes'])} | {mib(item.get('delta'), signed=True)} "
                      f"| {mib(item['deflateBytes'])} | {mib(item.get('deflateDelta'), signed=True)} |")
        print()
    args.output.write_text(json.dumps(result, indent=2, sort_keys=True) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
