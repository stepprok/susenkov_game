# -*- coding: utf-8 -*-
"""
Sušenkov Installer
------------------
Stáhne nejnovější release hry Sušenkov z GitHubu
(https://github.com/stepprok/susenkov_game/releases), zobrazí informace
o hře a licenci (v jazyce zvoleném uživatelem) a nainstaluje hru.

Jen standardní knihovna Pythonu (Tkinter) - nic se nemusí instalovat.
Archiv .7z se rozbalí přes py7zr / nainstalovaný 7-Zip / stažený 7zr.exe.

Poznámka k původní chybě "cannot access free variable 'e'":
vlákna tu NIKDY nevolají GUI přes lambda s proměnnou z `except ... as e`.
Vlákna jen posílají zprávy do fronty (queue) a GUI je v hlavním vlákně
zpracovává - všechny hodnoty se předávají jako data, ne jako closure.
"""

import base64
import json
import math
import os
import queue
import random
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import traceback
import urllib.error
import urllib.request
import webbrowser
import zipfile

import tkinter as tk
from tkinter import filedialog, messagebox, scrolledtext, ttk

# --------------------------------------------------------------------------
# Konstanty
# --------------------------------------------------------------------------
OWNER = "stepprok"
REPO = "susenkov_game"
REPO_URL = "https://github.com/%s/%s" % (OWNER, REPO)
API = "https://api.github.com/repos/%s/%s" % (OWNER, REPO)
USER_AGENT = "Susenkov-Installer/1.0"
SEVENZR_URL = "https://www.7-zip.org/a/7zr.exe"
APP_NAME = "Sušenkov"
IS_WIN = sys.platform == "win32"
NO_WINDOW = 0x08000000 if IS_WIN else 0

LANGS = [("cs", "Čeština"), ("sk", "Slovenčina")]

