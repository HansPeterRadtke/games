#pragma once
#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "WorkshopGameMode.generated.h"

UCLASS()
class WORKSHOPGAME_API AWorkshopGameMode : public AGameModeBase
{
    GENERATED_BODY()
public:
    AWorkshopGameMode();
    virtual void BeginPlay() override;
};
