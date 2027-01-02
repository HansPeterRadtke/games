"""Portable source and staged-core checks, NOT a UE5 Editor compilation."""
import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / 'engine-unreal'
config = json.loads((PROJECT / 'WorkshopGame.uproject').read_text())
assert config['EngineAssociation'] == '5.5'
assert config['Modules'][0]['Name'] == 'WorkshopGame'
assert config['Plugins'][0] == {'Name': 'GameCoreBridge', 'Enabled': True}
for path in ('Source/WorkshopGame.Target.cs', 'Source/WorkshopGameEditor.Target.cs',
             'Source/WorkshopGame/WorkshopGame.Build.cs',
             'Source/WorkshopGame/Public/WorkshopPawn.h',
             'Source/WorkshopGame/Private/WorkshopPawn.cpp',
             'Source/WorkshopGame/Public/WorkshopGameMode.h',
             'Source/WorkshopGame/Private/WorkshopGameMode.cpp',
             'Config/DefaultEngine.ini', 'Config/DefaultInput.ini'):
    assert (PROJECT / path).is_file(), path
pawn = (PROJECT / 'Source/WorkshopGame/Private/WorkshopPawn.cpp').read_text()
for marker in ('CreateDefaultSubobject<UGameCoreWorldComponent>', 'CreateDefaultSubobject<UCameraComponent>',
               'SubmitMove(', 'SubmitJump()', 'Interact(gamecore::WorldSliceLayout::ArtifactId)', 'SaveWorld()', 'LoadWorld()',
               'BindAxis(TEXT("MoveForward")', 'BindAxis(TEXT("MoveRight")'):
    assert marker in pawn, marker
# The standalone Pawn must have a visible non-colliding representation.
for marker in ('CreateDefaultSubobject<UStaticMeshComponent>(TEXT("PlayerVisual"))',
               'PlayerVisual->SetupAttachment(Root)',
               'PlayerVisual->SetCollisionEnabled(ECollisionEnabled::NoCollision)',
               '/Engine/BasicShapes/Sphere.Sphere'):
    assert marker in pawn, marker
header = (PROJECT / 'Source/WorkshopGame/Public/WorkshopPawn.h').read_text()
assert 'virtual void BeginPlay() override;' in header
assert 'void AWorkshopPawn::BeginPlay()' in pawn
assert 'Super::BeginPlay();' in pawn
assert 'WASD/arrows: move | Space: jump | E: collect | F5/F9: save/load | F12: screenshot' in pawn
assert 'TObjectPtr<UStaticMeshComponent> PlayerVisual' in header
assert 'static constexpr std::uint32_t ArtifactId=42;' in (ROOT / 'core/game_core.hpp').read_text()
assert 'CreateAndSetMaterialInstanceDynamic(0)' in pawn
assert 'CameraBoom->SocketOffset = FVector(0.f, 0.f, 105.f)' in pawn
assert 'CameraBoom->bDoCollisionTest = false' in pawn
# Unreal actor and component ticks have no implicit ordering guarantee.
assert 'GameCore->PrimaryComponentTick.AddPrerequisite(this, PrimaryActorTick)' in pawn
assert pawn.index('CreateDefaultSubobject<UGameCoreWorldComponent>') < pawn.index('PrimaryComponentTick.AddPrerequisite')
assert 'GameCore->SubmitMove(FVector(Forward, Right, 0.f))' in pawn
assert 'SetVectorParameterValue(TEXT("Color")' in pawn
constructor = pawn[pawn.index('AWorkshopPawn::AWorkshopPawn()'):pawn.index('void AWorkshopPawn::BeginPlay()')]
startup = pawn[pawn.index('void AWorkshopPawn::BeginPlay()'):pawn.index('void AWorkshopPawn::SetupPlayerInputComponent(')]
assert 'CreateAndSetMaterialInstanceDynamic' not in constructor
assert 'CreateAndSetMaterialInstanceDynamic(0)' in startup
assert startup.index('Super::BeginPlay();') < startup.index('CreateAndSetMaterialInstanceDynamic(0)')
# Interaction and persistence must expose real success/failure, not claim success unconditionally.
for marker in ('const bool Collected = GameCore && GameCore->Interact(gamecore::WorldSliceLayout::ArtifactId)',
               'const bool Saved = GameCore && GameCore->SaveWorld()',
               'const bool Loaded = GameCore && GameCore->LoadWorld()',
               'Artifact collected', 'No artifact in range or already collected',
               'World saved', 'World save failed', 'World restored',
               'World load failed or no save exists'):
    assert marker in pawn, marker
mode = (PROJECT / 'Source/WorkshopGame/Private/WorkshopGameMode.cpp').read_text()
assert 'DefaultPawnClass = AWorkshopPawn::StaticClass()' in mode
assert 'SpawnActor<ADirectionalLight>' in mode
assert 'SpawnActor<ASkyLight>' in mode
assert 'Sky->SetIntensity(0.7f)' in mode
mapping = (PROJECT / 'Config/DefaultInput.ini').read_text()
for key in ('W', 'A', 'S', 'D', 'SpaceBar', 'E', 'F5', 'F9'):
    assert f'Key={key}' in mapping
with tempfile.TemporaryDirectory(prefix='gamecore-ue5-project-') as tmp:
    dest = Path(tmp) / 'WorkshopGame'
    result = subprocess.run([sys.executable, str(ROOT / 'scripts/stage_unreal_project.py'), str(dest)],
                            capture_output=True, text=True, check=True)
    assert 'UNREAL_WORKSHOP_PROJECT_STAGED' in result.stdout
    for name in ('game_core.cpp', 'game_core.hpp', 'coordinate_conventions.hpp'):
        actual = dest / 'Plugins/GameCoreBridge/ThirdParty/GameCore' / name
        expected = ROOT / 'core' / name
        assert actual.read_bytes() == expected.read_bytes(), name
        assert hashlib.sha256(actual.read_bytes()).digest() == hashlib.sha256(expected.read_bytes()).digest()
    assert (dest / 'WorkshopGame.uproject').is_file()
    result = subprocess.run([sys.executable, str(ROOT / 'scripts/stage_unreal_project.py'), str(dest)],
                            capture_output=True, text=True)
    assert result.returncode != 0 and 'Refusing to overwrite' in result.stderr
print('UNREAL_STANDALONE_PROJECT_SOURCE_PASS staged original project and exact shared core; UE5 not run')

assert 'void InputScreenshot();' in header
assert 'BindAction(TEXT("Screenshot"), IE_Pressed, this, &AWorkshopPawn::InputScreenshot)' in pawn
assert 'FScreenshotRequest::RequestScreenshot(Target, false, false)' in pawn
assert 'Screenshots/WorkshopGameplay.png' in pawn
assert '+ActionMappings=(ActionName="Screenshot",Key=F12)' in (PROJECT/'Config/DefaultInput.ini').read_text()
