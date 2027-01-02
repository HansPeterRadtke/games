#include "GameCoreWorldComponent.h"
#include "coordinate_conventions.hpp"
#include "Misc/FileHelper.h"
#include "HAL/FileManager.h"
#include "Misc/Paths.h"
#include "Engine/StaticMeshActor.h"
#include "Engine/World.h"
#include "Engine/StaticMesh.h"
#include "Components/StaticMeshComponent.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialInterface.h"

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
    // Reject invalid frame intervals before they contaminate the fixed-step
    // accumulator. Cap catch-up after a stall without rewinding simulation.
    if (!FMath::IsFinite(DeltaTime) || DeltaTime < 0.f) return;
    Accumulator = FMath::Min(Accumulator + static_cast<double>(DeltaTime), FixedStep * 5.0);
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
    // Match the loader and Unity adapter's 16 MiB snapshot limit. Avoid
    // narrowing an unbounded size_t to int32 or creating an unloadable save.
    if (Snapshot.empty() || Snapshot.size() > 16u * 1024u * 1024u) return false;
    TArray<uint8> Bytes;
    Bytes.Append(reinterpret_cast<const uint8*>(Snapshot.data()), static_cast<int32>(Snapshot.size()));
    // Stage the snapshot first. A failed write must not truncate an existing save.
    const FString Destination = FPaths::ProjectSavedDir() / TEXT("SharedWorld.save");
    const FString Temporary = Destination + TEXT(".pending");
    IFileManager& Files = IFileManager::Get();
    if (!FFileHelper::SaveArrayToFile(Bytes, *Temporary)) {
        Files.Delete(*Temporary, false, true);
        return false;
    }
    if (!Files.Move(*Destination, *Temporary, true, true)) {
        Files.Delete(*Temporary, false, true);
        return false;
    }
    return true;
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
        // First-party workshop blockout surface palette. Use a built-in
        // parameterized material, not third-party textures or asset downloads.
        UMaterialInterface* Base = PresentationCube->GetMaterial(0);
        // The cube's own built-in material is the safest engine-provided base.
        // Avoid depending on a second optional content asset being present.
        if (Base) {
            UMaterialInstanceDynamic* Surface = UMaterialInstanceDynamic::Create(Base, actor);
            if (Surface) {
                const FString Label(Name);
                FLinearColor Color(0.18f, 0.22f, 0.25f);
                if (Label.StartsWith(TEXT("FloorSlab_"))) Color = FLinearColor(0.34f, 0.36f, 0.33f);
                else if (Label == TEXT("SafetyStripe")) Color = FLinearColor(0.83f, 0.55f, 0.08f);
                else if (Label.StartsWith(TEXT("Workbench")) || Label.StartsWith(TEXT("WorkshopShelf_")))
                    Color = FLinearColor(0.30f, 0.23f, 0.17f);
                Surface->SetVectorParameterValue(TEXT("Color"), Color);
                mesh->SetMaterial(0, Surface);
            }
        }
        mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    }
    actor->SetActorEnableCollision(false);
    PresentationActors.Add(actor);
}

void UGameCoreWorldComponent::BuildPresentationScene()
{
    using L = gamecore::WorldSliceLayout;
    for (const auto& Box : gamecore::workshop_presentation_boxes())
        SpawnPresentationBox(UTF8_TO_TCHAR(Box.name.c_str()),
            FVector(Box.center.x, Box.center.y, Box.center.z),
            FVector(Box.size.x, Box.size.y, Box.size.z));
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

bool UGameCoreWorldComponent::IsArtifactCollected() const
{
    if (!World) return false;
    for (const auto& Item : World->interactables())
        if (Item.id == gamecore::WorldSliceLayout::ArtifactId) return Item.activated;
    return false;
}

float UGameCoreWorldComponent::ArtifactDistanceMeters() const
{
    if (!World) return -1.f;
    const auto& P = World->player().transform.position;
    const double DX = P.x - gamecore::WorldSliceLayout::ArtifactX;
    const double DY = P.y + 0.9 - gamecore::WorldSliceLayout::ArtifactY;
    const double DZ = P.z - gamecore::WorldSliceLayout::ArtifactZ;
    return static_cast<float>(FMath::Sqrt(DX * DX + DY * DY + DZ * DZ));
}

FString UGameCoreWorldComponent::ArtifactCompassHint() const
{
    if (!World) return TEXT("");
    const auto& P = World->player().transform.position;
    const double DX = gamecore::WorldSliceLayout::ArtifactX - P.x;
    const double DZ = gamecore::WorldSliceLayout::ArtifactZ - P.z;
    if (DX * DX + DZ * DZ < 0.25) return TEXT("nearby");
    if (FMath::Abs(DX) >= FMath::Abs(DZ)) return DX > 0 ? TEXT("east") : TEXT("west");
    return DZ > 0 ? TEXT("north") : TEXT("south");
}

bool UGameCoreWorldComponent::CanCollectArtifact() const
{
    if (!World) return false;
    const auto& P = World->player().transform.position;
    for (const auto& Item : World->interactables()) {
        if (Item.id != gamecore::WorldSliceLayout::ArtifactId || Item.activated) continue;
        const double DX = P.x - Item.position.x;
        const double DY = P.y + 0.9 - Item.position.y;
        const double DZ = P.z - Item.position.z;
        return DX * DX + DY * DY + DZ * DZ <= Item.radius * Item.radius;
    }
    return false;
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
