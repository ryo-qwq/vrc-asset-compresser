#!/usr/bin/env python3
"""
Builds a Unity-standard .unitypackage (.tar.gz) from this UPM repository and
optionally generates missing .meta files with deterministic 32-char hex GUIDs.
"""

import argparse
import gzip
import hashlib
import io
import json
import os
import re
import sys
import tarfile
import zipfile
from pathlib import Path

PACKAGE_NAMESPACE = "com.ryo-qwq.vrc-asset-compresser"
UNITYPACKAGE_ROOT_PREFIX = "Assets/VrcAssetCompresser"
ARCHIVE_MTIME = 1700000000

# Top-level entries from this UPM repository to include in .unitypackage
INCLUDE_TOP_DIRS = ["Editor"]
INCLUDE_TOP_FILES = ["README.md", "LICENSE"]

# Files/folders in UPM root that should also have .meta files for clean UPM import
UPM_META_FILES = ["package.json", "README.md", "LICENSE", "vpm.json"]

VPM_REPO_ID = "com.ryo-qwq.vrc-asset-compresser.vpm"
VPM_REPO_NAME = "VRC Asset Compresser VPM Repository"
VPM_REPO_URL = "https://raw.githubusercontent.com/ryo-qwq/vrc-asset-compresser/main/vpm.json"
GITHUB_RELEASE_BASE = "https://github.com/ryo-qwq/vrc-asset-compresser/releases/download"
VPM_ZIP_FIXED_TIME = (2026, 1, 1, 0, 0, 0)


def deterministic_guid(rel_posix_path: str) -> str:
    digest = hashlib.md5(f"{PACKAGE_NAMESPACE}:{rel_posix_path}".encode("utf-8")).hexdigest()
    return digest.lower()


def extract_guid_from_meta(meta_path: Path) -> str:
    text = meta_path.read_text(encoding="utf-8")
    match = re.search(r"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$", text)
    if not match:
        raise ValueError(f"Could not find valid 32-hex guid in {meta_path}")
    return match.group(1).lower()


def render_meta(rel_posix_path: str, is_dir: bool, guid: str) -> str:
    if is_dir:
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "folderAsset: yes\n"
            "DefaultImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    ext = Path(rel_posix_path).suffix.lower()
    if ext == ".cs":
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "MonoImporter:\n"
            "  externalObjects: {}\n"
            "  serializedVersion: 2\n"
            "  defaultReferences: []\n"
            "  executionOrder: 0\n"
            "  icon: {instanceID: 0}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )
    if ext == ".asmdef":
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "AssemblyDefinitionImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TextScriptImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def ensure_meta(repo_root: Path, target: Path) -> Path:
    meta_path = Path(str(target) + ".meta")
    if not meta_path.exists():
        rel = target.relative_to(repo_root).as_posix()
        guid = deterministic_guid(rel)
        meta_path.write_text(render_meta(rel, target.is_dir(), guid), encoding="utf-8", newline="\n")
    return meta_path


def sync_all_metas(repo_root: Path) -> int:
    created = 0

    for fname in UPM_META_FILES:
        fpath = repo_root / fname
        if fpath.exists():
            meta_path = Path(str(fpath) + ".meta")
            if not meta_path.exists():
                ensure_meta(repo_root, fpath)
                created += 1

    for dname in INCLUDE_TOP_DIRS:
        root_dir = repo_root / dname
        if not root_dir.exists():
            continue
        if not Path(str(root_dir) + ".meta").exists():
            ensure_meta(repo_root, root_dir)
            created += 1

        for dirpath, dirnames, filenames in os.walk(root_dir):
            dirnames[:] = sorted(d for d in dirnames if not d.endswith("~") and not d.startswith("."))
            for d in dirnames:
                dp = Path(dirpath) / d
                if not Path(str(dp) + ".meta").exists():
                    ensure_meta(repo_root, dp)
                    created += 1
            for f in sorted(filenames):
                if f.endswith(".meta") or f.startswith("."):
                    continue
                fp = Path(dirpath) / f
                if not Path(str(fp) + ".meta").exists():
                    ensure_meta(repo_root, fp)
                    created += 1

    return created


