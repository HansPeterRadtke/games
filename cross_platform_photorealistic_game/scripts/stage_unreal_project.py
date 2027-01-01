#!/usr/bin/env python3
"""Stage a self-contained, first-party UE5 workshop project, never overwrite."""
import argparse
import shutil
from pathlib import Path
from stage_unreal_plugin import stage

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / 'engine-unreal'


def stage_project(destination):
    destination = Path(destination).resolve()
    if destination.exists():
        raise ValueError(f'Refusing to overwrite an existing Unreal project: {destination}')
    if destination == ROOT or ROOT in destination.parents:
        raise ValueError('Stage Unreal project outside the canonical source tree')
    shutil.copytree(PROJECT, destination, ignore=shutil.ignore_patterns('Binaries', 'Intermediate', 'Saved', 'DerivedDataCache'))
    stage(destination / 'Plugins/GameCoreBridge')
    print(f'UNREAL_WORKSHOP_PROJECT_STAGED {destination} core=exact-source-copy')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('destination', type=Path, help='Nonexistent directory for the standalone UE5 project')
    stage_project(parser.parse_args().destination)
