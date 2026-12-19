#!/usr/bin/env python3
"""Build VFX Reconfigured's shader bundle (Assets/vfxr-<target>.unity3d: ExoticGlow, GravLens, TintSphere, Particle, BlastCloud, BlastCanopy) in an
ignored scratch Unity project (work/unity-vfxr). Needs Unity 2019.4.18f1 (unityEditor in config.local.json or UNITY_EDITOR).

Usage: python3 tools/shaders.py --target windows
"""
import argparse, hashlib, json, os, shutil, subprocess, sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(Path(__file__).resolve().parent))
import localconfig


def sources_digest():
    h=hashlib.sha256()
    for p in sorted((ROOT/'RenderAssets').rglob('*')):
        if p.is_file() and p.suffix!='.meta':
            h.update(p.relative_to(ROOT).as_posix().encode());h.update(p.read_bytes())
    h.update(Path(__file__).read_bytes())
    return h.hexdigest()


def replace_file(source,target):
    if os.path.lexists(target): os.remove(target)
    return shutil.copyfile(source,target)


def main():
    p=argparse.ArgumentParser();p.add_argument('--target',choices=['windows','mac'],required=True)
    p.add_argument('--unity-editor')
    a=p.parse_args()
    cfg=localconfig.load(required=False)
    editor=a.unity_editor or os.environ.get('UNITY_EDITOR') or cfg.get('unityEditor')
    if not editor or not Path(editor).is_file(): raise SystemExit('Set UNITY_EDITOR, --unity-editor or unityEditor in config.local.json.')
    # (a scratch project of its own: the old one, work/unity-volumes, held VEFX's whole shader set)
    scratch=ROOT/'work'/'unity-vfxr'
    if (scratch/'Assets').exists(): shutil.rmtree(scratch/'Assets')   # no shaders left over from an older build
    scratch.mkdir(parents=True,exist_ok=True)
    for folder in ['Assets','ProjectSettings','Packages']:
        # Fresh copies, content only: overwriting a file macOS flagged as compressed can leave it truncated.
        shutil.copytree(ROOT/'RenderAssets'/folder,scratch/folder,dirs_exist_ok=True,copy_function=replace_file)
    manifest=scratch/'Packages'/'manifest.json'
    packages=json.loads(manifest.read_text())
    packages['dependencies'].pop('com.unity.ugui',None)
    manifest.write_text(json.dumps(packages)+'\n')
    output=ROOT/'build'/'shader-bundles'/a.target;output.mkdir(parents=True,exist_ok=True)
    for stale in ('receipt.json','unity-validation.json'):
        if (output/stale).exists(): (output/stale).unlink()   # a failed build must not leave a success receipt
    env=os.environ.copy();env['VFXR_BUNDLE_TARGET']=a.target;env['VFXR_BUNDLE_OUTPUT']=str(output)
    log=ROOT/'work'/('unity-'+a.target+'.log')
    # Do not pass -nographics: Unity can omit shader variants on that path.
    r=subprocess.run([editor,'-batchmode','-projectPath',str(scratch),'-executeMethod','BuildVolumes.Build',
        '-logFile',str(log)]+(['-force-d3d11'] if os.name=='nt' and a.target=='windows' else ['-force-glcore']),env=env,cwd=ROOT)
    if r.returncode!=0:
        print_unity_errors(log)
        raise SystemExit('Unity failed (exit code %d); the full log is %s'%(r.returncode,log))
    validation=output/'unity-validation.json'
    if not validation.exists(): raise SystemExit('Unity did not produce validation; see '+str(log)+' (licence or compilation failure).')
    result=json.loads(validation.read_text())
    bundle=output/('vfxr-'+a.target+'.unity3d')
    if not result.get('bundle_built') or not bundle.exists() or bundle.read_bytes()[:7]!=b'UnityFS': raise SystemExit('Invalid bundle build.')
    result.update(source_sha256=sources_digest(),sha256=hashlib.sha256(bundle.read_bytes()).hexdigest())
    (output/'receipt.json').write_text(json.dumps(result,indent=2)+'\n')
    print('Built shader bundle:',bundle.name,'| loaded back on this machine:',result.get('host_load_check'))


def print_unity_errors(log):
    """The lines of a failed Unity run that say why: shader and script errors, licence and project-lock messages."""
    try: lines=Path(log).read_text(encoding='utf-8',errors='replace').splitlines()
    except OSError: print('(no Unity log at',log,')'); return
    keys=('error','Error','ERROR','failed','Failed','Exception','licen','Licen','another Unity instance','Aborting batchmode')
    hits=[(i,l) for i,l in enumerate(lines) if any(k in l for k in keys)]
    print('---- Unity log: %d matching lines (of %d) ----'%(len(hits),len(lines)))
    for i,l in hits[:60]: print('%6d: %s'%(i+1,l.rstrip()))
    if not hits:
        print('(nothing matched; the last 40 lines:)')
        for l in lines[-40:]: print('        '+l.rstrip())
    print('----')

if __name__=='__main__': main()