# --------------------------------------------------------------------------
# Texty (lokalizace)
# --------------------------------------------------------------------------
T = {
    "cs": {
        "window": "Sušenkov – Instalátor",
        "lang_title": "Jazyk instalátoru",
        "lang_prompt": "Vyberte jazyk, ve kterém se zobrazí instalátor, informace o hře a licence.",
        "next": "Další >",
        "back": "< Zpět",
        "cancel": "Zrušit",
        "install": "Nainstalovat",
        "finish": "Dokončit",
        "close": "Zavřít",
        "about_title": "O hře",
        "about_text": (
            "3D low-poly metroidvania plošinovka v Unity. Prozkoumávej Sušenkov, "
            "sbírej rozmetané sušenky, plň úkoly pro obyvatele, vylepšuj postavu "
            "a odhal příčinu výbuchu v továrně!\n\n"
            "Hra je stále ve vývoji. Instalátor stáhne nejnovější dostupnou verzi, "
            "což může být testovací build pro vývojáře - může obsahovat chyby "
            "a nedokončené funkce."
        ),
        "loading": "Zjišťuji nejnovější verzi na GitHubu…",
        "load_failed": "Nepodařilo se načíst informace z GitHubu:\n{err}",
        "retry": "Zkusit znovu",
        "latest": "Nejnovější verze: {tag}{pre}",
        "prerelease": " (pre-release / testovací)",
        "notes_label": "Poznámky k vydání (v originále, jak je napsal autor):",
        "license_title": "Licence",
        "license_name": "Licence: {name}",
        "license_note": "Text licence je zobrazen v původním znění, jak je zveřejněn na GitHubu.",
        "license_accept": "Souhlasím s licenčními podmínkami",
        "license_unavailable": (
            "Text licence se nepodařilo načíst přímo z GitHubu.\n"
            "Přečtěte si ji prosím na stránce projektu (tlačítko níže)."
        ),
        "open_browser": "Otevřít na GitHubu",
        "options_title": "Umístění a možnosti",
        "folder": "Složka pro instalaci:",
        "browse": "Procházet…",
        "sc_desktop": "Vytvořit zástupce na ploše",
        "sc_start": "Vytvořit zástupce v nabídce Start",
        "installing_title": "Instalace",
        "stage_dl": "Stahuji {name}…  {done} / {total}",
        "stage_dl_unknown": "Stahuji {name}…  {done}",
        "stage_extract": "Rozbaluji soubory…",
        "stage_copy": "Kopíruji soubory do cílové složky…",
        "stage_sc": "Vytvářím zástupce…",
        "stage_7z": "Stahuji nástroj pro rozbalení 7z…",
        "done_title": "Hotovo",
        "done_text": "Sušenkov {tag} byl úspěšně nainstalován do:\n{path}",
        "launch": "Spustit hru",
        "error_title": "Instalace se nezdařila",
        "error_text": "Něco se pokazilo:\n{err}",
        "cancel_confirm": "Opravdu chcete instalaci zrušit?",
        "bad_folder": "Zadejte platnou cílovou složku.",
        "no_asset": "V nejnovějším releasi nebyl nalezen žádný stažitelný archiv (.7z / .zip).",
        "no_release": "Na GitHubu nebyl nalezen žádný release.",
        "no_exe": "Hra byla rozbalena, ale nebyl v ní nalezen spouštěcí soubor .exe.",
        "no_7z": (
            "Archiv .7z se nepodařilo rozbalit. Nainstalujte si 7-Zip (7-zip.org) "
            "a zkuste to znovu.\nDetail: {err}"
        ),
        "unexpected": "Neočekávaná chyba: {err}",
    },
    "sk": {
        "window": "Sušenkov – Inštalátor",
        "lang_title": "Jazyk inštalátora",
        "lang_prompt": "Vyberte jazyk, v ktorom sa zobrazí inštalátor, informácie o hre a licencia.",
        "next": "Ďalej >",
        "back": "< Späť",
        "cancel": "Zrušiť",
        "install": "Nainštalovať",
        "finish": "Dokončiť",
        "close": "Zavrieť",
        "about_title": "O hre",
        "about_text": (
            "3D low-poly metroidvania plošinovka v Unity. Preskúmavaj Sušenkov, "
            "zbieraj rozmetané sušienky, plň úlohy pre obyvateľov, vylepšuj postavu "
            "a odhaľ príčinu výbuchu v továrni!\n\n"
            "Hra je stále vo vývoji. Inštalátor stiahne najnovšiu dostupnú verziu, "
            "čo môže byť testovací build pre vývojárov - môže obsahovať chyby "
            "a nedokončené funkcie."
        ),
        "loading": "Zisťujem najnovšiu verziu na GitHube…",
        "load_failed": "Nepodarilo sa načítať informácie z GitHubu:\n{err}",
        "retry": "Skúsiť znova",
        "latest": "Najnovšia verzia: {tag}{pre}",
        "prerelease": " (pre-release / testovacia)",
        "notes_label": "Poznámky k vydaniu (v origináli, v češtine, tak ako ich napísal autor):",
        "license_title": "Licencia",
        "license_name": "Licencia: {name}",
        "license_note": "Text licencie je zobrazený v pôvodnom znení, tak ako je zverejnený na GitHube.",
        "license_accept": "Súhlasím s licenčnými podmienkami",
        "license_unavailable": (
            "Text licencie sa nepodarilo načítať priamo z GitHubu.\n"
            "Prečítajte si ju prosím na stránke projektu (tlačidlo nižšie)."
        ),
        "open_browser": "Otvoriť na GitHube",
        "options_title": "Umiestnenie a možnosti",
        "folder": "Priečinok pre inštaláciu:",
        "browse": "Prehľadávať…",
        "sc_desktop": "Vytvoriť odkaz na ploche",
        "sc_start": "Vytvoriť odkaz v ponuke Štart",
        "installing_title": "Inštalácia",
        "stage_dl": "Sťahujem {name}…  {done} / {total}",
        "stage_dl_unknown": "Sťahujem {name}…  {done}",
        "stage_extract": "Rozbaľujem súbory…",
        "stage_copy": "Kopírujem súbory do cieľového priečinka…",
        "stage_sc": "Vytváram odkazy…",
        "stage_7z": "Sťahujem nástroj na rozbalenie 7z…",
        "done_title": "Hotovo",
        "done_text": "Sušenkov {tag} bol úspešne nainštalovaný do:\n{path}",
        "launch": "Spustiť hru",
        "error_title": "Inštalácia zlyhala",
        "error_text": "Niečo sa pokazilo:\n{err}",
        "cancel_confirm": "Naozaj chcete inštaláciu zrušiť?",
        "bad_folder": "Zadajte platný cieľový priečinok.",
        "no_asset": "V najnovšom release sa nenašiel žiadny archív na stiahnutie (.7z / .zip).",
        "no_release": "Na GitHube sa nenašiel žiadny release.",
        "no_exe": "Hra bola rozbalená, ale nenašiel sa v nej spúšťací súbor .exe.",
        "no_7z": (
            "Archív .7z sa nepodarilo rozbaliť. Nainštalujte si 7-Zip (7-zip.org) "
            "a skúste to znova.\nDetail: {err}"
        ),
        "unexpected": "Neočakávaná chyba: {err}",
    },
}


# --------------------------------------------------------------------------
# Pomocné funkce (bez GUI)
# --------------------------------------------------------------------------
class Cancelled(Exception):
    """Uživatel zrušil instalaci."""


class InstallError(Exception):
    """Chyba s klíčem do překladové tabulky; (key, detail)."""

    def __init__(self, key, detail=""):
        Exception.__init__(self, key)
        self.key = key
        self.detail = detail


def http_get(url, timeout=30):
    req = urllib.request.Request(
        url,
        headers={"User-Agent": USER_AGENT, "Accept": "application/vnd.github+json"},
    )
    return urllib.request.urlopen(req, timeout=timeout)


def http_get_json(url):
    try:
        with http_get(url) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except urllib.error.HTTPError as err:
        if err.code == 403:
            raise RuntimeError("HTTP 403 (GitHub API rate limit? Try again later.)")
        raise RuntimeError("HTTP %s %s" % (err.code, err.reason))
    except urllib.error.URLError as err:
        raise RuntimeError(str(err.reason))


def fmt_size(num):
    num = float(num)
    for unit in ("B", "KB", "MB", "GB"):
        if num < 1024 or unit == "GB":
            return ("%.0f %s" % (num, unit)) if unit == "B" else ("%.1f %s" % (num, unit))
        num /= 1024.0
    return "%.1f GB" % num


