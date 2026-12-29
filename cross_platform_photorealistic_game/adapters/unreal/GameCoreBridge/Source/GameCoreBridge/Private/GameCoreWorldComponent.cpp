#include "GameCoreWorldComponent.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"

UGameCoreWorldComponent::UGameCoreWorldComponent()
{
    PrimaryComponentTick.bCanEverTick = true;
}

void UGameCoreWorldComponent::BeginPlay()
{
    Super::BeginPlay();
    World = MakeUnique<gamecore::World>(FixedStep);
    gamecore::populate_workshop_slice(*World);
    if (GetOwner())
        GetOwner()->SetActorLocation(FVector(-300,0,0));
}

void UGameCoreWorldComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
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
}

void UGameCoreWorldComponent::SubmitMove(FVector Direction)
{
    if (!World) return;
    Direction.Z = 0;
    Direction.Normalize();
    World->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Move,Direction.X,0,Direction.Y,++Sequence));
}

void UGameCoreWorldComponent::SubmitJump()
{
    if (World) World->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Jump,0,0,0,++Sequence));
}

bool UGameCoreWorldComponent::Interact(uint32 ObjectId)
{
    return World && World->interact(ObjectId);
}

bool UGameCoreWorldComponent::SaveWorld()
{
    return World && FFileHelper::SaveStringToFile(
        UTF8_TO_TCHAR(World->save_snapshot().c_str()),
        *(FPaths::ProjectSavedDir() / TEXT("SharedWorld.save")));
}

bool UGameCoreWorldComponent::LoadWorld()
{
    if (!World) return false;
    FString Data;
    if (!FFileHelper::LoadFileToString(Data,*(FPaths::ProjectSavedDir() / TEXT("SharedWorld.save")))) return false;
    FTCHARToUTF8 Utf8(*Data);
    return World->load_snapshot(std::string(Utf8.Get(),Utf8.Length()));
}

void UGameCoreWorldComponent::SyncOwnerTransform()
{
    if (!World || !GetOwner()) return;
    const auto& P = World->player().transform.position;
    GetOwner()->SetActorLocation(FVector(P.x*100.0,P.z*100.0,P.y*100.0));
}
