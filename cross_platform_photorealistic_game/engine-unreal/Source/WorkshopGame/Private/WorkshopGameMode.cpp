#include "WorkshopGameMode.h"
#include "WorkshopPawn.h"
#include "Engine/DirectionalLight.h"
#include "Engine/SkyLight.h"
#include "Components/SkyLightComponent.h"
#include "Engine/World.h"
#include "Components/DirectionalLightComponent.h"

AWorkshopGameMode::AWorkshopGameMode()
{
    DefaultPawnClass = AWorkshopPawn::StaticClass();
}

void AWorkshopGameMode::BeginPlay()
{
    Super::BeginPlay();
    if (UWorld* World = GetWorld()) {
        if (ADirectionalLight* Sun = World->SpawnActor<ADirectionalLight>()) {
            Sun->SetActorRotation(FRotator(-45.f, -35.f, 0.f));
            if (auto* Light = Sun->GetLightComponent()) {
                Light->SetIntensity(5.f);
            }
        }
        // Ambient fill keeps the untextured blockout legible on its shaded sides.
        if (ASkyLight* Ambient = World->SpawnActor<ASkyLight>()) {
            if (USkyLightComponent* Sky = Ambient->GetLightComponent()) {
                Sky->SetIntensity(0.7f);
            }
        }
    }
}