def clean_markdown(text):
    """Lehké očištění markdownu z release notes pro zobrazení v textovém poli."""
    out = []
    for line in (text or "").replace("\r\n", "\n").split("\n"):
        s = line.rstrip()
        stripped = s.lstrip()
        if stripped.startswith("#"):
            s = stripped.lstrip("#").strip().upper()
        elif stripped.startswith("- [ ]"):
            s = "☐ " + stripped[5:].strip()
        elif stripped.startswith("- [x]") or stripped.startswith("- [X]"):
            s = "☑ " + stripped[5:].strip()
        elif stripped.startswith("- "):
            s = "• " + stripped[2:]
        elif stripped.startswith(">"):
            s = stripped.lstrip("> ").strip()
        s = s.replace("**", "").replace("`", "")
        out.append(s)
    return "\n".join(out).strip()


def pick_asset(assets):
    """Vybere archiv hry: preferuje .7z, potom .zip, jinak první soubor."""
    for ext in (".7z", ".zip"):
        for a in assets:
            if a.get("name", "").lower().endswith(ext):
                return a
    return assets[0] if assets else None


def fetch_info():
    """Načte nejnovější release (včetně pre-release) a licenci z GitHubu."""
    # /releases/latest by ignoroval pre-release, ale všechny Sušenkov buildy
    # jsou pre-release, proto bereme seznam a první (nejnovější) záznam.
    releases = http_get_json(API + "/releases?per_page=10")
    releases = [r for r in releases if not r.get("draft")]
    if not releases:
        raise InstallError("no_release")
    rel = releases[0]
    asset = pick_asset(rel.get("assets", []))
    if asset is None:
        raise InstallError("no_asset")

    license_text, license_name, license_url = None, None, REPO_URL
    try:
        data = http_get_json(API + "/license")
        license_name = (data.get("license") or {}).get("name")
        license_url = data.get("html_url") or REPO_URL
        if data.get("content"):
            raw = base64.b64decode(data["content"])
            license_text = raw.decode("utf-8", errors="replace").strip()
    except Exception:
        pass  # licence se prostě zobrazí jako "nedostupná" + odkaz

    return {
        "tag": rel.get("tag_name", "?"),
        "name": rel.get("name") or rel.get("tag_name", "?"),
        "prerelease": bool(rel.get("prerelease")),
        "body": rel.get("body") or "",
        "asset_name": asset["name"],
        "asset_url": asset["browser_download_url"],
        "asset_size": asset.get("size", 0),
        "license_text": license_text,
        "license_name": license_name,
        "license_url": license_url,
    }


def run_quiet(cmd, **kw):
    return subprocess.run(
        cmd,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        creationflags=NO_WINDOW,
        **kw
    )


def find_7z():
    for name in ("7z", "7za", "7zr"):
        p = shutil.which(name)
        if p:
            return p
    if IS_WIN:
        for base in (os.environ.get("ProgramFiles"), os.environ.get("ProgramFiles(x86)")):
            if base:
                p = os.path.join(base, "7-Zip", "7z.exe")
                if os.path.isfile(p):
                    return p
    return None


