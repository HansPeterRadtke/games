#pragma once
#include "CoreMinimal.h"
#include "GameFramework/Pawn.h"
#include "WorkshopPawn.generated.h"

class UGameCoreWorldComponent;
class USceneComponent;
class USpringArmComponent;
class UCameraComponent;
class UStaticMeshComponent;

// The Pawn is presentation and input only. Movement and interaction remain
// authoritative in the shared C++ core via UGameCoreWorldComponent.
UCLASS()
class WORKSHOPGAME_API AWorkshopPawn : public APawn
{
    GENERATED_BODY()
public:
    AWorkshopPawn();
    virtual void BeginPlay() override;
    virtual void SetupPlayerInputComponent(UInputComponent* Input) override;
    virtual void Tick(float DeltaSeconds) override;
private:
    UPROPERTY(VisibleAnywhere) TObjectPtr<USceneComponent> Root;
    UPROPERTY(VisibleAnywhere) TObjectPtr<UGameCoreWorldComponent> GameCore;
    UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> PlayerVisual;
    UPROPERTY(VisibleAnywhere) TObjectPtr<USpringArmComponent> CameraBoom;
    UPROPERTY(VisibleAnywhere) TObjectPtr<UCameraComponent> Camera;
    float Forward = 0.f;
    float Right = 0.f;
    void InputForward(float Value);
    void InputRight(float Value);
    void InputJump();
    void InputInteract();
    void InputSave();
    void InputLoad();
    void InputScreenshot();
};
