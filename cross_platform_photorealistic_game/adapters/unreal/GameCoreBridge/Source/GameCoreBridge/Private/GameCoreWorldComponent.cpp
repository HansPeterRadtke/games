#include "GameCoreWorldComponent.h"
#include "coordinate_conventions.hpp"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Engine/StaticMeshActor.h"
#include "Engine/World.h"
#include "Engine/StaticMesh.h"
#include "Components/StaticMeshComponent.h"

UGameCoreWorldComponent::UGameCoreWorldComponent()
{
    PrimaryComponentTick.bCanEverTick = true;
}

void UGameCoreWorldComponent::BeginPlay()
{
    Super::BeginPlay();
    World = MakeUnique<gamecore::World>(FixedStep);
    gamecore::populate_workshop_slice(*World);
    PresentationCube = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"));
    if (!PresentationCube) {
        UE_LOG(LogTemp, Error, TEXT("GameCoreBridge: Unreal built-in cube mesh unavailable"));
    } else {
        BuildPresentationScene();
    }
    SyncOwnerTransform();
    SyncArtifactVisual();
}

void UGameCoreWorldComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
    ClearPresentationScene();
    World.Reset();
    Super::EndPlay(EndPlayReason);
}

void UGameCoreWorldComponent::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
    Super::TickComponent(DeltaTime,TickType,ThisTickFunction);
    if (!World) return;
    Accumulator = FMath::Min(Accumulator + DeltaTime, FixedStep * 5.0);
    while (Accumulator >= FixedStep) {
        World->step();
        Accumulator -= FixedStep;
    }
    SyncOwnerTransform();
    SyncArtifactVisual();
}

void UGameCoreWorldComponent::SubmitMove(FVector Direction)
{
    if (!World) return;
    // Match Unity and the C++ core: preserve analog stick intensity, but cap
    // diagonal input at unit length. Normalize() would make a slight stick
    // deflection move at full speed and silently diverge from Unity.
    Direction.Z = 0;
    if (!FMath::IsFinite(Direction.X) || !FMath::IsFinite(Direction.Y)) return;
    Direction = Direction.GetClampedToMaxSize(1.0f);
    const auto N = gamecore::coords::unreal_move_to_neutral({Direction.X,0.0,Direction.Y});
    World->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Move,N.x,0,N.z,++Sequence));
}

void UGameCoreWorldComponent::SubmitJump()
{
    if (World) World->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Jump,0,0,0,++Sequence));
}

bool UGameCoreWorldComponent::Interact(uint32 ObjectId)
{
    if (!World || !World->interact(ObjectId)) return false;
    SyncArtifactVisual();
    return true;
}

bool UGameCoreWorldComponent::SaveWorld()
{
    if (!World) return false;
    // Persist the exact shared-core snapshot bytes, as Unity's C ABI does.
    // String conversions could rewrite line endings or introduce a BOM.
    const std::string Snapshot = World->save_snapshot();
    TArray<uint8> Bytes;
    Bytes.Append(reinterpret_cast<const uint8*>(Snapshot.data()), static_cast<int32>(Snapshot.size()));
    return FFileHelper::SaveArrayToFile(Bytes, *(FPaths::ProjectSavedDir() / TEXT("SharedWorld.save")));
}

bool UGameCoreWorldComponent::LoadWorld()
{
    if (!World) return false;
    TArray<uint8> Bytes;
    if (!FFileHelper::LoadFileToArray(Bytes, *(FPaths::ProjectSavedDir() / TEXT("SharedWorld.save")))) return false;
    if (Bytes.Num() == 0 || Bytes.Num() > 16 * 1024 * 1024) return false;
    const std::string Snapshot(reinterpret_cast<const char*>(Bytes.GetData()), static_cast<size_t>(Bytes.Num()));
    if (!World->load_snapshot(Snapshot)) return false;
    SyncOwnerTransform();
    SyncArtifactVisual();
    return true;
}