def collect_entries(repo_root: Path):
    sync_all_metas(repo_root)

    entries = []  # list of (unity_asset_path, guid, meta_bytes, asset_bytes_or_None)

    # Root folder Assets/VrcAssetCompresser
    root_guid = deterministic_guid(UNITYPACKAGE_ROOT_PREFIX)
    root_meta = render_meta(UNITYPACKAGE_ROOT_PREFIX, True, root_guid).encode("utf-8")
    entries.append((UNITYPACKAGE_ROOT_PREFIX, root_guid, root_meta, None))

    # Top-level included files (README.md, LICENSE)
    for fname in INCLUDE_TOP_FILES:
        fpath = repo_root / fname
        if not fpath.exists():
            continue
        meta_path = ensure_meta(repo_root, fpath)
        guid = extract_guid_from_meta(meta_path)
        unity_path = f"{UNITYPACKAGE_ROOT_PREFIX}/{fname}"
        entries.append((unity_path, guid, meta_path.read_bytes(), fpath.read_bytes()))

    # Included directories (Editor/...)
    for dname in INCLUDE_TOP_DIRS:
        top_dir = repo_root / dname
        if not top_dir.exists():
            continue

        top_meta = ensure_meta(repo_root, top_dir)
        entries.append((f"{UNITYPACKAGE_ROOT_PREFIX}/{dname}", extract_guid_from_meta(top_meta), top_meta.read_bytes(), None))

        for dirpath, dirnames, filenames in os.walk(top_dir):
            dirnames[:] = sorted(d for d in dirnames if not d.endswith("~") and not d.startswith("."))
            for d in dirnames:
                dp = Path(dirpath) / d
                rel = dp.relative_to(repo_root).as_posix()
                mp = ensure_meta(repo_root, dp)
                entries.append((f"{UNITYPACKAGE_ROOT_PREFIX}/{rel}", extract_guid_from_meta(mp), mp.read_bytes(), None))
            for f in sorted(filenames):
                if f.endswith(".meta") or f.startswith("."):
                    continue
                fp = Path(dirpath) / f
                rel = fp.relative_to(repo_root).as_posix()
                mp = ensure_meta(repo_root, fp)
                entries.append((f"{UNITYPACKAGE_ROOT_PREFIX}/{rel}", extract_guid_from_meta(mp), mp.read_bytes(), fp.read_bytes()))

    # Ensure no duplicate GUIDs
    seen_guids = set()
    for unity_path, guid, _, _ in entries:
        if guid in seen_guids:
            raise ValueError(f"Duplicate GUID detected: {guid} ({unity_path})")
        seen_guids.add(guid)

    return entries


def add_dir_to_tar(tar: tarfile.TarFile, arcname: str) -> None:
    info = tarfile.TarInfo(name=arcname)
    info.type = tarfile.DIRTYPE
    info.mode = 0o755
    info.mtime = ARCHIVE_MTIME
    info.uid = 0
    info.gid = 0
    info.uname = ""
    info.gname = ""
    tar.addfile(info)


def add_bytes_to_tar(tar: tarfile.TarFile, arcname: str, data: bytes) -> None:
    info = tarfile.TarInfo(name=arcname)
    info.type = tarfile.REGTYPE
    info.size = len(data)
    info.mode = 0o644
    info.mtime = ARCHIVE_MTIME
    info.uid = 0
    info.gid = 0
    info.uname = ""
    info.gname = ""
    tar.addfile(info, io.BytesIO(data))


def build_unitypackage(repo_root: Path, output_path: Path, entries=None) -> int:
    if entries is None:
        entries = collect_entries(repo_root)

    output_path.parent.mkdir(parents=True, exist_ok=True)
    # Match genuine Unity ExportPackage format:
    # - Outer gzip wrapper containing original filename "archtemp.tar"
    # - Inner GNU tar (ustar  \0) with ./ root and ./<guid>/ entries
    # - Verbatim <guid>/pathname bytes with NO trailing newline
    with open(output_path, "wb") as raw_file:
        with gzip.GzipFile(
            filename="archtemp.tar",
            mode="wb",
            fileobj=raw_file,
            mtime=ARCHIVE_MTIME,
            compresslevel=9,
        ) as gz:
            with tarfile.open(fileobj=gz, mode="w", format=tarfile.GNU_FORMAT) as tar:
                add_dir_to_tar(tar, "./")
                for unity_path, guid, meta_bytes, asset_bytes in entries:
                    add_dir_to_tar(tar, f"./{guid}/")
                    add_bytes_to_tar(tar, f"./{guid}/asset.meta", meta_bytes)
                    add_bytes_to_tar(tar, f"./{guid}/pathname", unity_path.encode("utf-8"))
                    if asset_bytes is not None:
                        add_bytes_to_tar(tar, f"./{guid}/asset", asset_bytes)

    # Verify generated .unitypackage archive
    verify_unitypackage(output_path, len(entries))
    return len(entries)