class Installer:
    """Běží ve vlákně. S GUI komunikuje JEN přes frontu `q` (data, žádné lambdy)."""

    def __init__(self, info, target_dir, desktop_sc, start_sc, q, cancel_event):
        self.info = info
        self.target_dir = target_dir
        self.desktop_sc = desktop_sc
        self.start_sc = start_sc
        self.q = q
        self.cancel = cancel_event

    # -- pomocné
    def check(self):
        if self.cancel.is_set():
            raise Cancelled()

    def download(self, url, dest, stage_name):
        last = 0.0
        req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
        with urllib.request.urlopen(req, timeout=30) as resp, open(dest, "wb") as out:
            total = int(resp.headers.get("Content-Length") or 0) or self.info["asset_size"]
            done = 0
            while True:
                self.check()
                chunk = resp.read(65536)
                if not chunk:
                    break
                out.write(chunk)
                done += len(chunk)
                now = time.time()
                if now - last > 0.1:
                    last = now
                    self.q.put(("dl", stage_name, done, total))
            self.q.put(("dl", stage_name, done, total))

    def extract(self, archive, out_dir, tmp):
        os.makedirs(out_dir, exist_ok=True)
        if archive.lower().endswith(".zip"):
            with zipfile.ZipFile(archive) as zf:
                zf.extractall(out_dir)
            return
        if not archive.lower().endswith(".7z"):
            raise InstallError("no_7z", "unsupported archive type")

        # 1) py7zr, pokud je k dispozici
        try:
            import py7zr  # type: ignore

            with py7zr.SevenZipFile(archive, mode="r") as z:
                z.extractall(path=out_dir)
            return
        except ImportError:
            pass
        except Exception as exc:
            last_error = str(exc)
        else:
            last_error = ""

        # 2) nainstalovaný 7-Zip, 3) stažený 7zr.exe
        exe = find_7z()
        if exe is None and IS_WIN:
            self.q.put(("stage", "stage_7z"))
            exe = os.path.join(tmp, "7zr.exe")
            try:
                self.download(SEVENZR_URL, exe, "7zr.exe")
            except Cancelled:
                raise
            except Exception as exc:
                raise InstallError("no_7z", str(exc))
            self.q.put(("stage", "stage_extract"))
        if exe is None:
            raise InstallError("no_7z", "7z not found")

        res = run_quiet([exe, "x", archive, "-o" + out_dir, "-y"])
        if res.returncode >= 2:
            output = res.stdout.decode("utf-8", errors="replace")[-400:]
            raise InstallError("no_7z", output.strip())

    @staticmethod
    def flatten_root(path):
        """Když archiv obsahuje jen jednu složku, použije se její obsah."""
        while True:
            entries = os.listdir(path)
            if len(entries) == 1 and os.path.isdir(os.path.join(path, entries[0])):
                path = os.path.join(path, entries[0])
            else:
                return path

    @staticmethod
    def find_game_exe(folder):
        candidates = []
        for root, dirs, files in os.walk(folder):
            depth = os.path.relpath(root, folder).count(os.sep)
            if depth > 1:
                dirs[:] = []
                continue
            for f in files:
                low = f.lower()
                if low.endswith(".exe") and not low.startswith(("unitycrash", "7z", "uninstall")):
                    candidates.append(os.path.join(root, f))
        for c in candidates:
            if os.path.basename(c).lower() in ("sušenkov.exe", "susenkov.exe"):
                return c
        return candidates[0] if candidates else None

    def make_shortcut(self, kind, target, workdir):
        ps = (
            "$ws = New-Object -ComObject WScript.Shell\n"
            "$dir = [Environment]::GetFolderPath($env:SK_KIND)\n"
            "$lnk = $ws.CreateShortcut((Join-Path $dir ($env:SK_NAME + '.lnk')))\n"
            "$lnk.TargetPath = $env:SK_TARGET\n"
            "$lnk.WorkingDirectory = $env:SK_WORKDIR\n"
            "$lnk.Save()\n"
        )
        env = dict(os.environ)
        env.update(SK_KIND=kind, SK_NAME=APP_NAME, SK_TARGET=target, SK_WORKDIR=workdir)
        try:
            run_quiet(
                ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", ps],
                env=env,
                timeout=40,
            )
        except Exception:
            pass  # zástupce není kritický

    # -- hlavní tok
    def run(self):
        tmp = tempfile.mkdtemp(prefix="susenkov_inst_")
        try:
            info = self.info
            archive = os.path.join(tmp, info["asset_name"])
            self.download(info["asset_url"], archive, info["asset_name"])
            self.check()

            self.q.put(("stage", "stage_extract"))
            extracted = os.path.join(tmp, "extracted")
            self.extract(archive, extracted, tmp)
            self.check()

            self.q.put(("stage", "stage_copy"))
            src = self.flatten_root(extracted)
            os.makedirs(self.target_dir, exist_ok=True)
            shutil.copytree(src, self.target_dir, dirs_exist_ok=True)
            self.check()

            exe = self.find_game_exe(self.target_dir)
            if exe is None:
                raise InstallError("no_exe")

            try:
                with open(os.path.join(self.target_dir, "installed_version.txt"), "w", encoding="utf-8") as f:
                    f.write(info["tag"] + "\n")
            except OSError:
                pass

            if IS_WIN and (self.desktop_sc or self.start_sc):
                self.q.put(("stage", "stage_sc"))
                if self.desktop_sc:
                    self.make_shortcut("Desktop", exe, os.path.dirname(exe))
                if self.start_sc:
                    self.make_shortcut("Programs", exe, os.path.dirname(exe))

            self.q.put(("done", exe))
        except Cancelled:
            self.q.put(("cancelled",))
        except InstallError as exc:
            # hodnoty se posílají jako data - žádná closure na proměnnou `exc`
            self.q.put(("error", exc.key, exc.detail, ""))
        except Exception as exc:
            self.q.put(("error", "unexpected", str(exc), traceback.format_exc()))
        finally:
            shutil.rmtree(tmp, ignore_errors=True)


# --------------------------------------------------------------------------
# GUI
# --------------------------------------------------------------------------
PAGE_LANG, PAGE_ABOUT, PAGE_LICENSE, PAGE_OPTIONS, PAGE_INSTALL, PAGE_FINISH = range(6)

WIN_W, WIN_H = 800, 620
CARD_W, CARD_H = 664, 410
CARD_Y = 300
HDR_Y = 56
FRAME_MS = 25
SLIDE_FRAMES = 16
HDR_FRAMES = 18
SLIDE_D = CARD_W + 40  # vzdálenost, o kterou se karty vzájemně vytlačují


def ease_in_out(p):
    return 4 * p * p * p if p < 0.5 else 1 - (-2 * p + 2) ** 3 / 2


def ease_out_cubic(p):
    return 1 - (1 - p) ** 3


