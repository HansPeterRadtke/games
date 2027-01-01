#!/usr/bin/env python3
"""Read-only inventory payload; run ONLY under an approved managed host grant.

Does not launch an editor, compiler, graphics job, network scan or SSH.
Not a broker admission or proof of usable graphical runtime.
"""
import argparse
import json
import os
import platform
import shutil
from pathlib import Path


def executable(path):
    p = Path(path)
    return p.is_file() and os.access(p, os.X_OK)


def inventory(editor_candidates, unreal_candidates):
    home = Path.home()
    known_unity = ['/opt/unity/Editor/Unity', '/opt/Unity/Editor/Unity',
                   str(home / 'Unity/Hub/Editor/6000.7.0f1/Editor/Unity')]
    known_unreal = ['/opt/unreal/Engine/Binaries/Linux/UnrealEditor',
                    '/opt/UnrealEngine/Engine/Binaries/Linux/UnrealEditor',
                    '/usr/local/UnrealEngine/Engine/Binaries/Linux/UnrealEditor',
                    str(home / 'Unreal/UE_5.5/Engine/Binaries/Linux/UnrealEditor'),
                    str(home / 'Unreal/UE_5.2/Engine/Binaries/Linux/UnrealEditor')]
    unity_paths = list(dict.fromkeys([*editor_candidates, *known_unity]))
    unreal_paths = list(dict.fromkeys([*unreal_candidates, *known_unreal]))
    editors = [{'path': path, 'exists': executable(path)} for path in unity_paths]
    unreal_editors = [{'path': path, 'exists': executable(path)} for path in unreal_paths]
    tools = {name: shutil.which(name) for name in ('c++', 'g++', 'clang++', 'cmake', 'python3', 'git', 'UnrealEditor')}
    return {'schema': 'linux-game-engine-prerequisites-v1',
            'host_os': platform.system(), 'architecture': platform.machine(),
            'unity_editors': editors, 'unreal_editors': unreal_editors, 'tools': tools,
            'graphics_session': {'display_present': bool(os.environ.get('DISPLAY')),
                                 'wayland_present': bool(os.environ.get('WAYLAND_DISPLAY'))},
            'warning': 'Read-only inventory only; no broker grant or graphical acceptance'}


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--editor-candidate', action='append', default=[])
    parser.add_argument('--unreal-candidate', action='append', default=[])
    args = parser.parse_args()
    print(json.dumps(inventory(args.editor_candidate, args.unreal_candidate), sort_keys=True))
