#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "Engine/StaticMeshActor.h"
#include "game_core.hpp"
#include "GameCoreWorldComponent.generated.h"

UCLASS(ClassGroup=(GameCore), meta=(BlueprintSpawnableComponent))
class GAMECOREBRIDGE_API UGameCoreWorldComponent : public UActorComponent
{
    GENERATED_BODY()

public:
    UGameCoreWorldComponent();
    virtual void BeginPlay() override;
    virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;
    virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

    UFUNCTION(BlueprintCallable, Category="Game Core") void SubmitMove(FVector Direction);
    UFUNCTION(BlueprintCallable, Category="Game Core") void SubmitJump();
    UFUNCTION(BlueprintCallable, Category="Game Core") bool Interact(uint32 ObjectId);
    UFUNCTION(BlueprintCallable, Category="Game Core") bool SaveWorld();
    UFUNCTION(BlueprintCallable, Category="Game Core") bool LoadWorld();
    UFUNCTION(BlueprintPure, Category="Game Core") bool IsArtifactCollected() const;
    UFUNCTION(BlueprintPure, Category="Game Core") float ArtifactDistanceMeters() const;
    UFUNCTION(BlueprintPure, Category="Game Core") FString ArtifactCompassHint() const;
    UFUNCTION(BlueprintPure, Category="Game Core") bool CanCollectArtifact() const;

private:
    TUniquePtr<gamecore::World> World;
    // UObject references must be reflected to remain visible to Unreal GC.
    UPROPERTY(Transient)
    TArray<TObjectPtr<AActor>> PresentationActors;
    UPROPERTY(Transient)
    TObjectPtr<UStaticMesh> PresentationCube = nullptr;
    UPROPERTY(Transient)
    TObjectPtr<AStaticMeshActor> ArtifactActor = nullptr;
    uint64 Sequence = 0;
    double Accumulator = 0.0;
    static constexpr double FixedStep = 1.0 / 60.0;
    void BuildPresentationScene();
    void SpawnPresentationBox(const TCHAR* Name, const FVector& NeutralCenter, const FVector& SizeMeters);
    void ClearPresentationScene();
    void SyncOwnerTransform();
    void SyncArtifactVisual();
};
