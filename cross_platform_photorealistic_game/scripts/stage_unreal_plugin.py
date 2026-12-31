#!/usr/bin/env python3
"""Stage a self-contained UE5 plugin without modifying its source checkout."""
import argparse
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PLUGIN = ROOT / 'adapters/unreal/GameCoreBridge'
CORE = ROOT / 'core'
SOURCES = ('game_core.hpp', 'game_core.cpp', 'coordinate_conventions.hpp')

def stage(destination):
    destination = Path(destination).resolve()
    if destination.exists():
        raise ValueError(f'Refusing to overwrite an existing plugin: {destination}')
    for name in SOURCES:
        if not (CORE / name).is_file():
            raise FileNotFoundError(CORE / name)
    if destination == PLUGIN.resolve() or PLUGIN.resolve() in destination.parents:
        raise ValueError('Stage outside the canonical plugin source tree')
    shutil.copytree(PLUGIN, destination, ignore=shutil.ignore_patterns('Binaries', 'Intermediate', 'Saved'))
    embedded = destination / 'ThirdParty/GameCore'
    embedded.mkdir(parents=True, exist_ok=True)
    for name in SOURCES:
        shutil.copy2(CORE / name, embedded / name)
    print(f'UNREAL_PLUGIN_STAGED {destination} core_files={len(SOURCES)}')

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('destination', help='New, nonexistent destination/Plugins/GameCoreBridge path')
    stage(parser.parse_args().destination)
