#!/usr/bin/env python3
"""Assemble GameData/VolumetricFXReconfigured: the built DLL, the shader bundle and the docs.

Usage:
    python3 tools/package.py              build/GameData/VolumetricFXReconfigured + release/VolumetricFXReconfigured-<version>.zip
    python3 tools/package.py --deploy     ...and copy it into the KSP install from config.local.json ("kspRoot")

Layout of the package (VFX Reconfigured 1.0 is an addon: VEFX and VGFX are installed separately):
    Plugins/VolumetricFXReconfigured.dll       the plugin (tools/build.py)
    Assets/vfxr-windows.unity3d                its shaders (tools/shaders.py --target windows)
    LICENSE, CREDITS.md, README.md, CHANGELOG.md
"""
import argparse, json, re, shutil, sys, zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import localconfig

ROOT = Path(__file__).resolve().parents[1]
NAME = 'VolumetricFXReconfigured'
OVERLAY = ROOT / 'package'   # hand-written files shipped in the package (README, CHANGELOG)


def version():
    m = re.search(r'AssemblyInformationalVersion\("([^"]+)"\)', (ROOT / 'src' / 'AssemblyInfo.cs').read_text())
    return m.group(1) if m else '0.0.0'


def copy(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def assemble(out, allow_missing_bundle):
    shutil.rmtree(out, ignore_errors=True)
    dll = ROOT / 'build' / (NAME + '.dll')
    if not dll.exists():
        sys.exit('build/' + NAME + '.dll not found: run tools/build.py first.')
    copy(dll, out / 'Plugins' / dll.name)

    # The shader bundle (tools/shaders.py: build/shader-bundles/<target>/vfxr-<target>.unity3d).
    bundles = []
    for target in ('windows', 'mac'):
        b = ROOT / 'build' / 'shader-bundles' / target / f'vfxr-{target}.unity3d'
        if b.exists() and b.read_bytes()[:7] == b'UnityFS':
            copy(b, out / 'Assets' / b.name)
            bundles.append(target)
    if 'windows' not in bundles:
        msg = 'No shader bundle (build/shader-bundles/windows/vfxr-windows.unity3d): ' \
              'run tools/make.py on Windows (it builds it with Unity 2019.4.18f1).'
        if not allow_missing_bundle:
            sys.exit(msg)
        print('WARNING: ' + msg + ' Packaging without it: only the sparks are drawn.')

    copy(ROOT / 'LICENSE', out / 'LICENSE')
    copy(ROOT / 'CREDITS.md', out / 'CREDITS.md')
    if OVERLAY.exists():
        for f in OVERLAY.rglob('*'):
            if f.is_file():
                copy(f, out / f.relative_to(OVERLAY))
    return bundles


def make_zip(out, ver):
    release = ROOT / 'release'
    release.mkdir(exist_ok=True)
    z = release / f'{NAME}-{ver}.zip'
    if z.exists():
        z.unlink()
    with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as zf:
        for f in sorted(out.rglob('*')):
            if f.is_file():
                zf.write(f, (Path(NAME) / f.relative_to(out)).as_posix())
    return z


def deploy(out):
    cfg = localconfig.load(required=False)
    ksp = cfg.get('kspRoot')
    if not ksp or not (Path(ksp) / 'GameData').is_dir():
        sys.exit('Set "kspRoot" in config.local.json to your KSP folder (the one containing GameData) to deploy.')
    gamedata = Path(ksp) / 'GameData'
    for need, folder in (('Volumetric Explosion FX', 'VolumetricExplosionFX'), ('Volumetric Ground FX', 'Volumetric Ground FX')):
        if not (gamedata / folder).exists():
            print(f'WARNING: {need} is not installed (no GameData/{folder}). VFX Reconfigured 1.0 is an addon to it: install it, '
                  'or the addon has no explosions to draw over.')
    target = gamedata / NAME
    # Keep the player's own settings (PluginData) across deploys.
    keep = {}
    d = target / 'PluginData'
    if d.exists():
        for f in d.glob('settings.cfg*'):   # (the 0.x Explosions/ and Ground/ settings were VEFX's and VGFX's: not kept)
            if f.is_file():
                keep[f.relative_to(target)] = f.read_bytes()
    # The player's settings are also written to build/ first, so they survive even if the copy below fails.
    backup = ROOT / 'build' / 'deploy-settings-backup'
    shutil.rmtree(backup, ignore_errors=True)
    for rel, data in keep.items():
        (backup / rel).parent.mkdir(parents=True, exist_ok=True)
        (backup / rel).write_bytes(data)
    try:
        try:
            if target.exists():
                shutil.rmtree(target)
        except OSError as e:
            sys.exit(f'Could not replace {target} ({e}). Is KSP running? Close it and deploy again. '
                     f'Your settings are backed up in {backup}.')
        shutil.copytree(out, target)
    finally:
        for rel, data in keep.items():
            (target / rel).parent.mkdir(parents=True, exist_ok=True)
            (target / rel).write_bytes(data)
    print(f'Deployed to {target}' + (f' (kept {len(keep)} settings file(s))' if keep else ''))


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--deploy', action='store_true', help='copy the package into the KSP install (config.local.json kspRoot)')
    p.add_argument('--allow-missing-bundle', action='store_true', help='package without the shader bundle (test only)')
    a = p.parse_args()
    out = ROOT / 'build' / 'GameData' / NAME
    bundles = assemble(out, a.allow_missing_bundle)
    ver = version()
    z = make_zip(out, ver)
    files = sum(1 for f in out.rglob('*') if f.is_file())
    print(f'Packaged {NAME} {ver}: {files} files, shader bundles: {", ".join(bundles) or "none"}; {z.relative_to(ROOT)}')
    if a.deploy:
        deploy(out)


if __name__ == '__main__':
    main()