def verify_unitypackage(package_path: Path, expected_count: int) -> None:
    raw_head = package_path.read_bytes()[:64]
    if not raw_head.startswith(b"\x1f\x8b\x08\x08") or b"archtemp.tar\x00" not in raw_head:
        raise ValueError(f"Missing Unity archtemp.tar gzip header in {package_path}")

    grouped = {}
    with tarfile.open(package_path, "r:gz") as tar:
        for member in tar.getmembers():
            raw_name = member.name
            if raw_name in (".", "./"):
                if not member.isdir():
                    raise ValueError(f"Root tar entry must be directory: {raw_name}")
                continue

            stripped = raw_name[2:] if raw_name.startswith("./") else raw_name
            stripped = stripped.rstrip("/")
            parts = stripped.split("/")

            if len(parts) == 1 and member.isdir():
                guid = parts[0]
                if not re.fullmatch(r"[0-9a-f]{32}", guid):
                    raise ValueError(f"Invalid GUID directory in unitypackage: {guid}")
                grouped.setdefault(guid, set()).add("dir")
                continue

            if len(parts) != 2:
                raise ValueError(f"Unexpected tar member path: {raw_name}")

            guid, kind = parts
            if not re.fullmatch(r"[0-9a-f]{32}", guid):
                raise ValueError(f"Invalid GUID directory in unitypackage: {guid}")
            grouped.setdefault(guid, set()).add(kind)

            if kind == "pathname":
                pathname_bytes = tar.extractfile(member).read()
                if b"\n" in pathname_bytes or b"\r" in pathname_bytes:
                    raise ValueError(f"pathname must not contain newline characters: {pathname_bytes!r}")
                pathname_str = pathname_bytes.decode("utf-8")
                if not pathname_str.startswith(UNITYPACKAGE_ROOT_PREFIX):
                    raise ValueError(f"Unexpected pathname prefix: {pathname_str}")

    if len(grouped) != expected_count:
        raise ValueError(f"Expected {expected_count} GUID entries, found {len(grouped)}")

    for guid, kinds in grouped.items():
        if "dir" not in kinds or "pathname" not in kinds or "asset.meta" not in kinds:
            raise ValueError(f"GUID {guid} missing dir/pathname/asset.meta: {kinds}")


