#!/usr/bin/env python3
"""
Builds a Unity-standard .unitypackage (.tar.gz) from this UPM repository and
optionally generates missing .meta files with deterministic 32-char hex GUIDs.
"""

import argparse
import hashlib
import io
import json
import os
import re
import sys
import tarfile
from pathlib import Path

PACKAGE_NAMESPACE = "com.ryo-qwq.vrc-asset-compresser"
UNITYPACKAGE_ROOT_PREFIX = "Assets/VrcAssetCompresser"

# Top-level entries from this UPM repository to include in .unitypackage
INCLUDE_TOP_DIRS = ["Editor"]
INCLUDE_TOP_FILES = ["README.md", "LICENSE"]

# Files/folders in UPM root that should also have .meta files for clean UPM import
UPM_META_FILES = ["package.json", "README.md", "LICENSE"]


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


def add_dir_to_tar(tar: tarfile.TarFile, arcname: str) -> None:
    info = tarfile.TarInfo(name=arcname)
    info.type = tarfile.DIRTYPE
    info.mode = 0o755
    info.mtime = 1700000000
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
    info.mtime = 1700000000
    info.uid = 0
    info.gid = 0
    info.uname = ""
    info.gname = ""
    tar.addfile(info, io.BytesIO(data))


def build_unitypackage(repo_root: Path, output_path: Path) -> int:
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

    output_path.parent.mkdir(parents=True, exist_ok=True)
    # Unity's .unitypackage importer expects standard USTAR format with explicit <guid> directory entries
    with tarfile.open(output_path, "w:gz", format=tarfile.USTAR_FORMAT) as tar:
        for unity_path, guid, meta_bytes, asset_bytes in entries:
            add_dir_to_tar(tar, guid)
            add_bytes_to_tar(tar, f"{guid}/pathname", (unity_path + "\n").encode("utf-8"))
            add_bytes_to_tar(tar, f"{guid}/asset.meta", meta_bytes)
            if asset_bytes is not None:
                add_bytes_to_tar(tar, f"{guid}/asset", asset_bytes)

    # Verify generated .unitypackage archive
    verify_unitypackage(output_path, len(entries))
    return len(entries)


def verify_unitypackage(package_path: Path, expected_count: int) -> None:
    grouped = {}
    with tarfile.open(package_path, "r:gz") as tar:
        for member in tar.getmembers():
            name = member.name.rstrip("/")
            parts = name.split("/")
            if len(parts) == 1 and member.isdir():
                guid = parts[0]
                if not re.fullmatch(r"[0-9a-f]{32}", guid):
                    raise ValueError(f"Invalid GUID directory in unitypackage: {guid}")
                grouped.setdefault(guid, set()).add("dir")
                continue
            if len(parts) != 2:
                raise ValueError(f"Unexpected tar member path: {member.name}")
            guid, kind = parts
            if not re.fullmatch(r"[0-9a-f]{32}", guid):
                raise ValueError(f"Invalid GUID directory in unitypackage: {guid}")
            grouped.setdefault(guid, set()).add(kind)

    if len(grouped) != expected_count:
        raise ValueError(f"Expected {expected_count} GUID entries, found {len(grouped)}")

    for guid, kinds in grouped.items():
        if "dir" not in kinds or "pathname" not in kinds or "asset.meta" not in kinds:
            raise ValueError(f"GUID {guid} missing dir/pathname/asset.meta: {kinds}")


def main() -> int:
    parser = argparse.ArgumentParser(description="Build .unitypackage and sync .meta files.")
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
    version = pkg_json.get("version", "0.1.0")
    output_path = Path(args.output) if args.output else (repo_root / "Dist~" / f"VrcAssetCompresser-v{version}.unitypackage")

    count = build_unitypackage(repo_root, output_path)
    print(f"Built & verified {output_path} ({count} entries, {output_path.stat().st_size} bytes)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