def make_cookie_sprite(size, variant):
    """Nakreslí sušenku s čokoládovými kousky do PhotoImage (bez Pillow)."""
    img = tk.PhotoImage(width=size, height=size)
    rng = random.Random(variant * 977 + size)
    r = size / 2.0
    cx = cy = r - 0.5
    chips = []
    for _ in range(max(3, size // 6)):
        a = rng.random() * 6.2832
        d = rng.random() * r * 0.62
        chips.append((cx + math.cos(a) * d, cy + math.sin(a) * d, max(1.1, size / 13.0)))
    for y in range(size):
        row = []
        for x in range(size):
            dist = math.hypot(x - cx, y - cy)
            if dist > r - 0.4:
                row.append(None)
                continue
            if dist > r - 2.2:
                col = "#8a5522"
            elif (x - cx) + (y - cy) < -r * 0.5:
                col = "#e9b56e"
            else:
                col = "#d99a4e"
            for qx, qy, qr in chips:
                if math.hypot(x - qx, y - qy) <= qr:
                    col = "#3b1f0e"
                    break
            row.append(col)
        x = 0
        while x < size:
            if row[x] is None:
                x += 1
                continue
            start = x
            while x < size and row[x] is not None:
                x += 1
            img.put("{" + " ".join(row[start:x]) + "}", to=(start, y))
    return img


def make_cookie_sprites():
    sprites = []
    for size in (16, 22, 30, 40, 54):
        for variant in range(3):
            sprites.append(make_cookie_sprite(size, variant))
    return sprites


class Cookie(object):
    __slots__ = ("item", "x", "y", "vx", "vy", "ay", "phase", "dphase", "amp", "temp")


class _Header(object):
    """Aby `self.header.config(text=...)` dál fungovalo i s nadpisem na plátně."""

    def __init__(self, app):
        self.app = app

    def config(self, text=""):
        self.app.bg.itemconfig(self.app.hdr_text, text=text)
        self.app.bg.itemconfig(self.app.hdr_shadow, text=text)


class App:
    def __init__(self, root):
        self.root = root
        self.q = queue.Queue()
        self.cancel_event = threading.Event()
        self.page = PAGE_LANG
        self.installing = False

        self.lang_var = tk.StringVar(value="cs")
        self.accept_var = tk.BooleanVar(value=False)
        default_dir = (
            os.path.join(os.environ.get("LOCALAPPDATA") or os.path.expanduser("~"), "Programs", "Susenkov")
            if IS_WIN
            else os.path.join(os.path.expanduser("~"), "Susenkov")
        )
        self.dir_var = tk.StringVar(value=default_dir)
        self.desktop_var = tk.BooleanVar(value=True)
        self.start_var = tk.BooleanVar(value=True)
        self.launch_var = tk.BooleanVar(value=True)

        self.info = None
        self.info_state = "loading"  # loading | ok | error
        self.info_error = ""
        self.result = {}

        root.geometry("%dx%d" % (WIN_W, WIN_H))
        root.resizable(False, False)
        root.protocol("WM_DELETE_WINDOW", self.on_cancel)

        # --- plátno s animovaným pozadím (padající sušenky) ---------------
        self.bg = tk.Canvas(root, width=WIN_W, height=WIN_H, highlightthickness=0, bd=0)
        self.bg.pack(fill="both", expand=True)
        bands = 60
        for i in range(bands):
            k = i / float(bands - 1)
            col = "#%02x%02x%02x" % (
                int(255 + (201 - 255) * k),
                int(233 + (138 - 233) * k),
                int(196 + (75 - 196) * k),
            )
            self.bg.create_rectangle(
                0, i * WIN_H / bands, WIN_W, (i + 1) * WIN_H / bands + 1, fill=col, width=0
            )

        # nadpis (stín + text) - animuje se při každém přechodu
        self.hdr_shadow = self.bg.create_text(
            WIN_W / 2 + 3, HDR_Y + 3, text="", font=("Segoe UI", 28, "bold"), fill="#5a3a1c"
        )
        self.hdr_text = self.bg.create_text(
            WIN_W / 2, HDR_Y, text="", font=("Segoe UI", 28, "bold"), fill="#fff3d6"
        )
        self.header = _Header(self)

        # karta s obsahem stránky (hnědý rámeček kolem)
        # dvě karty se střídají: nová vytlačí starou
        self.cards = []
        for i in range(2):
            card = tk.Frame(root, bg="#5a3a1c", padx=4, pady=4)
            content = ttk.Frame(card, padding=(16, 12))
            content.pack(fill="both", expand=True)
            win = self.bg.create_window(
                WIN_W / 2 if i == 0 else -3000, CARD_Y, window=card, width=CARD_W, height=CARD_H
            )
            self.cards.append((card, content, win))
        self.cur = 0
        self.card, self.content, self.card_win = self.cards[0]

        # tlačítka dole
        bar = tk.Frame(root, bg="#5a3a1c", padx=10, pady=8)
        self.btn_cancel = ttk.Button(bar, command=self.on_cancel)
        self.btn_cancel.pack(side="right")
        self.btn_next = ttk.Button(bar, command=self.on_next)
        self.btn_next.pack(side="right", padx=(0, 8))
        self.btn_back = ttk.Button(bar, command=self.on_back)
        self.btn_back.pack(side="right", padx=(0, 8))
        self.bg.create_window(WIN_W / 2, WIN_H - 36, window=bar, width=CARD_W + 8)

        # --- animace -----------------------------------------------------
        self.sprites = make_cookie_sprites()
        self.cookies = []
        self.frame = 0
        self.slide = None  # [t, start_x]
        self.hdr_anim = None  # t
        self.first_show = True

        self.start_info_fetch()
        self.show_page(PAGE_LANG)
        self.root.after(100, self.poll)
        self.root.after(FRAME_MS, self.tick)

    # -- překlady
    def t(self, key):
        return T[self.lang_var.get()][key]

    # -- animace: padající sušenky, přechody, nadpis ----------------------
    def spawn_cookie(self, initial=False, temp=False, x=None, y=None, vx=None, vy=None, ay=0.0):
        img = random.choice(self.sprites)
        size = img.width()
        c = Cookie()
        c.temp = temp
        c.x = random.uniform(0, WIN_W) if x is None else x
        if y is None:
            c.y = random.uniform(-20, WIN_H) if initial else random.uniform(-80, -size)
        else:
            c.y = y
        c.vx = random.uniform(-0.4, 0.4) if vx is None else vx
        c.vy = random.uniform(2.0, 3.6) + size / 18.0 if vy is None else vy
        c.ay = ay
        c.phase = random.uniform(0, 6.28)
        c.dphase = random.uniform(0.03, 0.08) if ay == 0.0 else 0.0
        c.amp = random.uniform(3, 10) if ay == 0.0 else 0.0
        c.item = self.bg.create_image(c.x, c.y, image=img)
        self.cookies.append(c)

    def burst_rain(self, n):
        """Hustý dočasný příval sušenek při přechodu mezi stránkami."""
        for _ in range(n):
            self.spawn_cookie(
                temp=True,
                y=random.uniform(-520, -20),
                vx=random.uniform(-1.5, 1.5),
                vy=random.uniform(8, 15),
            )

    def burst_explode(self, n):
        """Výbuch sušenek ze středu karty (na konci instalace)."""
        for _ in range(n):
            ang = random.uniform(0, 6.2832)
            sp = random.uniform(5, 15)
            self.spawn_cookie(
                temp=True,
                x=WIN_W / 2,
                y=CARD_Y,
                vx=math.cos(ang) * sp,
                vy=math.sin(ang) * sp - 6,
                ay=0.5,
            )

    def swap_cards(self):
        """Nová stránka se postaví do druhé karty; stará zůstane a bude vytlačena."""
        old_win = self.card_win
        self.cur = 1 - self.cur
        self.card, self.content, self.card_win = self.cards[self.cur]
        return old_win

    def start_transition(self, direction, old_win):
        self.slide = [0, direction, old_win]
        self.bg.coords(self.card_win, WIN_W / 2 + direction * SLIDE_D, CARD_Y)
        self.hdr_anim = 0
        self.burst_rain(45)

    def tick(self):
        try:
            bg = self.bg
            alive = []
            for c in self.cookies:
                c.vy += c.ay
                c.x += c.vx
                c.y += c.vy
                c.phase += c.dphase
                bg.coords(c.item, c.x + c.amp * math.sin(c.phase), c.y)
                if c.y > WIN_H + 60 or c.x < -80 or c.x > WIN_W + 80:
                    bg.delete(c.item)  # sušenky padají jen při přechodu
                    continue
                alive.append(c)
            self.cookies = alive

            # karty se vzájemně vytlačují (nová zatlačí starou ven)
            if self.slide is not None:
                self.slide[0] += 1
                p = min(1.0, self.slide[0] / float(SLIDE_FRAMES))
                e = ease_in_out(p)
                d = self.slide[1]
                old = self.slide[2]
                bg.coords(self.card_win, WIN_W / 2 + d * SLIDE_D * (1.0 - e), CARD_Y)
                if old is not None:
                    bg.coords(old, WIN_W / 2 - d * SLIDE_D * e, CARD_Y)
                if p >= 1.0:
                    bg.coords(self.card_win, WIN_W / 2, CARD_Y)
                    if old is not None:
                        bg.coords(old, -3000, CARD_Y)
                    self.slide = None

            # nadpis: klidně sjede dolů na své místo
            if self.hdr_anim is not None:
                self.hdr_anim += 1
                p = min(1.0, self.hdr_anim / float(HDR_FRAMES))
                y = -40 + (HDR_Y + 40) * ease_out_cubic(p)
                bg.coords(self.hdr_text, WIN_W / 2, y)
                bg.coords(self.hdr_shadow, WIN_W / 2 + 3, y + 3)
                if p >= 1.0:
                    self.hdr_anim = None
        except tk.TclError:
            return  # okno bylo zavřeno
        self.root.after(FRAME_MS, self.tick)

    # -- načtení informací z GitHubu (ve vlákně, výsledek přes frontu)
    def start_info_fetch(self):
        self.info_state = "loading"
        self.info_error = ""

        def worker(q):
            try:
                q.put(("info", fetch_info()))
            except InstallError as exc:
                q.put(("info_error", exc.key, exc.detail))
            except Exception as exc:
                q.put(("info_error", "unexpected", str(exc)))

        threading.Thread(target=worker, args=(self.q,), daemon=True).start()

    def error_text(self, key, detail):
        text = self.t(key)
        if "{err}" in text:
            text = text.format(err=detail)
        elif detail:
            text = text + "\n" + detail
        return text

    # -- zpracování zpráv z vláken
    def poll(self):
        try:
            while True:
                msg = self.q.get_nowait()
                self.handle(msg)
        except queue.Empty:
            pass
        self.root.after(100, self.poll)

    def handle(self, msg):
        kind = msg[0]
        if kind == "info":
            self.info = msg[1]
            self.info_state = "ok"
            if self.page in (PAGE_ABOUT, PAGE_LICENSE):
                self.show_page(self.page)
        elif kind == "info_error":
            self.info_state = "error"
            self.info_error = self.error_text(msg[1], msg[2])
            if self.page == PAGE_ABOUT:
                self.show_page(self.page)
        elif kind == "dl" and self.page == PAGE_INSTALL:
            _, name, done, total = msg
            if total:
                self.bar.config(mode="determinate", maximum=total)
                self.bar.stop()
                self.bar["value"] = min(done, total)
                text = self.t("stage_dl").format(name=name, done=fmt_size(done), total=fmt_size(total))
            else:
                self.set_indeterminate()
                text = self.t("stage_dl_unknown").format(name=name, done=fmt_size(done))
            self.status_var.set(text)
        elif kind == "stage" and self.page == PAGE_INSTALL:
            self.set_indeterminate()
            self.status_var.set(self.t(msg[1]))
        elif kind == "done":
            self.installing = False
            self.result = {"exe": msg[1]}
            self.show_page(PAGE_FINISH)
        elif kind == "cancelled":
            self.installing = False
            self.root.destroy()
        elif kind == "error":
            self.installing = False
            self.show_install_error(self.error_text(msg[1], msg[2]), msg[3])

    def set_indeterminate(self):
        if str(self.bar.cget("mode")) != "indeterminate":
            self.bar.config(mode="indeterminate")
            self.bar.start(12)

    # -- navigace
    def clear(self):
        for w in self.content.winfo_children():
            w.destroy()

    def set_buttons(self, back=False, next_text=None, next_enabled=True, cancel_text=None):
        self.btn_back.config(text=self.t("back"), state="normal" if back else "disabled")
        self.btn_next.config(
            text=next_text or self.t("next"), state="normal" if next_enabled else "disabled"
        )
        self.btn_cancel.config(text=cancel_text or self.t("cancel"))

    def show_page(self, page):
        old = self.page
        animate = self.first_show or page != old
        old_win = None
        if animate and not self.first_show:
            old_win = self.swap_cards()
        self.first_show = False
        self.page = page
        self.root.title(self.t("window"))
        self.clear()
        builder = [
            self.page_lang,
            self.page_about,
            self.page_license,
            self.page_options,
            self.page_install,
            self.page_finish,
        ][page]
        builder()
        if animate:
            self.start_transition(1 if page >= old else -1, old_win)
            if page == PAGE_FINISH:
                self.burst_explode(110)

    def on_back(self):
        if self.page in (PAGE_ABOUT, PAGE_LICENSE, PAGE_OPTIONS):
            self.show_page(self.page - 1)
        elif self.page == PAGE_INSTALL and not self.installing:
            self.show_page(PAGE_OPTIONS)

    def on_next(self):
        if self.page == PAGE_OPTIONS:
            folder = self.dir_var.get().strip()
            if not folder or not os.path.isabs(folder):
                messagebox.showwarning(self.t("window"), self.t("bad_folder"))
                return
            self.show_page(PAGE_INSTALL)
        elif self.page == PAGE_FINISH:
            self.finish()
        else:
            self.show_page(self.page + 1)

    def on_cancel(self):
        if self.page == PAGE_INSTALL and self.installing:
            if messagebox.askyesno(self.t("window"), self.t("cancel_confirm")):
                self.cancel_event.set()  # vlákno pošle "cancelled" a okno se zavře
            return
        self.root.destroy()

    def finish(self):
        exe = self.result.get("exe")
        if exe and self.launch_var.get():
            try:
                if IS_WIN:
                    os.startfile(exe)  # type: ignore[attr-defined]
                else:
                    subprocess.Popen([exe], cwd=os.path.dirname(exe))
            except Exception as exc:
                messagebox.showerror(self.t("window"), str(exc))
        self.root.destroy()

    # -- stránky
    def page_lang(self):
        self.header.config(text=self.t("lang_title"))
        ttk.Label(
            self.content,
            text=self.t("lang_prompt"),
            wraplength=600,
            justify="left",
        ).pack(anchor="w", pady=(0, 12))
        for code, name in LANGS:
            ttk.Radiobutton(
                self.content, text=name, value=code, variable=self.lang_var, command=self.refresh
            ).pack(anchor="w", pady=3)
        self.set_buttons(back=False)

    def refresh(self):
        self.show_page(self.page)

    def page_about(self):
        self.header.config(text=self.t("about_title"))
        ttk.Label(self.content, text=self.t("about_text"), wraplength=620, justify="left").pack(
            anchor="w", pady=(0, 10)
        )
        if self.info_state == "loading":
            ttk.Label(self.content, text=self.t("loading")).pack(anchor="w")
        elif self.info_state == "error":
            ttk.Label(
                self.content,
                text=self.t("load_failed").format(err=self.info_error),
                wraplength=620,
                justify="left",
                foreground="#b00020",
            ).pack(anchor="w", pady=(0, 8))
            ttk.Button(self.content, text=self.t("retry"), command=self.on_retry).pack(anchor="w")
        else:
            pre = self.t("prerelease") if self.info["prerelease"] else ""
            ttk.Label(
                self.content,
                text=self.t("latest").format(tag=self.info["tag"], pre=pre),
                font=("Segoe UI", 10, "bold"),
            ).pack(anchor="w")
            if self.info["body"]:
                ttk.Label(self.content, text=self.t("notes_label")).pack(anchor="w", pady=(10, 2))
                box = scrolledtext.ScrolledText(self.content, height=9, wrap="word")
                box.insert("1.0", clean_markdown(self.info["body"]))
                box.config(state="disabled")
                box.pack(fill="both", expand=True)
        self.set_buttons(back=True, next_enabled=(self.info_state == "ok"))

    def on_retry(self):
        self.start_info_fetch()
        self.show_page(PAGE_ABOUT)

    def page_license(self):
        self.header.config(text=self.t("license_title"))
        info = self.info or {}
        if info.get("license_name"):
            ttk.Label(
                self.content,
                text=self.t("license_name").format(name=info["license_name"]),
                font=("Segoe UI", 10, "bold"),
            ).pack(anchor="w")
        ttk.Label(self.content, text=self.t("license_note"), wraplength=620, justify="left").pack(
            anchor="w", pady=(0, 6)
        )
        box = scrolledtext.ScrolledText(self.content, height=12, wrap="word")
        box.insert("1.0", info.get("license_text") or self.t("license_unavailable"))
        box.config(state="disabled")
        box.pack(fill="both", expand=True)

        row = ttk.Frame(self.content)
        row.pack(fill="x", pady=(8, 0))
        ttk.Checkbutton(
            row, text=self.t("license_accept"), variable=self.accept_var, command=self.update_license_next
        ).pack(side="left")
        url = info.get("license_url") or REPO_URL
        ttk.Button(row, text=self.t("open_browser"), command=lambda u=url: webbrowser.open(u)).pack(
            side="right"
        )
        self.set_buttons(back=True, next_enabled=self.accept_var.get())

    def update_license_next(self):
        self.btn_next.config(state="normal" if self.accept_var.get() else "disabled")

    def page_options(self):
        self.header.config(text=self.t("options_title"))
        ttk.Label(self.content, text=self.t("folder")).pack(anchor="w")
        row = ttk.Frame(self.content)
        row.pack(fill="x", pady=(2, 14))
        ttk.Entry(row, textvariable=self.dir_var).pack(side="left", fill="x", expand=True)
        ttk.Button(row, text=self.t("browse"), command=self.browse).pack(side="left", padx=(8, 0))
        if IS_WIN:
            ttk.Checkbutton(self.content, text=self.t("sc_desktop"), variable=self.desktop_var).pack(
                anchor="w", pady=2
            )
            ttk.Checkbutton(self.content, text=self.t("sc_start"), variable=self.start_var).pack(
                anchor="w", pady=2
            )
        self.set_buttons(back=True, next_text=self.t("install"))

    def browse(self):
        chosen = filedialog.askdirectory(initialdir=self.dir_var.get() or None)
        if chosen:
            self.dir_var.set(os.path.normpath(chosen))

    def page_install(self):
        self.header.config(text=self.t("installing_title"))
        self.status_var = tk.StringVar(value="")
        ttk.Label(self.content, textvariable=self.status_var, wraplength=620, justify="left").pack(
            anchor="w", pady=(10, 8)
        )
        self.bar = ttk.Progressbar(self.content, mode="indeterminate", length=600)
        self.bar.pack(fill="x")
        self.bar.start(12)
        self.error_box = None
        self.set_buttons(back=False, next_enabled=False)

        self.cancel_event.clear()
        self.installing = True
        worker = Installer(
            self.info,
            os.path.normpath(self.dir_var.get().strip()),
            self.desktop_var.get() and IS_WIN,
            self.start_var.get() and IS_WIN,
            self.q,
            self.cancel_event,
        )
        threading.Thread(target=worker.run, daemon=True).start()

    def show_install_error(self, text, trace):
        self.header.config(text=self.t("error_title"))
        self.clear()
        ttk.Label(
            self.content, text=text, wraplength=620, justify="left", foreground="#b00020"
        ).pack(anchor="w", pady=(0, 8))
        if trace:
            box = scrolledtext.ScrolledText(self.content, height=10, wrap="word")
            box.insert("1.0", trace)
            box.config(state="disabled")
            box.pack(fill="both", expand=True)
        self.set_buttons(back=True, next_enabled=False, cancel_text=self.t("close"))

    def page_finish(self):
        self.header.config(text=self.t("done_title"))
        tag = self.info["tag"] if self.info else ""
        ttk.Label(
            self.content,
            text=self.t("done_text").format(tag=tag, path=os.path.normpath(self.dir_var.get().strip())),
            wraplength=620,
            justify="left",
        ).pack(anchor="w", pady=(0, 14))
        ttk.Checkbutton(self.content, text=self.t("launch"), variable=self.launch_var).pack(anchor="w")
        self.set_buttons(back=False, next_text=self.t("finish"))
        self.btn_cancel.config(state="disabled")


def main():
    if IS_WIN:
        try:
            import ctypes

            ctypes.windll.shcore.SetProcessDpiAwareness(1)
        except Exception:
            pass
    root = tk.Tk()

    def report_callback_exception(exc_type, exc_value, exc_tb):
        # Místo syrového traceback v konzoli ukáže srozumitelné okno.
        text = "".join(traceback.format_exception(exc_type, exc_value, exc_tb))
        try:
            messagebox.showerror("Sušenkov – Installer", text[-1500:])
        except Exception:
            print(text, file=sys.stderr)

    root.report_callback_exception = report_callback_exception
    try:
        ttk.Style().theme_use("vista" if IS_WIN else "clam")
    except tk.TclError:
        pass
    App(root)
    root.mainloop()


if __name__ == "__main__":
    main()