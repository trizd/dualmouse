"""Run from any directory with Python 3.10+. No network or packages required."""
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import urlsplit
from xml.etree import ElementTree as ET
import re

ROOT = Path(__file__).resolve().parents[1]
PUBLIC = ROOT / "site/public"
HOME = "https://dualmouse.com"
REPO = "https://github.com/trizd/dualmouse"
LATEST = REPO + "/releases/latest"


def check(ok, message):
    if not ok:
        raise SystemExit(message)


class Page(HTMLParser):
    def __init__(self):
        super().__init__()
        self.ids = set()
        self.links = []
        self.canonical = None

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if "id" in attrs:
            check(attrs["id"] not in self.ids, f"Duplicate ID {attrs['id']}")
            self.ids.add(attrs["id"])
        if attrs.get("rel") == "canonical":
            self.canonical = attrs.get("href")
        for key in ("href", "src"):
            if key in attrs:
                self.links.append(attrs[key])


def main():
    src = (ROOT / "src/Program.cs").read_text(encoding="utf8")
    version = re.search(r'AssemblyInformationalVersion\("(\d+\.\d+\.\d+)"\)', src)[1]
    for field in ("AssemblyVersion", "AssemblyFileVersion"):
        check(f'{field}("{version}.0")' in src, field + " mismatch")
    manifest = ET.parse(ROOT / "DualMouse.manifest")
    check(manifest.find("{*}assemblyIdentity").get("version") == version + ".0",
          "Manifest version mismatch")
    check(f"## [{version}]" in (ROOT / "CHANGELOG.md").read_text(encoding="utf8"),
          "Missing changelog entry")
    expected = {"index.html", "zh-CN/index.html", "404.html", "styles.css", "app.js",
                "_headers", "_redirects", "favicon.ico", "icon.svg", "robots.txt", "sitemap.xml",
                "settings-en.png", "settings-zh-CN.png"}
    files = {p.relative_to(PUBLIC).as_posix() for p in PUBLIC.rglob("*") if p.is_file()}
    check(files == expected, f"Review public file list: {files ^ expected}")
    pages = {"/": "index.html", "/zh-CN/": "zh-CN/index.html", "/404.html": "404.html"}
    for route, name in pages.items():
        page = Page()
        page.feed((PUBLIC / name).read_text(encoding="utf8"))
        if name != "404.html":
            check(page.canonical == HOME + route, f"{name}: wrong canonical URL")
            check(LATEST in page.links, f"{name}: missing release link")
        for link in page.links:
            url = urlsplit(link)
            if link.startswith("#"):
                check(url.fragment in page.ids, f"{name}: missing {link}")
            elif link.startswith("/"):
                check(link in pages or link[1:] in files, f"{name}: missing {link}")
            else:
                check(link in (HOME + "/", HOME + "/zh-CN/", REPO, LATEST,
                               REPO + "/blob/main/LICENSE", REPO + "/blob/main/SECURITY.md"),
                      f"{name}: review external URL {link}")
    urls = {n.text for n in ET.parse(PUBLIC / "sitemap.xml").iterfind(".//{*}loc")}
    check(urls == {HOME + "/", HOME + "/zh-CN/"}, "Sitemap mismatch")
    redirects = [line.split() for line in (PUBLIC / "_redirects").read_text().splitlines()]
    check(["/download", LATEST, "302"] in redirects, "Invalid download redirect")
    print(f"Verified v{version}, {len(files)} public files and {len(pages)} pages")


if __name__ == "__main__":
    main()