void UGameCoreWorldComponent::SpawnPresentationBox(const TCHAR* Name, const FVector& NeutralCenter, const FVector& SizeMeters)
{
    if (!GetWorld() || !PresentationCube) return;
    auto* actor = GetWorld()->SpawnActor<AStaticMeshActor>();
    if (!actor) {
        UE_LOG(LogTemp, Error, TEXT("GameCoreBridge: could not spawn presentation actor %s"), Name);
        return;
    }
#if WITH_EDITOR
    actor->SetActorLabel(Name);
#endif
    const auto U = gamecore::coords::neutral_to_unreal({NeutralCenter.X, NeutralCenter.Y, NeutralCenter.Z});
    const auto S = gamecore::coords::neutral_to_unreal({SizeMeters.X, SizeMeters.Y, SizeMeters.Z});
    actor->SetActorLocation(FVector(U.x * 100.0, U.y * 100.0, U.z * 100.0));
    // Unreal's built-in Cube has a 100cm side; scales are therefore in meters.
    actor->SetActorScale3D(FVector(S.x, S.y, S.z));
    if (auto* mesh = actor->GetStaticMeshComponent()) {
        mesh->SetStaticMesh(PresentationCube);
        mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    }
    actor->SetActorEnableCollision(false);
    PresentationActors.Add(actor);
}