def build_assets_folder_zip(repo_root: Path, output_zip_path: Path, entries=None) -> int:
    if entries is None:
        entries = collect_entries(repo_root)

    output_zip_path.parent.mkdir(parents=True, exist_ok=True)
    written = 0
    with zipfile.ZipFile(output_zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for unity_path, _, meta_bytes, asset_bytes in entries:
            if not unity_path.startswith("Assets/"):
                continue
            rel_under_assets = unity_path[len("Assets/"):]
            if asset_bytes is not None:
                zf.writestr(rel_under_assets, asset_bytes)
                written += 1
            zf.writestr(rel_under_assets + ".meta", meta_bytes)
            written += 1

    with zipfile.ZipFile(output_zip_path, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            raise ValueError(f"Corrupt ZIP entry in fallback package: {bad}")

    return written


def build_vpm_zip(repo_root: Path, version: str, output_zip_path: Path):
    sync_all_metas(repo_root)

    arc_files = {}
    for fname in ["package.json", "README.md", "LICENSE"]:
        fpath = repo_root / fname
        meta_path = repo_root / f"{fname}.meta"
        if fpath.exists():
            arc_files[fname] = fpath.read_bytes()
        if meta_path.exists():
            arc_files[f"{fname}.meta"] = meta_path.read_bytes()

    editor_root = repo_root / "Editor"
    editor_meta = repo_root / "Editor.meta"
    if editor_meta.exists():
        arc_files["Editor.meta"] = editor_meta.read_bytes()

    for dirpath, dirnames, filenames in os.walk(editor_root):
        dirnames[:] = sorted(d for d in dirnames if not d.endswith("~") and not d.startswith("."))
        for d in dirnames:
            meta_p = Path(dirpath) / f"{d}.meta"
            if meta_p.exists():
                arc_files[meta_p.relative_to(repo_root).as_posix()] = meta_p.read_bytes()

        for f in sorted(filenames):
            if f.endswith(".meta") or f.startswith("."):
                continue
            fp = Path(dirpath) / f
            mp = Path(dirpath) / f"{f}.meta"
            arc_files[fp.relative_to(repo_root).as_posix()] = fp.read_bytes()
            if mp.exists():
                arc_files[mp.relative_to(repo_root).as_posix()] = mp.read_bytes()

    output_zip_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(output_zip_path, "w") as zf:
        for arcname in sorted(arc_files.keys()):
            zi = zipfile.ZipInfo(filename=arcname, date_time=VPM_ZIP_FIXED_TIME)
            zi.compress_type = zipfile.ZIP_DEFLATED
            zi.create_system = 3
            zi.external_attr = 0o644 << 16
            zf.writestr(zi, arc_files[arcname], compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)

    with zipfile.ZipFile(output_zip_path, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            raise ValueError(f"Corrupt ZIP entry in VPM package: {bad}")
        names = set(zf.namelist())
        for req in ("package.json", "Editor/VrcAssetCompresser.Editor.asmdef", "Editor/VrcAssetCompresser.Editor.asmdef.meta"):
            if req not in names:
                raise ValueError(f"Missing required entry in VPM zip: {req}")

    sha256_hex = hashlib.sha256(output_zip_path.read_bytes()).hexdigest()
    return len(arc_files), sha256_hex


def update_vpm_json(repo_root: Path, pkg_json: dict, version: str, vpm_zip_filename: str, zip_sha256: str) -> Path:
    vpm_path = repo_root / "vpm.json"
    pkg_name = pkg_json.get("name", PACKAGE_NAMESPACE)

    existing_versions = {}
    if vpm_path.exists():
        try:
            old_vpm = json.loads(vpm_path.read_text(encoding="utf-8"))
            existing_versions = (
                old_vpm.get("packages", {})
                .get(pkg_name, {})
                .get("versions", {})
            )
            if not isinstance(existing_versions, dict):
                existing_versions = {}
        except Exception:
            existing_versions = {}

    version_entry = dict(pkg_json)
    version_entry["version"] = version
    version_entry["url"] = f"{GITHUB_RELEASE_BASE}/v{version}/{vpm_zip_filename}"
    version_entry["zipSHA256"] = zip_sha256
    version_entry.setdefault("vpmDependencies", {})
    version_entry["legacyFolders"] = {
        r"Assets\VrcAssetCompresser": deterministic_guid(UNITYPACKAGE_ROOT_PREFIX)
    }

    existing_versions[version] = version_entry

    vpm_doc = {
        "name": VPM_REPO_NAME,
        "author": pkg_json.get("author", {}).get("name", "ryo-qwq"),
        "url": VPM_REPO_URL,
        "id": VPM_REPO_ID,
        "packages": {
            pkg_name: {
                "versions": existing_versions
            }
        }
    }

    vpm_path.write_text(json.dumps(vpm_doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    return vpm_path


def main() -> int:
    parser = argparse.ArgumentParser(description="Build .unitypackage, AssetsFolder.zip, VPM package zip, vpm.json, and sync .meta files.")
    parser.add_argument("--repo-root", default=str(Path(__file__).resolve().parents[1]))
    parser.add_argument("--output", default=None)
    parser.add_argument("--sync-meta-only", action="store_true")
    args = parser.parse_args()

    repo_root = Path(args.repo_root).resolve()
    if args.sync_meta_only:
        created = sync_all_metas(repo_root)
        print(f"Synced .meta files (created {created}).")
        return 0

    pkg_json = json.loads((repo_root / "package.json").read_text(encoding="utf-8"))
    pkg_name = pkg_json.get("name", PACKAGE_NAMESPACE)
    version = pkg_json.get("version", "0.3.0")
    output_path = Path(args.output) if args.output else (repo_root / "Dist~" / f"VrcAssetCompresser-v{version}.unitypackage")
    fallback_zip_path = output_path.parent / f"VrcAssetCompresser-v{version}-AssetsFolder.zip"
    vpm_zip_filename = f"{pkg_name}-{version}.zip"
    vpm_zip_path = output_path.parent / vpm_zip_filename

    entries = collect_entries(repo_root)
    count = build_unitypackage(repo_root, output_path, entries)
    zip_entries = build_assets_folder_zip(repo_root, fallback_zip_path, entries)
    vpm_entries, vpm_sha256 = build_vpm_zip(repo_root, version, vpm_zip_path)
    vpm_json_path = update_vpm_json(repo_root, pkg_json, version, vpm_zip_filename, vpm_sha256)
    created_metas = sync_all_metas(repo_root)

    print(f"Built & verified {output_path} ({count} entries, {output_path.stat().st_size} bytes)")
    print(f"Built & verified {fallback_zip_path} ({zip_entries} files, {fallback_zip_path.stat().st_size} bytes)")
    print(f"Built & verified {vpm_zip_path} ({vpm_entries} files, {vpm_zip_path.stat().st_size} bytes, sha256={vpm_sha256})")
    print(f"Updated {vpm_json_path} (synced {created_metas} new .meta files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
