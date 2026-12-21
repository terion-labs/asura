from io import BytesIO
from pathlib import Path
import stat
import tarfile
import tempfile
import unittest
import zipfile

from release_sizes import component, inventory


class ReleaseSizesTests(unittest.TestCase):
    def test_linux_browser_includes_graphics_and_shim(self):
        for filename in ("libEGL.so", "libGLESv2.so", "libvk_swiftshader.so",
                         "libvulkan.so.1", "vk_swiftshader_icd.json", "libexclr8cef.so"):
            with self.subTest(filename=filename):
                self.assertEqual(component(f"Asura/{filename}"), "Chromium")

    def test_zip_and_tar_count_payload_once_and_report_removed_components(self):
        with tempfile.TemporaryDirectory() as root:
            mac = Path(root) / "Asura.zip"
            linux = Path(root) / "Asura.tar.gz"
            with zipfile.ZipFile(mac, "w") as package:
                package.writestr("Asura.app/Contents/MacOS/libduckdb.dylib", b"x" * 60)
                package.writestr("Asura.app/Contents/Frameworks/Chromium Embedded Framework.framework/lib", b"a" * 200)
                package.writestr("__MACOSX/._Asura", b"ignored")
                link = zipfile.ZipInfo("Asura.app/Contents/MacOS/link")
                link.external_attr = stat.S_IFLNK << 16
                package.writestr(link, b"libduckdb.dylib")
            with tarfile.open(linux, "w:gz") as package:
                entry = tarfile.TarInfo("Asura-1-linux-x64/libcef.so")
                entry.size = 210
                package.addfile(entry, BytesIO(b"a" * entry.size))
                link = tarfile.TarInfo("alias")
                link.type = tarfile.LNKTYPE
                link.linkname = entry.name
                package.addfile(link)
            first = inventory(mac)
            self.assertEqual(first["payloadBytes"], 260)
            self.assertEqual(first["components"]["DuckDB"]["zipBytes"], 60)
            self.assertEqual(inventory(mac, first)["components"]["Chromium"]["zipDelta"], 0)
            self.assertEqual(first["downloadBytes"], mac.stat().st_size)
            self.assertNotIn("payloadDelta", first)
            second = inventory(linux, first)
            self.assertEqual(second["payloadDelta"], -50)
            self.assertNotIn("zipBytes", second["components"]["Chromium"])
            self.assertEqual(second["components"]["Chromium"]["delta"], 10)
            self.assertEqual(second["components"]["DuckDB"]["delta"], -60)
            self.assertLess(second["components"]["Chromium"]["deflateBytes"], 210)
            self.assertEqual(second["downloadDelta"], linux.stat().st_size - mac.stat().st_size)
