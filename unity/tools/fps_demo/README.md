# FPS Demo Bootstrap

This tool syncs the scripted FPS demo sources into the Unity project, regenerates the scene, and builds the Linux player.

Target project:
- `unity/projects/fps_demo`

Shared package used:
- `unity/packages/com.hpr.foundation`

Source layout:
- `Source/Editor` -> copied into `Assets/Editor`
- `Source/Scripts` -> copied into `Assets/Scripts`

Build command:
```bash
sudo -u hans -H env HOME=/home/hans DISPLAY=:1 XAUTHORITY=/run/user/1000/gdm/Xauthority XDG_RUNTIME_DIR=/run/user/1000 \
  /data/src/github/games/unity/tools/fps_demo/setup_project.sh
```

## Create-only offline package preparation

From the repository root, inspect the exact existing demo without launching Unity:

    python3 unity/tools/fps_demo/prepare_local_packages.py --project unity/projects/fps_demo --source-root unity/packages

Only when the project is exclusively owned and no editor is using it, add
`--apply` to create missing relative links to the sixteen first-party sources.
The preparation refuses existing conflicting files, directories or links,
unknown linked package entries, duplicate manifest identities and existing
UnityLockfile. It never removes lock files, rewrites package requests or
changes the shared package sources. If the project has no UGUI request,
configure it using supported Unity package management before preparing.
The normal setup and batch launchers now use this shared preflight; actual
editor launches still require a valid license and resource admission.
This does not certify Unity resolution or build success. The separate older
temporary-project synchronization script has not been qualified by this check.