void UGameCoreWorldComponent::BuildPresentationScene()
{
    using L = gamecore::WorldSliceLayout;
    SpawnPresentationBox(TEXT("Ground"), FVector((L::GroundMinX+L::GroundMaxX)*.5, -.05, (L::GroundMinZ+L::GroundMaxZ)*.5), FVector(L::GroundMaxX-L::GroundMinX, .10, L::GroundMaxZ-L::GroundMinZ));
    SpawnPresentationBox(TEXT("Fence"), FVector((L::FenceMinX+L::FenceMaxX)*.5, (L::FenceMinY+L::FenceMaxY)*.5, (L::FenceMinZ+L::FenceMaxZ)*.5), FVector(L::FenceMaxX-L::FenceMinX, L::FenceMaxY-L::FenceMinY, L::FenceMaxZ-L::FenceMinZ));
    // The full-size workshop box is an authoritative collision/layout proxy,
    // not a visible solid cube that obscures the player and collectible.
    // Open frames, shelves and floor slabs below supply the actual presentation.
    // Core physics still owns collision independently of rendered meshes.
    // The workbench is an open frame, not an opaque collision-shaped block.
    for (int i=0;i<13;i++) {
        const double x = -3.5 + i;
        SpawnPresentationBox(*FString::Printf(TEXT("FloorSlab_%d"), i), FVector(x,.012,0), FVector(.96,.025,5.85));
    }
    for (int i=0;i<4;i++) {
        const double x = 1.0 + i*1.8;
        SpawnPresentationBox(*FString::Printf(TEXT("NorthFrame_%d"), i), FVector(x,1.35,2.85), FVector(.09,2.7,.10));
        SpawnPresentationBox(*FString::Printf(TEXT("SouthFrame_%d"), i), FVector(x,1.35,-2.85), FVector(.09,2.7,.10));
    }
    for (int level=0;level<3;level++)
        SpawnPresentationBox(*FString::Printf(TEXT("WorkshopShelf_%d"), level), FVector(6.6,.55+level*.65,-2.1), FVector(2.4,.09,.65));
    SpawnPresentationBox(TEXT("WorkbenchTop"), FVector(3.5,.96,0), FVector(1.38,.11,1.2));
    SpawnPresentationBox(TEXT("SafetyStripe"), FVector(4.53,.10,0), FVector(.07,.18,3.8));
    // Structural rails, bench legs and shelf supports complete the blockout.
    // Like every presentation actor, they have no collision; the shared core
    // remains the only source of physical boundaries.
    SpawnPresentationBox(TEXT("SideRailNorthTop"), FVector(3.7,2.65,2.85), FVector(5.4,.10,.10));
    SpawnPresentationBox(TEXT("SideRailSouthTop"), FVector(3.7,2.65,-2.85), FVector(5.4,.10,.10));
    SpawnPresentationBox(TEXT("SideRailNorthMid"), FVector(3.7,1.35,2.85), FVector(5.4,.07,.07));
    SpawnPresentationBox(TEXT("SideRailSouthMid"), FVector(3.7,1.35,-2.85), FVector(5.4,.07,.07));
    SpawnPresentationBox(TEXT("EndRailWestTop"), FVector(1.0,2.65,0), FVector(.10,.10,5.7));
    SpawnPresentationBox(TEXT("EndRailEastTop"), FVector(6.4,2.65,0), FVector(.10,.10,5.7));
    for (int x=0;x<2;x++) {
        const double benchX = x==0 ? 2.92 : 4.08;
        for (int z=0;z<2;z++) {
            const double benchZ = z==0 ? -.48 : .48;
            SpawnPresentationBox(*FString::Printf(TEXT("WorkbenchLeg_%d_%d"),x,z), FVector(benchX,.45,benchZ), FVector(.09,.84,.09));
        }
    }
    SpawnPresentationBox(TEXT("WorkbenchApronNorth"), FVector(3.5,.85,.48), FVector(1.08,.12,.07));
    SpawnPresentationBox(TEXT("WorkbenchApronSouth"), FVector(3.5,.85,-.48), FVector(1.08,.12,.07));
    SpawnPresentationBox(TEXT("WorkbenchApronWest"), FVector(2.92,.85,0), FVector(.07,.12,.88));
    SpawnPresentationBox(TEXT("WorkbenchApronEast"), FVector(4.08,.85,0), FVector(.07,.12,.88));
    for (int x=0;x<2;x++) {
        const double shelfX = x==0 ? 5.45 : 7.75;
        for (int z=0;z<2;z++) {
            const double shelfZ = z==0 ? -2.40 : -1.80;
            SpawnPresentationBox(*FString::Printf(TEXT("ShelfUpright_%d_%d"),x,z), FVector(shelfX,1.20,shelfZ), FVector(.08,1.95,.08));
        }
    }
    SpawnPresentationBox(TEXT("ShelfBackBrace"), FVector(6.6,1.20,-2.40), FVector(2.4,.08,.08));
    // The artifact is visual-only. Interaction remains authoritative in the core.
    auto* sphere = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Sphere.Sphere"));
    if (sphere && GetWorld()) {
        ArtifactActor = GetWorld()->SpawnActor<AStaticMeshActor>();
        if (ArtifactActor) {
#if WITH_EDITOR
            ArtifactActor->SetActorLabel(TEXT("InteractableArtifact"));
#endif
            const auto U = gamecore::coords::neutral_to_unreal({L::ArtifactX,L::ArtifactY,L::ArtifactZ});
            ArtifactActor->SetActorLocation(FVector(U.x*100.0,U.y*100.0,U.z*100.0));
            ArtifactActor->SetActorScale3D(FVector(.35,.35,.35));
            ArtifactActor->GetStaticMeshComponent()->SetStaticMesh(sphere);
            ArtifactActor->GetStaticMeshComponent()->SetCollisionEnabled(ECollisionEnabled::NoCollision);
            ArtifactActor->SetActorEnableCollision(false);
            PresentationActors.Add(ArtifactActor);
        }
    }
    SyncArtifactVisual();
}

void UGameCoreWorldComponent::ClearPresentationScene()
{
    for (const TObjectPtr<AActor>& actor : PresentationActors)
        if (actor && !actor->IsActorBeingDestroyed()) actor->Destroy();
    PresentationActors.Reset();
    ArtifactActor = nullptr;
}

void UGameCoreWorldComponent::SyncOwnerTransform()
{
    if (!World || !GetOwner()) return;
    const auto& P = World->player().transform.position;
    const auto U = gamecore::coords::neutral_to_unreal({P.x,P.y,P.z});
    GetOwner()->SetActorLocation(FVector(U.x*100.0,U.y*100.0,U.z*100.0));
}

void UGameCoreWorldComponent::SyncArtifactVisual()
{
    if (!World || !ArtifactActor) return;
    bool activated = false;
    for (const auto& item : World->interactables()) {
        if (item.id == gamecore::WorldSliceLayout::ArtifactId) {
            activated = item.activated;
            break;
        }
    }
    ArtifactActor->SetActorHiddenInGame(activated);
}
